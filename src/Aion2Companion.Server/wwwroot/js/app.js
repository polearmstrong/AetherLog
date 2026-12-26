// AetherLog v7.20 Main Application Bootstrap & Coordinator

import { api, APP_VERSION } from './api.js';
import {
  state,
  applyTheme,
  t,
  setActiveLanguage,
  getActiveLanguage,
  isWithinLanguageLockWindow,
  getLanguageLockTarget,
  getPlayNcLang,
  formatNumber,
  formatDuration,
  classColor,
  getClassIconUrl,
  getClassLabel,
  renderClassIcon,
  rarityInfo,
  soulBindingTierInfo,
  renderSignalBars,
  speakAlert,
  speakVoiceAlert,
  stopVoiceQueue,
  getVoiceQueueStatus,
  playAlertChime,
  setLiveVoiceVolume,
  getEffectiveVoiceVolume,
  computeNextOccurrence,
  escapeHtml
} from './state.js';

import { renderDashboard, updateDashboardLive, updateDashboardShopTracker, updateDashboardChecklists, tickDashboardTimers } from './views/dashboard.js';
import { renderArmory } from './views/armory.js';
import { renderServers } from './views/servers.js';
import { renderDps, updateDpsLive } from './views/dps.js';
import { renderPreBuilder, cleanupPreBuilder } from './views/prebuilder.js';
import { renderPvp, cleanupPvp, updatePvpLive, onPvpAbyssLootEvent } from './views/pvp.js';
import { renderTimers, tickTimers, syncTimersVoiceVolume } from './views/timers.js';
import { renderChecklists, updateChecklistsLive, tickChecklistTimers } from './views/checklists.js';
import { renderOverlayEditor, cleanupOverlayEditor, isOverlayEditorInteracting } from './views/overlayEditor.js';
import { renderDatabase } from './views/database.js';
import { renderRankings } from './views/rankings.js';
import { renderShopRotation } from './views/shopRotation.js';
import { renderSettings } from './views/settings.js';
import { renderChangelog, openChangelogModal, markChangelogSeen, CHANGELOG_VERSION, SEEN_CHANGELOG_STORAGE_KEY } from './views/changelog.js';

const viewRoot = document.getElementById('view-root');
const toastRoot = document.getElementById('toast-root');
const cmdkRoot = document.getElementById('cmdk-root');
const appShell = document.getElementById('app-shell');
const isDesktopClient = Boolean(window.chrome?.webview);

let isRefreshingMe = false;
let isSwitchingLang = false;
let manualLoadingCount = 0;
let apiLoadingCount = 0;
let loadingBarHideTimer = null;
let lastPrewarmKey = '';
let cmdkOpen = false;
let cmdkQuery = '';
let charPopoverOpen = false;
let charPopoverManualBindOpen = false;
let patcherOpen = false;
let patcherChecking = false;
let quickActionsOpen = false;
let setupWizardOpen = false;
let lastNonZeroQuickVolPct = 85;
let quickVolSaveTimer = null;
let isDraggingQuickVol = false;

const MAX_NAV_HISTORY = 40;
const navHistory = [{ view: 'dashboard', navKey: 'dashboard', subTarget: null }];
let navHistoryIndex = 0;

function formatHotkeyDisplay(comboStr) {
  const raw = String(comboStr || '').trim();
  if (!raw) return '';
  return raw
    .split('+')
    .map((part) => {
      const low = part.trim().toLowerCase();
      if (low === 'left' || low === 'arrowleft') return '←';
      if (low === 'right' || low === 'arrowright') return '→';
      if (low === 'up' || low === 'arrowup') return '↑';
      if (low === 'down' || low === 'arrowdown') return '↓';
      if (low === 'control' || low === 'ctrl' || low === 'strg') return 'Ctrl';
      if (low === 'alt') return 'Alt';
      if (low === 'shift') return 'Shift';
      if (low === 'space' || low === ' ') return 'Space';
      if (low === 'escape' || low === 'esc') return 'Esc';
      return part.trim().length === 1 ? part.trim().toUpperCase() : part.trim();
    })
    .join('+');
}

function matchesKeybind(e, comboStr) {
  if (!e || !comboStr || typeof comboStr !== 'string') return false;
  const parts = comboStr
    .split('+')
    .map((p) => p.trim())
    .filter(Boolean);
  if (parts.length === 0) return false;

  let reqCtrl = false;
  let reqAlt = false;
  let reqShift = false;
  let targetKey = '';

  for (const part of parts) {
    const low = part.toLowerCase();
    if (low === 'ctrl' || low === 'control' || low === 'strg' || low === 'cmd' || low === 'meta') {
      reqCtrl = true;
    } else if (low === 'alt' || low === 'option') {
      reqAlt = true;
    } else if (low === 'shift') {
      reqShift = true;
    } else {
      targetKey = low;
    }
  }

  if (!targetKey) return false;

  const hasCtrl = Boolean(e.ctrlKey || e.metaKey);
  const hasAlt = Boolean(e.altKey);
  const hasShift = Boolean(e.shiftKey);
  if (reqCtrl !== hasCtrl || reqAlt !== hasAlt || reqShift !== hasShift) {
    return false;
  }

  const keyAliasMap = {
    left: 'arrowleft',
    arrowleft: 'arrowleft',
    '←': 'arrowleft',
    right: 'arrowright',
    arrowright: 'arrowright',
    '→': 'arrowright',
    up: 'arrowup',
    arrowup: 'arrowup',
    '↑': 'arrowup',
    down: 'arrowdown',
    arrowdown: 'arrowdown',
    '↓': 'arrowdown',
    esc: 'escape',
    escape: 'escape',
    space: ' ',
    spacebar: ' ',
    del: 'delete',
    delete: 'delete',
    ret: 'enter',
    return: 'enter',
    enter: 'enter',
    tab: 'tab',
    backspace: 'backspace'
  };

  const normalizedTarget = keyAliasMap[targetKey] || targetKey;
  const eventKey = String(e.key || '').toLowerCase();
  const eventCode = String(e.code || '').toLowerCase();

  if (eventKey === normalizedTarget) return true;
  if (/^f([1-9]|1[0-2])$/.test(normalizedTarget)) {
    return eventKey === normalizedTarget || eventCode === normalizedTarget;
  }
  if (/^[a-z]$/.test(normalizedTarget)) {
    return eventKey === normalizedTarget || eventCode === `key${normalizedTarget}`;
  }
  if (/^[0-9]$/.test(normalizedTarget)) {
    return eventKey === normalizedTarget || eventCode === `digit${normalizedTarget}` || eventCode === `numpad${normalizedTarget}`;
  }
  if (normalizedTarget === ' ') {
    return eventKey === ' ' || eventCode === 'space';
  }
  return eventCode === normalizedTarget;
}

function closeQuickActionsPopover() {
  quickActionsOpen = false;
  const wrap = document.getElementById('topbar-qa-wrap');
  const btn = document.getElementById('btn-topbar-quick-actions');
  const pop = document.getElementById('topbar-quick-actions-popover');
  wrap?.classList.remove('open');
  btn?.classList.remove('active', 'is-open');
  btn?.setAttribute('aria-expanded', 'false');
  if (pop) {
    pop.classList.remove('open');
    pop.setAttribute('aria-hidden', 'true');
  }
}

function toggleQuickActionsPopover(forceState) {
  const next = typeof forceState === 'boolean' ? forceState : !quickActionsOpen;
  if (!next) {
    closeQuickActionsPopover();
    return;
  }
  closeMeDropdown();
  quickActionsOpen = true;
  const wrap = document.getElementById('topbar-qa-wrap');
  const btn = document.getElementById('btn-topbar-quick-actions');
  const pop = document.getElementById('topbar-quick-actions-popover');
  wrap?.classList.add('open');
  btn?.classList.add('active', 'is-open');
  btn?.setAttribute('aria-expanded', 'true');
  if (pop) {
    pop.classList.add('open');
    pop.setAttribute('aria-hidden', 'false');
  }
  syncQuickVoiceVolumeChrome();
}

function serializeSubTarget(subTarget) {
  if (!subTarget) return '';
  try {
    return JSON.stringify(subTarget);
  } catch {
    return String(subTarget);
  }
}

function syncNavHistoryButtons() {
  const backBtn = document.getElementById('btn-nav-back');
  const fwdBtn = document.getElementById('btn-nav-forward');
  const backCombo = formatHotkeyDisplay(state.settings?.navBackHotkey || 'Alt+Left');
  if (backBtn) {
    backBtn.disabled = navHistoryIndex <= 0;
    backBtn.title = t(`Zurück (${backCombo})`, `Back (${backCombo})`);
  }
  if (fwdBtn) {
    fwdBtn.disabled = navHistoryIndex >= navHistory.length - 1;
    fwdBtn.title = t('Vorwärts (Alt+→)', 'Forward (Alt+→)');
  }
}

function pushNavHistory(entry) {
  if (!entry || typeof entry !== 'object') return;
  const view = VALID_VIEWS.includes(entry.view) ? entry.view : (state.activeView || 'dashboard');
  const navKey = entry.navKey || view;
  const subTarget = entry.subTarget !== undefined ? entry.subTarget : null;
  const nextItem = { view, navKey, subTarget };

  const current = navHistory[navHistoryIndex];
  if (
    current &&
    current.view === nextItem.view &&
    current.navKey === nextItem.navKey &&
    serializeSubTarget(current.subTarget) === serializeSubTarget(nextItem.subTarget)
  ) {
    syncNavHistoryButtons();
    return;
  }

  if (navHistoryIndex < navHistory.length - 1) {
    navHistory.splice(navHistoryIndex + 1);
  }
  navHistory.push(nextItem);
  while (navHistory.length > MAX_NAV_HISTORY) {
    navHistory.shift();
  }
  navHistoryIndex = navHistory.length - 1;
  syncNavHistoryButtons();
}

function restoreHistoryEntry(entry) {
  if (!entry) return;
  const sub = (entry.subTarget && typeof entry.subTarget === 'object') ? entry.subTarget : {};
  navigate(entry.view, {
    ...sub,
    fromHistory: true
  });
  if (typeof window !== 'undefined') {
    try {
      window.dispatchEvent(new CustomEvent('aetherlog:nav-restore', { detail: entry }));
    } catch {}
  }
}

function goBack() {
  if (navHistoryIndex <= 0) {
    syncNavHistoryButtons();
    return false;
  }
  navHistoryIndex -= 1;
  restoreHistoryEntry(navHistory[navHistoryIndex]);
  syncNavHistoryButtons();
  return true;
}

function goForward() {
  if (navHistoryIndex >= navHistory.length - 1) {
    syncNavHistoryButtons();
    return false;
  }
  navHistoryIndex += 1;
  restoreHistoryEntry(navHistory[navHistoryIndex]);
  syncNavHistoryButtons();
  return true;
}

function syncGlobalLoadingChrome() {
  const total = Math.max(0, apiLoadingCount + manualLoadingCount);
  state.loadingCount = total;
  const bar = document.getElementById('global-loading-bar');
  const refreshBtn = document.getElementById('btn-global-refresh');
  if (total > 0) {
    if (loadingBarHideTimer) {
      clearTimeout(loadingBarHideTimer);
      loadingBarHideTimer = null;
    }
    bar?.classList.add('is-loading');
    refreshBtn?.classList.add('spinning');
  } else {
    if (loadingBarHideTimer) clearTimeout(loadingBarHideTimer);
    loadingBarHideTimer = setTimeout(() => {
      loadingBarHideTimer = null;
      if (apiLoadingCount + manualLoadingCount === 0) {
        bar?.classList.remove('is-loading');
        if (!isRefreshingMe) refreshBtn?.classList.remove('spinning');
      }
    }, 180);
  }
}

function setGlobalLoading(active) {
  manualLoadingCount = Math.max(0, manualLoadingCount + (active ? 1 : -1));
  syncGlobalLoadingChrome();
}

async function prewarmActiveArmoryCharacter(langOverride) {
  const me = state.myCharacter;
  if (!me) return null;
  const id = String(me?.profile?.id || me?.id || '').trim();
  const name = String(me?.name || me?.profile?.name || '').trim();
  if (!id && !name) return null;

  const region = me?.region || me?.profile?.region || state.settings?.defaultRegion || 'eu';
  const serverId = me?.serverId || me?.profile?.serverId || '';
  const lang = langOverride || getPlayNcLang();
  const cacheKey = `${id || name}|${region}|${serverId}|${lang}`.toLowerCase();

  if (
    state.prewarmedArmory?.key === cacheKey &&
    Date.now() - (state.prewarmedArmory.fetchedAtMs || 0) < 90_000
  ) {
    return state.prewarmedArmory.character;
  }
  if (lastPrewarmKey === cacheKey) return state.prewarmedArmory?.character || null;
  lastPrewarmKey = cacheKey;

  try {
    const detail = await api.getCharacter({
      id,
      name,
      region,
      serverId,
      live: true,
      deep: true,
      lang,
      silentLoading: true
    });
    if (detail) {
      state.prewarmedArmory = {
        key: cacheKey,
        id: detail.id || id,
        name: detail.name || name,
        region,
        serverId: detail.serverId || serverId,
        lang,
        character: detail,
        fetchedAtMs: Date.now()
      };
      try {
        window.dispatchEvent(new CustomEvent('aetherlog:armory-prewarmed', { detail: state.prewarmedArmory }));
      } catch {}
    }
    return detail;
  } catch {
    if (lastPrewarmKey === cacheKey) lastPrewarmKey = '';
    return null;
  }
}

function resolveAuthoritativeClassName(charObj, fallbackMe) {
  if (!charObj) return '';
  const me = fallbackMe || state.myCharacter;
  const isMe = Boolean(
    me?.name && charObj?.name &&
    String(me.name).trim().toLowerCase() === String(charObj.name).trim().toLowerCase()
  );
  return (
    charObj?.profile?.className ||
    (isMe ? me?.profile?.className : '') ||
    charObj?.className ||
    (isMe ? me?.className : '') ||
    ''
  );
}

function isTransientBackendError(err) {
  const status = Number(err?.status || 0);
  if (status === 404 || status === 502 || status === 503 || status === 504) return true;
  const msg = String(err?.message || '').toLowerCase();
  return (
    msg.includes('failed to fetch') ||
    msg.includes('networkerror') ||
    msg.includes('load failed') ||
    msg.includes('http 404') ||
    msg.includes('http 502') ||
    msg.includes('http 503') ||
    msg.includes('http 504')
  );
}

function getActiveShopCharacterId() {
  const me = state.myCharacter;
  return String(me?.profile?.id || me?.id || me?.name || '').trim();
}

function ensureShopTrackerWidgetInSettings(settings) {
  if (!settings || !Array.isArray(settings.dashboardWidgets)) return settings;
  if (!settings.dashboardWidgets.some(w => w?.id === 'shop-tracker')) {
    const shifted = settings.dashboardWidgets.map((w, i) => ({
      ...w,
      order: (typeof w.order === 'number' ? w.order : i) + 1
    }));
    settings.dashboardWidgets = [
      { id: 'shop-tracker', title: 'Shop, Odyle Energy & Limits', enabled: true, order: 0, span: 2 },
      ...shifted
    ];
  }
  return settings;
}

function syncQuickVoiceVolumeChrome() {
  const pct = Math.max(0, Math.min(100, Math.round(getEffectiveVoiceVolume(state.settings?.voiceVolume) * 100)));
  if (pct > 0) lastNonZeroQuickVolPct = pct;
  const icon = pct === 0 ? '🔇' : pct < 50 ? '🔉' : '🔊';

  const card = document.getElementById('quick-voice-volume-card');
  const iconEl = document.getElementById('quick-voice-icon');
  const pctEl = document.getElementById('quick-voice-pct');
  const slider = document.getElementById('quick-voice-volume');

  if (card) card.classList.toggle('is-muted', pct === 0);
  if (iconEl) iconEl.textContent = icon;
  if (pctEl) {
    pctEl.textContent = `${pct}%`;
    pctEl.style.color = pct === 0 ? '#f87171' : '';
  }
  if (slider && !isDraggingQuickVol && Number(slider.value) !== pct) {
    slider.value = String(pct);
  }
}

function syncSettingsVoiceVolumeInline() {
  if (state.activeView !== 'settings' || !viewRoot) return;
  const pct = Math.max(0, Math.min(100, Math.round(getEffectiveVoiceVolume(state.settings?.voiceVolume) * 100)));
  const icon = pct === 0 ? '🔇' : pct < 50 ? '🔉' : '🔊';
  const slider = viewRoot.querySelector('#inp-voice-volume');
  const lbl = viewRoot.querySelector('#voice-volume-val');
  const ic1 = viewRoot.querySelector('#voice-volume-icon');
  const ic2 = viewRoot.querySelector('#voice-mute-btn-icon');
  if (slider && document.activeElement !== slider && Number(slider.value) !== pct) {
    slider.value = String(pct);
  }
  if (lbl) {
    lbl.textContent = pct === 0 ? t('Stumm (0%)', 'Muted (0%)') : `${pct}%`;
    lbl.style.color = pct === 0 ? '#f87171' : 'var(--accent)';
  }
  if (ic1) ic1.textContent = icon;
  if (ic2) ic2.textContent = icon;
}

function syncAllVoiceVolumeUis() {
  syncQuickVoiceVolumeChrome();
  if (state.activeView === 'timers' && typeof syncTimersVoiceVolume === 'function') {
    try { syncTimersVoiceVolume(viewRoot, ctx); } catch {}
  } else if (state.activeView === 'settings') {
    syncSettingsVoiceVolumeInline();
  }
}

function notifyDesktopHost(type, payload = {}) {
  try {
    window.chrome?.webview?.postMessage({ type, ...payload });
  } catch {
    // ignore outside WebView2 host
  }
}

export { playAlertChime };

function notify(message, type = 'info', duration = 3600) {
  if (!toastRoot) return;
  const el = document.createElement('div');
  el.className = `toast toast-${type}`;
  const icons = { success: '✓', error: '✕', warn: '⚠', info: '✦' };
  el.innerHTML = `<span style="font-weight:800;">${icons[type] || '✦'}</span><span>${escapeHtml(message)}</span>`;
  toastRoot.appendChild(el);
  setTimeout(() => {
    el.style.opacity = '0';
    el.style.transform = 'translateY(6px)';
    el.style.transition = 'opacity 0.2s ease, transform 0.2s ease';
    setTimeout(() => el.remove(), 220);
  }, duration);
}

function closeMeDropdown() {
  charPopoverOpen = false;
  charPopoverManualBindOpen = false;
  const wrap = document.getElementById('sidebar-char-wrap');
  const btn = document.getElementById('sidebar-char-card');
  const pop = document.getElementById('sidebar-char-popover');
  wrap?.classList.remove('open');
  btn?.setAttribute('aria-expanded', 'false');
  if (pop) {
    pop.classList.remove('open');
    pop.setAttribute('aria-hidden', 'true');
  }
}

function positionSidebarCharPopover() {
  const card = document.getElementById('sidebar-char-card');
  const pop = document.getElementById('sidebar-char-popover');
  if (!card || !pop || !charPopoverOpen) return;

  const rect = card.getBoundingClientRect();
  const popWidth = Math.min(316, window.innerWidth - 20);
  const margin = 10;

  // Prefer opening cleanly to the right of the sidebar card; fall back below if viewport is very narrow
  let left = rect.right + margin;
  let top = rect.top;

  if (left + popWidth > window.innerWidth - 10) {
    left = Math.max(10, Math.min(rect.left, window.innerWidth - popWidth - 10));
    top = rect.bottom + 8;
  }

  pop.style.left = `${Math.round(left)}px`;
  pop.style.top = `${Math.round(Math.max(10, top))}px`;

  // Clamp vertically after layout so popover never clips off bottom of viewport
  requestAnimationFrame(() => {
    if (!charPopoverOpen) return;
    const pr = pop.getBoundingClientRect();
    const maxTop = Math.max(10, window.innerHeight - pr.height - 12);
    if (pr.top > maxTop) {
      pop.style.top = `${Math.round(maxTop)}px`;
    }
  });
}

function syncPingChrome() {
  const barsEl = document.getElementById('topbar-ping-bars');
  const textEl = document.getElementById('topbar-ping-text');
  const pill = document.getElementById('topbar-ping-pill');
  if (!barsEl || !textEl) return;

  const ms = Number(state.livePing?.pingMs || 0);
  barsEl.innerHTML = renderSignalBars(ms);
  if (ms > 0) {
    textEl.textContent = `${ms} ms`;
    const color = ms <= 55 ? '#4ade80' : ms <= 115 ? '#fbbf24' : '#f87171';
    textEl.style.color = color;
    if (pill) {
      const host = state.livePing?.targetHost ? ` (${state.livePing.targetHost})` : '';
      pill.title = t(
        `Live-Ping: ${ms} ms${host} — klicken für Server & Ping`,
        `Live Ping: ${ms} ms${host} — click for Servers & Ping`
      );
    }
  } else {
    textEl.textContent = '-- ms';
    textEl.style.color = 'var(--text-muted)';
  }
}

async function refreshLivePing(regionOverride) {
  const region = regionOverride || state.myCharacter?.region || state.settings?.defaultRegion || 'eu';
  try {
    const snap = await api.getLivePing(region);
    if (snap && typeof snap === 'object') {
      state.livePing = {
        region: snap.region || region,
        pingMs: Number(snap.pingMs ?? snap.latencyMs ?? 0),
        pingSource: String(snap.pingSource || snap.source || 'tcp').toLowerCase(),
        targetHost: snap.targetHost || '',
        measuredAtUtc: snap.measuredAtUtc || new Date().toISOString(),
        status: snap.status || 'ok'
      };
      syncPingChrome();
      return state.livePing;
    }
  } catch {
    // Fallback to active server ping if /api/servers/ping is not yet reachable
    const mySrvName = (state.myCharacter?.serverName || state.settings?.defaultServer || '').toLowerCase();
    const srv = (state.servers || []).find(s => (s.name || '').toLowerCase() === mySrvName) || state.servers?.[0];
    if (srv?.pingMs > 0) {
      state.livePing = {
        region,
        pingMs: Number(srv.pingMs),
        targetHost: srv.name || '',
        measuredAtUtc: new Date().toISOString(),
        status: 'server'
      };
      syncPingChrome();
    }
  }
  return state.livePing;
}

function renderMeSwitcherDropdown() {
  const menu = document.getElementById('sidebar-char-popover');
  if (!menu) return;

  const roster = Array.isArray(state.roster) ? state.roster : [];
  const activeName = (state.myCharacter?.name || '').toLowerCase();
  const defaultRegion = (state.myCharacter?.region || state.settings?.defaultRegion || 'eu').toLowerCase();

  const itemsHtml = roster.length > 0
    ? roster.map((ch) => {
        const isCurrent = Boolean(ch.isActive) || (activeName && (ch.name || '').toLowerCase() === activeName);
        const clsName = resolveAuthoritativeClassName(ch, state.myCharacter);
        const col = classColor(clsName);
        const reg = String(ch.region || 'eu').toUpperCase();
        const imgUrl = ch.profileImageUrl || (isCurrent ? state.myCharacter?.profile?.profileImageUrl : '');
        const avatar = imgUrl
          ? `<img src="${escapeHtml(imgUrl)}" alt="" class="me-switcher-roster-img" referrerpolicy="no-referrer" style="border-color:${col};" />`
          : `<span class="me-switcher-roster-fallback" style="border-color:${col};">${renderClassIcon(clsName, 22)}</span>`;

        const removeKey = ch.id || ch.name;
        const removeLabel = t(`„${ch.name}“ aus der Liste entfernen`, `Remove "${ch.name}" from character list`);

        return `
          <div class="me-switcher-row ${isCurrent ? 'active' : ''}">
            <button type="button" class="me-switcher-item ${isCurrent ? 'active' : ''}" data-switch-char="${escapeHtml(ch.name)}" data-switch-server="${escapeHtml(ch.serverId || '')}" data-switch-region="${escapeHtml(ch.region || 'eu')}">
              <div class="flex gap-sm" style="min-width:0; align-items:center;">
                ${avatar}
                <div style="min-width:0;">
                  <div class="flex gap-sm" style="align-items:center;">
                    <strong style="font-size:0.82rem; overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">${escapeHtml(ch.name)}</strong>
                    ${isCurrent ? `<span class="badge badge-live" style="padding:0.05rem 0.35rem; font-size:0.62rem;">${t('Aktiv', 'Active')}</span>` : ''}
                  </div>
                  <div class="muted flex gap-sm" style="font-size:0.7rem; gap:4px; align-items:center;">
                    ${clsName ? renderClassIcon(clsName, 13) : ''}
                    <span style="overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">${escapeHtml(clsName || '-')}${ch.level ? ` · Lv.${ch.level}` : ''} · ${reg} ${escapeHtml(ch.serverName || '')}</span>
                  </div>
                </div>
              </div>
              ${ch.combatPower ? `<span class="mono muted" style="font-size:0.72rem; flex-shrink:0;">${formatNumber(ch.combatPower)}</span>` : ''}
            </button>
            <button type="button" class="sidebar-char-remove-btn" data-remove-char="${escapeHtml(removeKey)}" data-remove-char-name="${escapeHtml(ch.name)}" title="${escapeHtml(removeLabel)}" aria-label="${escapeHtml(removeLabel)}">✕</button>
          </div>
        `;
      }).join('')
    : `<div class="muted" style="padding:0.6rem 0.52rem; font-size:0.76rem; line-height:1.45;">
        ${t('Noch keine Account-Charaktere erkannt. Starte Aion 2 oder binde deinen Charakter unten manuell.', 'No account characters detected yet. Launch Aion 2 or bind your character manually below.')}
      </div>`;

  menu.innerHTML = `
    <div class="me-switcher-header">
      <span>${t('Meine Account-Charaktere', 'My Account Characters')}</span>
      <div class="flex gap-sm" style="align-items:center;">
        <span class="mono">${roster.length}</span>
        <button type="button" class="btn btn-xs" data-me-action="refresh" title="${t('Charakter von PlayNC synchronisieren', 'Sync character from PlayNC')}">↻</button>
      </div>
    </div>
    <div class="me-switcher-list">
      ${itemsHtml}
    </div>
    ${charPopoverManualBindOpen ? `
      <form class="me-switcher-bind-form" data-me-bind-form>
        <div class="me-switcher-bind-title">${t('Charakter manuell über PlayNC binden', 'Bind character manually via PlayNC')}</div>
        <div class="me-switcher-bind-row">
          <input type="text" name="charName" class="me-switcher-bind-input" autocomplete="off"
            placeholder="${t('Charaktername…', 'Character name…')}" required />
          <select name="region" class="me-switcher-bind-select" aria-label="Region">
            <option value="eu" ${defaultRegion === 'eu' ? 'selected' : ''}>EU</option>
            <option value="nae" ${(defaultRegion === 'nae' || defaultRegion === 'na') ? 'selected' : ''}>NAE</option>
            <option value="naw" ${defaultRegion === 'naw' ? 'selected' : ''}>NAW</option>
            <option value="la" ${defaultRegion === 'la' ? 'selected' : ''}>LA</option>
            <option value="as" ${defaultRegion === 'as' ? 'selected' : ''}>AS</option>
            <option value="kr" ${defaultRegion === 'kr' ? 'selected' : ''}>KR</option>
            <option value="tw" ${defaultRegion === 'tw' ? 'selected' : ''}>TW</option>
          </select>
        </div>
        <div class="flex gap-sm" style="justify-content:flex-end;">
          <button type="button" class="btn btn-xs" data-me-action="cancel-bind">${t('Abbrechen', 'Cancel')}</button>
          <button type="submit" class="btn btn-xs btn-primary">🔗 ${t('Binden', 'Bind')}</button>
        </div>
      </form>
    ` : ''}
    <div class="me-switcher-footer">
      <button type="button" class="btn btn-xs btn-primary" style="flex:1;" data-me-action="open-armory">🛡 ${t('In Armory öffnen', 'Open in Armory')}</button>
      <button type="button" class="btn btn-xs" style="flex:1;" data-me-action="toggle-bind">🔗 ${t('Charakter manuell binden', 'Bind Manually')}</button>
    </div>
  `;

  menu.querySelectorAll('[data-switch-char]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const name = btn.dataset.switchChar;
      const serverId = Number(btn.dataset.switchServer) || 0;
      const region = btn.dataset.switchRegion || 'eu';
      closeMeDropdown();
      try {
        notify(t(`Wechsle zu ${name}…`, `Switching to ${name}…`), 'info', 2000);
        const updated = await api.switchMe({ name, serverId, region });
        if (updated) state.myCharacter = updated;
        await refreshAll();
        notify(
          t(`Aktiver Charakter: ${state.myCharacter?.name || name}`, `Active character: ${state.myCharacter?.name || name}`),
          'success',
          2600
        );
      } catch (err) {
        notify(err?.message || t('Wechsel fehlgeschlagen', 'Switch failed'), 'error');
      }
    });
  });

  menu.querySelectorAll('[data-remove-char]').forEach((delBtn) => {
    delBtn.addEventListener('click', async (e) => {
      e.stopPropagation();
      e.preventDefault();
      const removeKey = delBtn.dataset.removeChar;
      const charName = delBtn.dataset.removeCharName || removeKey;
      if (!removeKey) return;
      delBtn.disabled = true;
      try {
        const res = await api.removeAccountCharacter(removeKey);
        const langCode = getPlayNcLang();
        const [rosterRes, meRes, checklistsRes] = await Promise.allSettled([
          api.getRoster(),
          api.getCharacterMe(langCode),
          api.getChecklists(langCode)
        ]);
        if (rosterRes.status === 'fulfilled' && Array.isArray(rosterRes.value)) {
          state.roster = rosterRes.value;
        } else if (Array.isArray(res?.roster)) {
          state.roster = res.roster;
        } else {
          state.roster = (state.roster || []).filter(
            (c) => String(c.id || '').toLowerCase() !== String(removeKey).toLowerCase() &&
                   String(c.name || '').toLowerCase() !== String(charName).toLowerCase()
          );
        }

        if (meRes.status === 'fulfilled' && meRes.value) {
          state.myCharacter = meRes.value;
        } else {
          try {
            const fallbackMe = await api.getMe(langCode);
            if (fallbackMe) state.myCharacter = fallbackMe;
          } catch {}
        }

        // If the removed character was previously active and no replacement is marked active, sync cleanly
        const stillMatchesRemoved = state.myCharacter?.name &&
          String(state.myCharacter.name).toLowerCase() === String(charName).toLowerCase() &&
          !(state.roster || []).some((c) => String(c.name || '').toLowerCase() === String(charName).toLowerCase());
        if (stillMatchesRemoved) {
          const nextActive = (state.roster || []).find((c) => c.isActive) || (state.roster || [])[0];
          if (nextActive) {
            try {
              const switched = await api.switchMe({
                name: nextActive.name,
                serverId: nextActive.serverId || 0,
                region: nextActive.region || 'eu'
              });
              if (switched) state.myCharacter = switched;
            } catch {}
          } else {
            state.myCharacter = { detected: false, name: '' };
          }
        }

        if (checklistsRes.status === 'fulfilled' && checklistsRes.value) {
          state.checklists = checklistsRes.value;
        }

        lastPrewarmKey = '';
        renderSidebarCharacterCard();
        renderMeSwitcherDropdown();
        positionSidebarCharPopover();
        syncShellChrome();
        if (state.activeView === 'dashboard' || state.activeView === 'checklists') {
          renderActiveView();
        }
        notify(
          t(`Charakter „${charName}“ entfernt`, `Removed character "${charName}"`),
          'success',
          2600
        );
      } catch (err) {
        delBtn.disabled = false;
        notify(err?.message || t('Entfernen fehlgeschlagen', 'Failed to remove character'), 'error');
      }
    });
  });

  menu.querySelector('[data-me-action="open-armory"]')?.addEventListener('click', () => {
    closeMeDropdown();
    const me = state.myCharacter;
    if (me?.profile?.id) {
      navigate('armory', {
        characterId: me.profile.id,
        serverId: me.serverId || me.profile.serverId || '',
        region: me.region || me.profile.region || undefined
      });
    } else {
      navigate('armory');
    }
  });

  menu.querySelector('[data-me-action="refresh"]')?.addEventListener('click', () => {
    closeMeDropdown();
    refreshMyCharacter();
  });

  menu.querySelector('[data-me-action="toggle-bind"]')?.addEventListener('click', (e) => {
    e.stopPropagation();
    charPopoverManualBindOpen = !charPopoverManualBindOpen;
    renderMeSwitcherDropdown();
    positionSidebarCharPopover();
    if (charPopoverManualBindOpen) {
      setTimeout(() => menu.querySelector('input[name="charName"]')?.focus(), 15);
    }
  });

  menu.querySelector('[data-me-action="cancel-bind"]')?.addEventListener('click', (e) => {
    e.stopPropagation();
    charPopoverManualBindOpen = false;
    renderMeSwitcherDropdown();
    positionSidebarCharPopover();
  });

  menu.querySelector('[data-me-bind-form]')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const form = e.currentTarget;
    const name = (form.querySelector('input[name="charName"]')?.value || '').trim();
    const region = form.querySelector('select[name="region"]')?.value || defaultRegion || 'eu';
    if (!name) return;
    const submitBtn = form.querySelector('button[type="submit"]');
    if (submitBtn) submitBtn.disabled = true;
    try {
      notify(t(`Suche ${name} live bei PlayNC…`, `Looking up ${name} live on PlayNC…`), 'info', 2400);
      const updated = await api.bindMe({ name, region });
      if (updated) state.myCharacter = updated;
      closeMeDropdown();
      await refreshAll();
      notify(
        updated?.armorySynced
          ? t(`✨ ${updated.name} live verknüpft!`, `✨ Linked ${updated.name} live!`)
          : (updated?.statusMessage || t(`Charakter ${name} gebunden.`, `Bound character ${name}.`)),
        updated?.armorySynced ? 'success' : 'warn',
        3600
      );
    } catch (err) {
      notify(err?.message || t('Manuelles Binden fehlgeschlagen', 'Manual bind failed'), 'error');
      if (submitBtn) submitBtn.disabled = false;
    }
  });
}

function renderSidebarCharacterCard() {
  const s = state.settings;
  const me = state.myCharacter;
  const p = me?.profile;
  const card = document.getElementById('sidebar-char-card');
  const nameEl = document.getElementById('sidebar-char-name');
  const classPill = document.getElementById('sidebar-char-class-pill');
  const serverPill = document.getElementById('sidebar-char-server-pill');
  const portraitEl = document.getElementById('sidebar-char-portrait');
  if (!card || !nameEl || !portraitEl) return;

  const renderFallback = (clsName, charName, isDetected, cpVal = 0) => {
    const col = clsName ? classColor(clsName) : 'var(--accent)';
    portraitEl.innerHTML = `
      <div class="sidebar-char-fallback ${clsName ? 'has-class' : ''}" style="--char-class-color:${col};">
        <div class="sidebar-char-silhouette" aria-hidden="true"></div>
        <div class="sidebar-char-fallback-emblem">
          ${clsName ? renderClassIcon(clsName, 48) : `<span class="sidebar-char-fallback-icon">${isDetected && charName ? escapeHtml(charName.slice(0, 2).toUpperCase()) : '👤'}</span>`}
        </div>
        ${!isDetected ? `<span class="sidebar-char-fallback-hint">${t('Charakter verknüpfen', 'Link character')}</span>` : ''}
      </div>
      ${cpVal ? `<span class="sidebar-char-cp-chip mono" title="${t('Kampfkraft', 'Combat Power')}">⚔ ${formatNumber(cpVal)}</span>` : ''}
    `;
  };

  if (me?.detected && me.name) {
    const cls = p?.className || me?.className || '';
    const col = cls ? classColor(cls) : 'var(--accent)';
    const reg = (me?.region || p?.region || s?.defaultRegion || 'eu').toUpperCase();
    const srv = me?.serverName || p?.server || s?.defaultServer || '';
    const lvl = p?.level || me?.level || 0;
    const cp = p?.combatPower || me?.combatPower || 0;
    const imgUrl = p?.profileImageUrl || me?.profileImageUrl || '';

    card.classList.add('has-character');
    card.style.setProperty('--char-class-color', col);
    card.title = [me.name, cls && (lvl ? `${cls} Lv.${lvl}` : cls), `${reg} ${srv}`.trim()].filter(Boolean).join(' · ');

    nameEl.textContent = me.name;

    if (classPill) {
      if (cls) {
        classPill.innerHTML = `${renderClassIcon(cls, 13)}<span>${escapeHtml(cls)}${lvl ? ` · ${lvl}` : ''}</span>`;
        classPill.style.display = 'inline-flex';
        classPill.style.borderColor = `${col}66`;
      } else {
        classPill.innerHTML = '';
        classPill.style.display = 'none';
      }
    }

    if (serverPill) {
      const srvLabel = `${reg}${srv ? ` · ${srv}` : ''}`;
      serverPill.textContent = srvLabel;
      serverPill.style.display = srvLabel ? 'inline-flex' : 'none';
    }

    if (imgUrl) {
      portraitEl.innerHTML = `
        <img class="sidebar-char-portrait-img" src="${escapeHtml(imgUrl)}" alt="${escapeHtml(me.name)}" referrerpolicy="no-referrer" loading="eager" decoding="async" />
        <div class="sidebar-char-portrait-vignette" aria-hidden="true"></div>
        ${cp ? `<span class="sidebar-char-cp-chip mono" title="${t('Kampfkraft', 'Combat Power')}">⚔ ${formatNumber(cp)}</span>` : ''}
      `;
      const img = portraitEl.querySelector('img');
      img?.addEventListener('error', () => {
        renderFallback(cls, me.name, true, cp);
      }, { once: true });
    } else {
      renderFallback(cls, me.name, true, cp);
    }
  } else {
    card.classList.remove('has-character');
    card.style.removeProperty('--char-class-color');
    card.title = t('Charakter verknüpfen oder wechseln', 'Link or switch character');
    nameEl.textContent = t('Charakter binden', 'Link Character');
    if (classPill) {
      classPill.innerHTML = '';
      classPill.style.display = 'none';
    }
    if (serverPill) {
      serverPill.textContent = '';
      serverPill.style.display = 'none';
    }
    renderFallback('', '', false, 0);
  }
}

function applyStaticI18n() {
  const lang = getActiveLanguage();
  if (state.settings && state.settings.language !== lang) {
    state.settings.language = lang;
  }
  if (typeof window !== 'undefined') {
    window.__aetherLang = lang;
  }
  if (document.documentElement) {
    document.documentElement.lang = lang;
  }

  document.querySelectorAll('[data-i18n-de]').forEach((el) => {
    const val = lang === 'en' ? el.getAttribute('data-i18n-en') : el.getAttribute('data-i18n-de');
    if (val !== null) el.textContent = val;
  });

  document.querySelectorAll('[data-i18n-title-de]').forEach((el) => {
    const val = lang === 'en' ? el.getAttribute('data-i18n-title-en') : el.getAttribute('data-i18n-title-de');
    if (val !== null) el.setAttribute('title', val);
  });

  document.getElementById('btn-lang-de')?.classList.toggle('active', lang === 'de');
  document.getElementById('btn-lang-en')?.classList.toggle('active', lang === 'en');
  return lang;
}

function syncShellChrome() {
  const s = state.settings;
  applyStaticI18n();

  // Sidebar Large Character Portrait Card & Switcher Popover
  renderSidebarCharacterCard();
  if (charPopoverOpen) {
    renderMeSwitcherDropdown();
    positionSidebarCharPopover();
  }
  syncUpdaterButtonChrome();
  if (patcherOpen) renderPatcherModal();

  // Desktop Client chrome adjustments
  const desktopPill = document.getElementById('topbar-desktop-pill');
  if (desktopPill) {
    desktopPill.style.display = isDesktopClient ? 'inline-flex' : 'none';
  }

  // Overlay Lock Toggle button states (Sidebar + Topbar)
  const locked = Boolean(s?.overlay?.clickThrough);
  const lockBtn = document.getElementById('btn-quick-overlay-lock');
  const lockIcon = document.getElementById('quick-lock-icon');
  const lockLabel = document.getElementById('quick-lock-label');
  if (lockBtn && lockIcon && lockLabel) {
    lockBtn.classList.toggle('overlay-locked', locked);
    lockIcon.textContent = locked ? '🔓' : '🔒';
    lockLabel.textContent = locked
      ? t('Overlay entsperren', 'Unlock Overlay')
      : t('Overlay sperren', 'Lock Overlay');
  }

  const topLockBtn = document.getElementById('btn-topbar-overlay-lock');
  const topLockIcon = document.getElementById('topbar-lock-icon');
  const topLockText = document.getElementById('topbar-lock-text');
  if (topLockBtn && topLockIcon && topLockText) {
    topLockBtn.classList.toggle('is-locked', locked);
    topLockIcon.textContent = locked ? '🔒' : '🔓';
    topLockText.textContent = locked
      ? t('Entsperren', 'Unlock')
      : t('Overlay frei', 'Unlocked');
  }

  // Dynamic Topbar Shortcut Pill & Navigation History tooltips
  const searchHotkey = formatHotkeyDisplay(s?.quickSearchHotkey || 'Ctrl+K');
  const searchKbd = document.getElementById('topbar-search-kbd');
  const searchBtn = document.getElementById('btn-global-search');
  if (searchKbd) searchKbd.textContent = searchHotkey;
  if (searchBtn) {
    searchBtn.title = t(`Globale Suche öffnen (${searchHotkey})`, `Open Global Search (${searchHotkey})`);
  }
  const overlayEditCombo = formatHotkeyDisplay(s?.overlay?.hotkeyControls || 'Alt+E');
  const qaEditBtn = document.getElementById('btn-quick-overlay-edit');
  const qaEditLbl = qaEditBtn?.querySelector('.action-label');
  if (qaEditLbl) {
    qaEditLbl.textContent = `Overlay Edit (${overlayEditCombo})`;
  }
  syncNavHistoryButtons();

  syncPingChrome();
  syncCombatChrome(state.combat);
  syncQuickVoiceVolumeChrome();

  // Active nav highlighting
  const activeKey = state.activeNavKey || state.activeView;
  document.querySelectorAll('#sidebar-nav .nav-item').forEach((btn) => {
    const key = btn.dataset.navKey || btn.dataset.view;
    btn.classList.toggle('active', key === activeKey);
  });
}

function syncCombatChrome(snap) {
  const badge = document.getElementById('topbar-mode-badge');
  const text = document.getElementById('topbar-mode-text');
  const simBtn = document.getElementById('btn-quick-sim');
  const simLabel = document.getElementById('quick-sim-label');

  const mode = snap?.mode || 'idle';
  const active = Boolean(snap?.active);

  if (badge && text) {
    badge.classList.remove('badge-live', 'badge-sim', 'badge-idle');
    const dot = badge.querySelector('.dot');
    if (dot) dot.className = 'dot';

    if (mode === 'npcap' && active) {
      badge.classList.add('badge-live');
      if (dot) dot.classList.add('dot-online', 'live-pulse');
      if (snap?.inCombat) {
        text.textContent = t(`⚔ IM KAMPF · ${formatNumber(snap.partyDps || 0)} DPS`, `⚔ IN COMBAT · ${formatNumber(snap.partyDps || 0)} DPS`);
      } else if (snap?.streamSynchronized) {
        text.textContent = t('Aion 2 Live', 'Aion 2 Running');
      } else if (snap?.gameProcessDetected) {
        text.textContent = t('Aion 2 läuft', 'Aion 2 Running');
      } else {
        text.textContent = t('Npcap Bereit', 'Npcap Ready');
      }
    } else if (mode === 'simulator' && active) {
      badge.classList.add('badge-sim');
      if (dot) dot.classList.add('dot-busy', 'live-pulse');
      text.textContent = `Sim · ${formatNumber(snap.partyDps || 0)} DPS`;
    } else if (snap?.gameProcessDetected) {
      badge.classList.add('badge-live');
      if (dot) dot.classList.add('dot-online');
      text.textContent = t('Aion 2 läuft', 'Aion 2 Running');
    } else {
      badge.classList.add('badge-idle');
      if (dot) dot.classList.add('dot-maintenance');
      text.textContent = t('Bereit', 'Idle');
    }
  }

  if (simBtn && simLabel) {
    const simRunning = mode === 'simulator' && active;
    simBtn.classList.toggle('sim-active', simRunning);
    simLabel.textContent = simRunning ? t('Sim stoppen', 'Stop Sim') : t('Sim starten', 'Start Sim');
    const iconSpan = simBtn.querySelector('span:first-child');
    if (iconSpan) iconSpan.textContent = simRunning ? '⏹' : '▶';
  }
}

async function saveSettings(nextSettings, { silent = false, rerender = false } = {}) {
  const prevLang = getActiveLanguage();
  const nextLang = nextSettings?.language === 'en' ? 'en' : (nextSettings?.language === 'de' ? 'de' : prevLang);
  const langChanged = nextLang !== prevLang;

  state.settings = nextSettings;
  state.settings.language = nextLang;
  if (langChanged) {
    setActiveLanguage(nextLang, { markUserIntent: true });
  }
  applyTheme(state.settings);
  syncShellChrome();

  try {
    const saved = await api.saveSettings(state.settings);
    if (saved) {
      if (isWithinLanguageLockWindow(5000)) {
        saved.language = getLanguageLockTarget();
      }
      state.settings = ensureShopTrackerWidgetInSettings(saved);
      setActiveLanguage(state.settings.language, { markUserIntent: false });
      applyTheme(state.settings);
      syncShellChrome();
    }
    if (!silent) {
      notify(t('Einstellungen gespeichert', 'Settings saved'), 'success', 2200);
    }
  } catch (err) {
    notify(t(`Speichern fehlgeschlagen: ${err.message}`, `Failed to save: ${err.message}`), 'error');
  }

  if (langChanged) {
    await handleLanguageSwitchReload(nextLang);
    return state.settings;
  }

  if (rerender) {
    renderActiveView();
  }
  return state.settings;
}

async function handleLanguageSwitchReload(lang) {
  if (isSwitchingLang) return;
  isSwitchingLang = true;
  setGlobalLoading(true);
  const playNcLang = lang === 'en' ? 'en-US' : 'de-DE';

  try {
    // Clear ALL language-sensitive caches immediately so zero stale language strings remain
    state.myCharacter = null;
    state.shopTracker = null;
    state.prewarmedArmory = null;
    state.databaseCategories = null;
    lastPrewarmKey = '';
    state.languageRevision = (state.languageRevision || 0) + 1;
    syncShellChrome();

    try {
      window.dispatchEvent(new CustomEvent('aetherlog:language-changed', { detail: { lang, playNcLang } }));
    } catch {}
    renderChangelogWhatsNewBanner();

    // Immediately re-render current view so static chrome & labels flip instantaneously
    renderActiveView();

    // Refresh character from PlayNC + localized Wiki categories in target language
    const tasks = [
      api.refreshCharacter(playNcLang).catch(() => api.refreshMe(playNcLang))
    ];
    if (state.activeView === 'database') {
      tasks.push(
        api.getDatabaseCategories(playNcLang)
          .then((cats) => { if (cats) state.databaseCategories = cats; })
          .catch(() => {})
      );
    }
    await Promise.allSettled(tasks);

    await refreshAll({ langOverride: playNcLang });
    void prewarmActiveArmoryCharacter(playNcLang);
  } finally {
    setGlobalLoading(false);
    isSwitchingLang = false;
  }
}

async function switchLanguage(lang) {
  const normalized = lang === 'en' ? 'en' : 'de';
  if (getActiveLanguage() === normalized && state.settings?.language === normalized) return;

  // Lock language immediately in memory, window.__aetherLang & localStorage so in-flight SSE frames cannot revert it
  setActiveLanguage(normalized, { markUserIntent: true });
  const next = structuredClone(state.settings);
  next.language = normalized;
  state.settings = next;
  applyTheme(next);
  applyStaticI18n();
  syncShellChrome();

  try {
    const saved = await api.saveSettings(next);
    if (saved) {
      saved.language = normalized;
      state.settings = ensureShopTrackerWidgetInSettings(saved);
      setActiveLanguage(normalized, { markUserIntent: true });
      applyTheme(state.settings);
      applyStaticI18n();
      syncShellChrome();
    }
  } catch {
    // keep local user-chosen language locked
    setActiveLanguage(normalized, { markUserIntent: true });
  }

  notify(
    normalized === 'en' ? 'Switched language to English — syncing live data…' : 'Sprache auf Deutsch umgestellt — synchronisiere Live-Daten…',
    'info',
    2200
  );
  await handleLanguageSwitchReload(normalized);
}

async function refreshMyCharacter() {
  if (isRefreshingMe) return state.myCharacter;
  isRefreshingMe = true;
  const btn = document.getElementById('btn-global-refresh');
  btn?.classList.add('spinning');
  if (btn) btn.disabled = true;

  try {
    const langCode = getPlayNcLang();
    notify(t('Synchronisiere Charakter live von PlayNC…', 'Syncing character live from PlayNC…'), 'info', 2200);
    const updated = await api.refreshMe(langCode).catch(() => api.refreshCharacter(langCode));
    if (updated) state.myCharacter = updated;
    state.languageRevision = (state.languageRevision || 0) + 1;
    await refreshAll({ langOverride: langCode });
    const name = state.myCharacter?.name;
    notify(
      name
        ? t(`↻ ${name} live aktualisiert!`, `↻ ${name} refreshed live!`)
        : t('↻ Live-Daten aktualisiert!', '↻ Live data refreshed!'),
      'success',
      2800
    );
    return state.myCharacter;
  } catch (err) {
    notify(t(`Aktualisierung fehlgeschlagen: ${err?.message || err}`, `Refresh failed: ${err?.message || err}`), 'error');
    return state.myCharacter;
  } finally {
    isRefreshingMe = false;
    btn?.classList.remove('spinning');
    if (btn) btn.disabled = false;
  }
}

async function refreshShopTracker({ characterId, langOverride, retries = 1 } = {}) {
  const charId = characterId !== undefined ? characterId : getActiveShopCharacterId();
  const langCode = langOverride || getPlayNcLang();
  const maxAttempts = Math.max(1, Number(retries) + 1);
  state.shopTrackerStatus = 'loading';
  state.shopTrackerError = '';

  for (let attempt = 0; attempt < maxAttempts; attempt++) {
    try {
      const data = await api.getShopTracker(charId, langCode);
      if (data && (Array.isArray(data.items) || Array.isArray(data.entries) || Array.isArray(data))) {
        state.shopTracker = data;
        state.shopTrackerStatus = 'ready';
        state.shopTrackerError = '';
        return state.shopTracker;
      }
      state.shopTrackerStatus = state.shopTracker ? 'ready' : 'error';
      return state.shopTracker;
    } catch (err) {
      const transient = isTransientBackendError(err);
      if (transient && attempt < maxAttempts - 1) {
        await new Promise((r) => setTimeout(r, 650 * (attempt + 1)));
        continue;
      }
      state.shopTrackerStatus = transient ? 'restarting' : 'error';
      state.shopTrackerError = transient
        ? t('Backend startet gerade neu — bitte kurz warten.', 'Backend is starting/restarting — please wait a moment.')
        : (err?.message || t('Shop-Übersicht nicht erreichbar.', 'Shop overview unavailable.'));
      return state.shopTracker;
    }
  }
  return state.shopTracker;
}

async function refreshAll({ langOverride } = {}) {
  // Always resolve saved settings FIRST on cold boot so initial checklists, timers, shop tracker
  // and character profile immediately fetch in the user's persisted EN/DE language!
  if (!langOverride) {
    try {
      const savedSettings = await api.getSettings();
      if (savedSettings) {
        if (isWithinLanguageLockWindow(5000)) {
          savedSettings.language = getLanguageLockTarget();
        }
        state.settings = ensureShopTrackerWidgetInSettings(savedSettings);
        setActiveLanguage(state.settings.language, { markUserIntent: false });
        setLiveVoiceVolume(state.settings.voiceVolume);
        applyTheme(state.settings);
      }
    } catch {
      // fall back to current in-memory settings
    }
  }

  const region = state.myCharacter?.region || state.settings?.defaultRegion || 'eu';
  const serverId = state.myCharacter?.serverId || state.myCharacter?.profile?.serverId || '';
  const initialCharId = getActiveShopCharacterId();
  const langCode = langOverride || getPlayNcLang();

  const results = await Promise.allSettled([
    langOverride ? api.getSettings() : Promise.resolve(state.settings),
    api.getHealth(),
    api.getTimers(langCode, region, serverId),
    api.getChecklists(langCode),
    api.getBuilds(),
    api.getServers(region, langCode),
    api.getPinned(),
    api.getCombatState(),
    api.getMe(langCode),
    api.getRoster(),
    api.getOverlayLayouts(),
    api.getShopTracker(initialCharId, langCode),
    api.getPreBuilderDrafts()
  ]);

  if (results[0].status === 'fulfilled' && results[0].value) {
    const incomingSettings = results[0].value;
    if (isWithinLanguageLockWindow(5000)) {
      incomingSettings.language = getLanguageLockTarget();
    } else if (langOverride) {
      incomingSettings.language = String(langOverride).toLowerCase().startsWith('en') ? 'en' : 'de';
    }
    state.settings = ensureShopTrackerWidgetInSettings(incomingSettings);
    setActiveLanguage(state.settings.language, { markUserIntent: false });
    setLiveVoiceVolume(state.settings.voiceVolume);
    applyTheme(state.settings);
  }
  if (results[1].status === 'fulfilled' && results[1].value) {
    state.health = results[1].value;
  }
  if (results[2].status === 'fulfilled' && Array.isArray(results[2].value)) {
    state.timers = results[2].value;
  }
  if (results[3].status === 'fulfilled' && results[3].value) {
    state.checklists = results[3].value;
  }
  if (results[4].status === 'fulfilled' && Array.isArray(results[4].value)) {
    state.builds = results[4].value;
  }
  if (results[5].status === 'fulfilled' && Array.isArray(results[5].value)) {
    state.servers = results[5].value;
  }
  if (results[6].status === 'fulfilled' && Array.isArray(results[6].value)) {
    state.pinned = results[6].value;
  }
  if (results[7].status === 'fulfilled' && results[7].value) {
    state.combat = results[7].value;
  }
  if (results[8].status === 'fulfilled' && results[8].value) {
    state.myCharacter = results[8].value;
  }
  if (results[9].status === 'fulfilled' && Array.isArray(results[9].value)) {
    state.roster = results[9].value;
  }
  if (results[10].status === 'fulfilled' && Array.isArray(results[10].value)) {
    state.overlayLayouts = results[10].value;
  }
  if (results[11].status === 'fulfilled' && results[11].value) {
    state.shopTracker = results[11].value;
    state.shopTrackerStatus = 'ready';
    state.shopTrackerError = '';
  } else if (results[11].status === 'rejected') {
    state.shopTrackerStatus = isTransientBackendError(results[11].reason) ? 'restarting' : 'error';
  }
  if (results[12]?.status === 'fulfilled' && Array.isArray(results[12].value)) {
    state.prebuilderDrafts = results[12].value;
  }

  const effectiveLangCode = langOverride || getPlayNcLang();
  const effectiveRegion = state.myCharacter?.region || state.settings?.defaultRegion || 'eu';
  const effectiveServerId = state.myCharacter?.serverId || state.myCharacter?.profile?.serverId || '';
  const effectiveCharId = getActiveShopCharacterId();
  const followUps = [];

  if (effectiveLangCode !== langCode) {
    followUps.push(
      api.getChecklists(effectiveLangCode)
        .then((cl) => { if (cl) state.checklists = cl; })
        .catch(() => {})
    );
  }
  if (effectiveRegion !== region || effectiveLangCode !== langCode) {
    followUps.push(
      api.getServers(effectiveRegion, effectiveLangCode)
        .then((srvs) => { if (Array.isArray(srvs)) state.servers = srvs; })
        .catch(() => {})
    );
  }
  if (effectiveRegion !== region || String(effectiveServerId) !== String(serverId) || effectiveLangCode !== langCode) {
    followUps.push(
      api.getTimers(effectiveLangCode, effectiveRegion, effectiveServerId)
        .then((tms) => { if (Array.isArray(tms)) state.timers = tms; })
        .catch(() => {})
    );
  }
  if ((effectiveCharId && effectiveCharId !== initialCharId) || effectiveLangCode !== langCode || !state.shopTracker) {
    followUps.push(
      refreshShopTracker({ characterId: effectiveCharId, langOverride: effectiveLangCode, retries: 1 })
        .catch(() => {})
    );
  }
  if (followUps.length > 0) {
    await Promise.allSettled(followUps);
  }

  refreshLivePing(effectiveRegion);
  syncShellChrome();
  renderActiveView();
}

const VALID_VIEWS = [
  'dashboard',
  'armory',
  'prebuilder',
  'dps',
  'pvp',
  'timers',
  'checklists',
  'servers',
  'overlayEditor',
  'database',
  'rankings',
  'shopRotation',
  'settings',
  'changelog'
];

function openCharacterInArmory(target, serverIdArg, regionArg) {
  if (!target) {
    navigate('armory');
    return;
  }
  if (typeof target === 'string') {
    const clean = target.trim();
    if (!clean) {
      navigate('armory');
      return;
    }
    if (/^\d+$/.test(clean) || clean.length > 24) {
      navigate('armory', {
        characterId: clean,
        serverId: serverIdArg || '',
        region: regionArg || undefined,
        directCharacter: {
          characterId: clean,
          serverId: serverIdArg || '',
          region: regionArg || 'eu'
        }
      });
    } else {
      state.armoryQuickSearch = clean;
      navigate('armory', {
        serverId: serverIdArg || '',
        region: regionArg || undefined,
        directCharacter: {
          name: clean,
          serverId: serverIdArg || '',
          region: regionArg || 'eu'
        }
      });
    }
    return;
  }
  const id = String(target.characterId || target.id || '').trim();
  const name = String(target.name || target.characterName || '').trim();
  const serverId = target.serverId || serverIdArg || '';
  const serverSlug = target.serverSlug || '';
  const serverName = target.serverName || target.server || '';
  const region = target.region || regionArg || undefined;
  const directCharacter = {
    name,
    region: region || 'eu',
    serverId,
    serverSlug,
    serverName,
    characterId: id,
    classKey: target.classKey || target.className || '',
    raceId: target.raceId ?? null
  };
  if (name) {
    state.armoryQuickSearch = name;
  }
  navigate('armory', {
    characterId: id || undefined,
    serverId: serverId || serverSlug || serverName || '',
    region,
    directCharacter
  });
}

function navigate(view, opts = {}) {
  let navKey = view;
  let normalized = view;
  if (view === 'builds') {
    normalized = 'prebuilder';
    navKey = 'prebuilder';
  } else if (view === 'overlayLayouts') {
    normalized = 'overlayEditor';
    navKey = 'overlayEditor';
    state.overlayEditorInitialTab = 'layouts';
  } else if (view === 'overlayEditor') {
    navKey = 'overlayEditor';
    state.overlayEditorInitialTab = opts?.tab || 'editor';
  } else if (view === 'shop-rotation') {
    normalized = 'shopRotation';
    navKey = 'shopRotation';
  } else if (view === 'patch-notes' || view === 'releases') {
    normalized = 'changelog';
    navKey = 'changelog';
  }

  const prevView = state.activeView;
  const target = VALID_VIEWS.includes(normalized) ? normalized : 'dashboard';
  if (prevView !== target) {
    if (prevView === 'pvp') try { cleanupPvp(); } catch {}
    if (prevView === 'prebuilder') try { cleanupPreBuilder(); } catch {}
    if (prevView === 'overlayEditor') try { cleanupOverlayEditor(); } catch {}
  }

  state.activeView = target;
  state.activeNavKey = navKey;
  if (opts?.directCharacter && typeof opts.directCharacter === 'object') {
    const dc = { ...opts.directCharacter };
    if (typeof window !== 'undefined') {
      window.__aetherPendingArmoryDirect = dc;
    }
    if (dc.characterId || dc.id) {
      state.selectedArmoryCharacterId = dc.characterId || dc.id;
    }
    if (dc.serverId || dc.serverSlug || dc.serverName) {
      state.selectedArmoryServerId = dc.serverId || dc.serverSlug || dc.serverName;
    }
    if (dc.region) {
      state.selectedArmoryRegion = dc.region;
    }
  }
  if (opts?.characterId) {
    state.selectedArmoryCharacterId = opts.characterId;
    state.selectedArmoryServerId = opts.serverId ?? null;
  }
  if (opts?.region) {
    state.selectedArmoryRegion = opts.region;
  }

  if (!opts?.fromHistory) {
    let subTarget = opts?.subTarget ?? null;
    if (!subTarget) {
      if (opts?.directCharacter || opts?.characterId) {
        subTarget = {
          ...(opts.characterId ? { characterId: opts.characterId } : {}),
          ...(opts.serverId !== undefined ? { serverId: opts.serverId } : {}),
          ...(opts.region ? { region: opts.region } : {}),
          ...(opts.directCharacter ? { directCharacter: opts.directCharacter } : {})
        };
      } else if (opts?.tab) {
        subTarget = { tab: opts.tab };
      }
    }
    pushNavHistory({ view: target, navKey, subTarget });
  } else {
    syncNavHistoryButtons();
  }

  applyStaticI18n();
  syncShellChrome();
  renderActiveView();
  if (opts?.directCharacter && typeof window !== 'undefined') {
    try {
      window.dispatchEvent(new CustomEvent('aetherlog:armory-direct', { detail: opts.directCharacter }));
    } catch {}
  }
}

// ==================== GLOBAL SEARCH (Ctrl+K) ====================

function closeCmdk() {
  cmdkOpen = false;
  if (cmdkRoot) {
    cmdkRoot.innerHTML = '';
    cmdkRoot.setAttribute('aria-hidden', 'true');
  }
}

function openCmdk() {
  cmdkOpen = true;
  cmdkQuery = '';
  renderCmdk();
  setTimeout(() => {
    const inp = cmdkRoot?.querySelector('[data-cmdk-input]');
    inp?.focus();
  }, 15);
}

function renderCmdk() {
  if (!cmdkRoot || !cmdkOpen) return;
  cmdkRoot.setAttribute('aria-hidden', 'false');

  const q = cmdkQuery.trim().toLowerCase();
  const navEntries = [
    { view: 'dashboard', icon: '❖', title: t('Home / Dashboard', 'Home / Dashboard'), group: t('Übersicht', 'Overview') },
    { view: 'overlayEditor', icon: '🪟', title: t('Overlay & Layouts', 'Overlay & Layouts'), group: t('Übersicht', 'Overview') },
    { view: 'overlayLayouts', icon: '⧉', title: t('Overlay-Layouts & Codes', 'Overlay Layouts & Codes'), group: t('Übersicht', 'Overview') },
    { view: 'database', icon: '📚', title: t('Aion 2 Wiki & DB', 'Aion 2 Wiki & DB'), group: t('Übersicht', 'Overview') },
    { view: 'rankings', icon: '🏆', title: t('Rankings', 'Rankings'), group: t('Übersicht', 'Overview') },
    { view: 'shopRotation', icon: '🛍', title: t('Shop-Rotation', 'Shop Rotation'), group: t('Übersicht', 'Overview') },
    { view: 'dps', icon: '⚔', title: 'Live DPS & Logs', group: t('Im Spiel', 'In Game') },
    { view: 'pvp', icon: '🔥', title: 'PvP & Abyss', group: t('Im Spiel', 'In Game') },
    { view: 'timers', icon: '⏱', title: t('Event- & Boss-Timer', 'Event & Boss Timers'), group: t('Im Spiel', 'In Game') },
    { view: 'checklists', icon: '☑', title: t('Checklisten', 'Checklists'), group: t('Im Spiel', 'In Game') },
    { view: 'armory', icon: '🛡', title: 'Armory', group: t('Charakter', 'Character') },
    { view: 'prebuilder', icon: '✦', title: 'Soul Binding & Pre-Builder', group: t('Charakter', 'Character') },
    { view: 'servers', icon: '🌐', title: t('Server & Live-Ping', 'Servers & Live Ping'), group: t('Welt & System', 'World & System') },
    { view: 'settings', icon: '⚙', title: t('Einstellungen', 'Settings'), group: t('Welt & System', 'World & System') },
    { view: 'changelog', icon: '📋', title: t('Changelog & Patch Notes', 'Changelog & Patch Notes'), group: t('Welt & System', 'World & System') }
  ].filter(item => !q || item.title.toLowerCase().includes(q) || item.group.toLowerCase().includes(q));

  const charMatches = [...(state.roster || []), ...(state.pinned || [])]
    .filter((c, i, arr) => c?.name && arr.findIndex(x => x.name?.toLowerCase() === c.name?.toLowerCase()) === i)
    .filter(c => !q || c.name.toLowerCase().includes(q) || (c.className || '').toLowerCase().includes(q))
    .slice(0, 5);

  const serverMatches = (state.servers || [])
    .filter(s => q && (s.name || '').toLowerCase().includes(q))
    .slice(0, 4);

  cmdkRoot.innerHTML = `
    <div class="cmdk-backdrop" data-cmdk-close>
      <div class="cmdk-modal" role="dialog" aria-modal="true">
        <div class="cmdk-input-row">
          <span>🔍</span>
          <input class="cmdk-input" data-cmdk-input value="${escapeHtml(cmdkQuery)}"
            placeholder="${t('Ansicht, Charakter oder Server suchen…', 'Jump to view, character, or server…')}" />
          <kbd class="kbd-chip">ESC</kbd>
        </div>
        <div class="cmdk-results">
          ${q ? `
            <div class="cmdk-group-title">${t('Direktsuche', 'Quick Actions')}</div>
            <button type="button" class="cmdk-item" data-cmdk-armory-search="${escapeHtml(cmdkQuery.trim())}">
              <span>🛡</span>
              <span>${t(`In Armory nach Spieler suchen: "${cmdkQuery.trim()}"`, `Search Armory for player: "${cmdkQuery.trim()}"`)}</span>
              <span class="muted" style="margin-left:auto;font-size:0.72rem;">Armory →</span>
            </button>
          ` : ''}

          ${charMatches.length > 0 ? `
            <div class="cmdk-group-title">${t('Charaktere', 'Characters')}</div>
            ${charMatches.map(c => {
              const clsName = resolveAuthoritativeClassName(c, state.myCharacter);
              return `
              <button type="button" class="cmdk-item" data-cmdk-char="${escapeHtml(c.id || c.name)}" data-cmdk-server="${escapeHtml(c.serverId || '')}" data-cmdk-region="${escapeHtml(c.region || 'eu')}">
                ${renderClassIcon(clsName, 18)}
                <strong>${escapeHtml(c.name)}</strong>
                <span class="muted">${escapeHtml([clsName, c.serverName || c.server].filter(Boolean).join(' · '))}</span>
                <span class="mono muted" style="margin-left:auto;font-size:0.74rem;">${c.combatPower ? formatNumber(c.combatPower) : ''}</span>
              </button>
            `;
            }).join('')}
          ` : ''}

          ${serverMatches.length > 0 ? `
            <div class="cmdk-group-title">${t('Server', 'Servers')}</div>
            ${serverMatches.map(s => `
              <button type="button" class="cmdk-item" data-cmdk-nav="servers">
                <span>🌐</span>
                <strong>${escapeHtml(s.name)}</strong>
                <span class="muted">${escapeHtml(s.faction || '')} · ${escapeHtml(s.status || 'Online')}</span>
                <span class="mono" style="margin-left:auto;font-size:0.74rem;">${s.pingMs ? `${s.pingMs} ms` : ''}</span>
              </button>
            `).join('')}
          ` : ''}

          <div class="cmdk-group-title">${t('Navigation', 'Navigation')}</div>
          ${navEntries.map(n => `
            <button type="button" class="cmdk-item" data-cmdk-nav="${n.view}">
              <span>${n.icon}</span>
              <span>${escapeHtml(n.title)}</span>
              <span class="muted" style="margin-left:auto;font-size:0.72rem;">${escapeHtml(n.group)}</span>
            </button>
          `).join('')}
        </div>
      </div>
    </div>
  `;

  cmdkRoot.querySelector('[data-cmdk-close]')?.addEventListener('click', (e) => {
    if (e.target === e.currentTarget) closeCmdk();
  });

  const inp = cmdkRoot.querySelector('[data-cmdk-input]');
  inp?.addEventListener('input', (e) => {
    cmdkQuery = e.target.value || '';
    const pos = e.target.selectionStart;
    renderCmdk();
    const nextInp = cmdkRoot.querySelector('[data-cmdk-input]');
    if (nextInp) {
      nextInp.focus();
      try { nextInp.setSelectionRange(pos, pos); } catch {}
    }
  });

  cmdkRoot.querySelectorAll('[data-cmdk-nav]').forEach(btn => {
    btn.addEventListener('click', () => {
      const target = btn.dataset.cmdkNav;
      closeCmdk();
      navigate(target);
    });
  });

  cmdkRoot.querySelectorAll('[data-cmdk-char]').forEach(btn => {
    btn.addEventListener('click', () => {
      const id = btn.dataset.cmdkChar;
      const serverId = btn.dataset.cmdkServer;
      const region = btn.dataset.cmdkRegion;
      closeCmdk();
      navigate('armory', { characterId: id, serverId, region });
    });
  });

  cmdkRoot.querySelector('[data-cmdk-armory-search]')?.addEventListener('click', (e) => {
    const qVal = e.currentTarget.dataset.cmdkArmorySearch;
    state.armoryQuickSearch = qVal;
    closeCmdk();
    navigate('armory');
  });
}

const ctx = {
  api,
  state,
  t,
  notify,
  classColor,
  getClassIconUrl,
  getClassLabel,
  renderClassIcon,
  rarityInfo,
  soulBindingTierInfo,
  renderSignalBars,
  speakAlert,
  speakVoiceAlert,
  stopVoiceQueue,
  getVoiceQueueStatus,
  switchLanguage,
  refreshLivePing,
  refreshMyCharacter,
  refreshShopTracker,
  formatNumber,
  formatDuration,
  saveSettings,
  refreshAll,
  navigate,
  goBack,
  goForward,
  pushNavHistory,
  openCharacterInArmory,
  applyStaticI18n,
  computeNextOccurrence,
  playAlertChime,
  syncChrome: syncShellChrome,
  setLoading: setGlobalLoading,
  prewarmActiveArmoryCharacter,
  startGuidedTour,
  startSetupWizard: openInitialSetupWizard,
  openPatcherModal,
  openChangelogModal: () => openChangelogModal(ctx),
  dismissChangelogBanner
};

function renderActiveView() {
  if (!viewRoot) return;
  applyStaticI18n();
  try {
    switch (state.activeView) {
      case 'dashboard':
        renderDashboard(viewRoot, ctx);
        break;
      case 'armory':
        renderArmory(viewRoot, ctx);
        break;
      case 'servers':
        renderServers(viewRoot, ctx);
        break;
      case 'dps':
        renderDps(viewRoot, ctx);
        break;
      case 'prebuilder':
        renderPreBuilder(viewRoot, ctx);
        break;
      case 'pvp':
        renderPvp(viewRoot, ctx);
        break;
      case 'timers':
        renderTimers(viewRoot, ctx);
        break;
      case 'checklists':
        renderChecklists(viewRoot, ctx);
        break;
      case 'overlayEditor':
        renderOverlayEditor(viewRoot, ctx);
        break;
      case 'database':
        renderDatabase(viewRoot, ctx);
        break;
      case 'rankings':
        renderRankings(viewRoot, ctx);
        break;
      case 'shopRotation':
        renderShopRotation(viewRoot, ctx);
        break;
      case 'settings':
        renderSettings(viewRoot, ctx);
        break;
      case 'changelog':
        renderChangelog(viewRoot, ctx);
        break;
      default:
        renderDashboard(viewRoot, ctx);
    }
  } catch (err) {
    console.error('View render error:', err);
    viewRoot.innerHTML = `
      <div class="card">
        <h3 style="color:var(--danger); margin-bottom:0.5rem;">${t('Ansicht konnte nicht geladen werden', 'Failed to render view')}</h3>
        <pre class="mono" style="font-size:0.78rem; color:var(--text-secondary); white-space:pre-wrap;">${escapeHtml(err?.stack || err?.message || String(err))}</pre>
      </div>
    `;
  }
}

function updateClocksAndAlerts() {
  const now = new Date();
  const pad = (v) => String(v).padStart(2, '0');

  const utcEl = document.getElementById('clock-utc');
  if (utcEl) {
    utcEl.textContent = `${pad(now.getUTCHours())}:${pad(now.getUTCMinutes())}`;
  }

  const locEl = document.getElementById('clock-local');
  if (locEl) {
    locEl.textContent = `${pad(now.getHours())}:${pad(now.getMinutes())}`;
  }

  // Live timer ticks in current view
  if (state.activeView === 'timers' && typeof tickTimers === 'function') {
    try { tickTimers(viewRoot, ctx); } catch {}
  } else if (state.activeView === 'dashboard' && typeof tickDashboardTimers === 'function') {
    try { tickDashboardTimers(viewRoot, ctx); } catch {}
  } else if (state.activeView === 'checklists' && typeof tickChecklistTimers === 'function') {
    try { tickChecklistTimers(viewRoot, ctx); } catch {}
  }

  // Sound & Natural Neural Voice Alerts for upcoming and starting timers (strictly queued FIFO)
  // Skip when activeView === 'timers' because tickTimers already evaluates alerts with per-event prefs.
  const soundOn = Boolean(state.settings?.soundAlertsEnabled);
  const voiceOn = Boolean(state.settings?.voiceAlertsEnabled);
  if (state.activeView !== 'timers' && (soundOn || voiceOn) && Array.isArray(state.timers) && state.timers.length > 0) {
    const globalLeadMin = Math.max(1, Number(state.settings.alertLeadMinutes) || 5);
    const lang = state.settings?.language === 'en' ? 'en' : 'de';
    let eventPrefs = {};
    try {
      const rawPrefs = localStorage.getItem('aetherlog_event_prefs_v1');
      if (rawPrefs) eventPrefs = JSON.parse(rawPrefs) || {};
    } catch {}

    if (state.firedAlerts.size > 400) {
      state.firedAlerts.clear();
    }

    for (const timer of state.timers) {
      if (!timer || !timer.alertEnabled) continue;
      const catLow = String(timer.category || '').toLowerCase();
      const isBoss = catLow === 'fieldboss' || catLow === 'field boss' || catLow === 'worldboss' || catLow === 'world boss' || catLow === 'boss';
      // Boss alerts require explicit tracking (alertEnabled AND favorite) so "No alert" bosses never fire!
      if (isBoss && !timer.favorite) continue;

      const pref = (!isBoss && eventPrefs[timer.id]) ? eventPrefs[timer.id] : null;
      if (pref && pref.sound === 'off') continue;
      const leadMin = Math.max(1, Number(pref?.leadMinutes || globalLeadMin) || globalLeadMin);
      const leadSec = leadMin * 60;
      const allowAtStart = isBoss ? true : (pref?.atStart !== false);

      const occ = computeNextOccurrence(timer, now);
      const triggerMinuteBucket = Math.floor(occ.nextAt.getTime() / 60_000);

      // Upcoming lead warning
      if (!occ.isActive && occ.secondsRemaining <= leadSec && occ.secondsRemaining > Math.max(0, leadSec - 3)) {
        const key = `${timer.id}:lead:${triggerMinuteBucket}`;
        if (!state.firedAlerts.has(key)) {
          state.firedAlerts.add(key);
          if (soundOn) playAlertChime();
          if (voiceOn && (!pref || pref.sound === 'voice' || !pref.sound)) {
            const spoken = lang === 'en'
              ? `${timer.name} starts in ${leadMin} minutes.`
              : `Achtung, ${timer.name} startet in ${leadMin} Minuten.`;
            speakAlert(spoken, { lang });
          }
          notify(
            t(
              `⏰ ${timer.name} startet in ${leadMin} Min. (${timer.zone || timer.category})`,
              `⏰ ${timer.name} starts in ${leadMin} min (${timer.zone || timer.category})`
            ),
            'warn',
            6000
          );
        }
      }

      // Active right now notification (within first 3 seconds of start)
      if (occ.isActive && allowAtStart) {
        const elapsedSec = (now.getTime() - occ.nextAt.getTime()) / 1000;
        if (elapsedSec >= 0 && elapsedSec <= 3) {
          const startKey = `${timer.id}:start:${triggerMinuteBucket}`;
          if (!state.firedAlerts.has(startKey)) {
            state.firedAlerts.add(startKey);
            if (soundOn) playAlertChime();
            if (voiceOn && (!pref || pref.sound === 'voice' || !pref.sound)) {
              const spoken = lang === 'en'
                ? `${timer.name} is now active.`
                : `${timer.name} ist jetzt aktiv.`;
              speakAlert(spoken, { lang });
            }
            notify(
              t(`🔔 ${timer.name} ist jetzt aktiv!`, `🔔 ${timer.name} is now active!`),
              'success',
              5500
            );
          }
        }
      }
    }
  }
}

async function handleToggleOverlayLock() {
  try {
    const res = await api.toggleOverlayLock();
    const locked = Boolean(res?.clickThrough);
    if (state.settings?.overlay) {
      state.settings.overlay.clickThrough = locked;
    }
    notifyDesktopHost('overlay:set-lock', { clickThrough: locked });
    syncShellChrome();
    if (state.activeView === 'settings' || state.activeView === 'overlayEditor') renderActiveView();
    notify(
      locked
        ? t('🔒 Overlay gesperrt (Click-Through aktiv).', '🔒 Overlay locked (Click-Through active).')
        : t('🔓 Overlay entsperrt — frei verschiebbar.', '🔓 Overlay unlocked — drag freely.'),
      locked ? 'warn' : 'success',
      3600
    );
  } catch (err) {
    notify(err.message, 'error');
  }
}

function bindShellEvents() {
  // Sidebar navigation
  document.querySelectorAll('#sidebar-nav .nav-item').forEach((btn) => {
    btn.addEventListener('click', () => {
      navigate(btn.dataset.view);
    });
  });

  // Sidebar collapse
  const collapseBtn = document.getElementById('btn-collapse-sidebar');
  if (collapseBtn) {
    collapseBtn.addEventListener('click', () => {
      state.sidebarCollapsed = !state.sidebarCollapsed;
      appShell?.classList.toggle('sidebar-collapsed', state.sidebarCollapsed);
      collapseBtn.textContent = state.sidebarCollapsed ? '▶' : '◀';
      if (charPopoverOpen) {
        setTimeout(positionSidebarCharPopover, 210);
      }
    });
  }

  // Topbar Back / Forward Navigation History Buttons + Mouse Back/Forward + Custom Nav Push
  document.getElementById('btn-nav-back')?.addEventListener('click', () => goBack());
  document.getElementById('btn-nav-forward')?.addEventListener('click', () => goForward());
  window.addEventListener('aetherlog:nav-push', (ev) => {
    const detail = ev?.detail;
    if (!detail) return;
    if (typeof detail === 'string') {
      pushNavHistory({ view: detail, navKey: detail, subTarget: null });
    } else if (typeof detail === 'object') {
      pushNavHistory({
        view: detail.view || state.activeView,
        navKey: detail.navKey || detail.view || state.activeNavKey,
        subTarget: detail.subTarget !== undefined ? detail.subTarget : detail
      });
    }
  });
  window.addEventListener('mouseup', (e) => {
    if (e.button === 3) {
      e.preventDefault();
      goBack();
    } else if (e.button === 4) {
      e.preventDefault();
      goForward();
    }
  });

  // Topbar Collapsible Quick Actions Popover
  const qaWrap = document.getElementById('topbar-qa-wrap');
  const qaBtn = document.getElementById('btn-topbar-quick-actions');
  qaBtn?.addEventListener('click', (e) => {
    e.stopPropagation();
    toggleQuickActionsPopover();
  });
  document.addEventListener('click', (e) => {
    if (!quickActionsOpen) return;
    if (qaWrap?.contains(e.target)) return;
    closeQuickActionsPopover();
  });

  // Global Search + Customizable App Keybinds Dispatcher & Escape handlers
  document.getElementById('btn-global-search')?.addEventListener('click', openCmdk);
  document.addEventListener('keydown', (e) => {
    // Never intercept keystrokes while the user is actively recording a keybind in Settings
    if (
      document.querySelector('.keybind-recorder-btn.is-recording') ||
      e.target?.closest?.('.is-recording, [data-keybind-recording="true"]')
    ) {
      return;
    }

    if (e.key === 'Escape') {
      if (setupWizardOpen) closeInitialSetupWizard();
      else if (patcherOpen) closePatcherModal();
      else if (cmdkOpen) closeCmdk();
      else if (quickActionsOpen) closeQuickActionsPopover();
      else if (charPopoverOpen) closeMeDropdown();
      return;
    }

    const activeEl = document.activeElement;
    const isEditable = Boolean(
      activeEl &&
      (activeEl.tagName === 'INPUT' ||
        activeEl.tagName === 'TEXTAREA' ||
        activeEl.tagName === 'SELECT' ||
        activeEl.isContentEditable)
    );

    const searchCombo = state.settings?.quickSearchHotkey || 'Ctrl+K';
    const navBackCombo = state.settings?.navBackHotkey || 'Alt+Left';
    const combatResetCombo = state.settings?.combatResetHotkey || 'Ctrl+Shift+R';

    if (matchesKeybind(e, searchCombo)) {
      const hasMod = Boolean(e.ctrlKey || e.metaKey || e.altKey);
      if (!isEditable || hasMod) {
        e.preventDefault();
        if (cmdkOpen) closeCmdk();
        else openCmdk();
      }
      return;
    }

    if (matchesKeybind(e, navBackCombo)) {
      const hasMod = Boolean(e.ctrlKey || e.metaKey || e.altKey);
      if (!isEditable || hasMod) {
        e.preventDefault();
        goBack();
      }
      return;
    }

    if (matchesKeybind(e, 'Alt+Right')) {
      e.preventDefault();
      goForward();
      return;
    }

    if (matchesKeybind(e, combatResetCombo)) {
      const hasMod = Boolean(e.ctrlKey || e.metaKey || e.altKey);
      if (!isEditable || hasMod) {
        e.preventDefault();
        api.resetCombat()
          .then(() => notify(t('⚔ Kampf-Meter zurückgesetzt', '⚔ Combat meter reset'), 'info', 2200))
          .catch((err) => notify(err?.message || String(err), 'error'));
      }
    }
  });

  // Language quick switch -> full language reload
  document.querySelectorAll('.lang-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      const lang = btn.dataset.lang;
      if (!lang || (getActiveLanguage() === lang && state.settings.language === lang)) return;
      switchLanguage(lang);
    });
  });

  // Global Refresh Button
  document.getElementById('btn-global-refresh')?.addEventListener('click', () => {
    refreshMyCharacter();
  });

  // Topbar Live Ping Pill -> navigate to Servers
  document.getElementById('topbar-ping-pill')?.addEventListener('click', () => {
    navigate('servers');
  });

  // Topbar Dedicated Patcher / Updater Modal Trigger & Clickable v7.20 Changelog Badge
  document.getElementById('topbar-updater-badge')?.addEventListener('click', (e) => {
    if (!state.updateStatus?.updateAvailable) {
      e.stopPropagation();
      openChangelogModal(ctx);
    }
  });
  document.getElementById('topbar-updater-badge')?.addEventListener('keydown', (e) => {
    if ((e.key === 'Enter' || e.key === ' ') && !state.updateStatus?.updateAvailable) {
      e.preventDefault();
      e.stopPropagation();
      openChangelogModal(ctx);
    }
  });
  document.getElementById('sidebar-version-sub')?.addEventListener('click', () => {
    navigate('changelog');
  });
  document.getElementById('btn-topbar-updater')?.addEventListener('click', () => {
    openPatcherModal();
  });

  // Topbar Overlay Quick-Unlock Button
  document.getElementById('btn-topbar-overlay-lock')?.addEventListener('click', handleToggleOverlayLock);

  // Sidebar Large Character Portrait Card -> Switcher Popover
  const charWrap = document.getElementById('sidebar-char-wrap');
  const charCard = document.getElementById('sidebar-char-card');
  const charPop = document.getElementById('sidebar-char-popover');
  charCard?.addEventListener('click', (e) => {
    e.stopPropagation();
    charPopoverOpen = !charPopoverOpen;
    if (!charPopoverOpen) charPopoverManualBindOpen = false;
    charWrap?.classList.toggle('open', charPopoverOpen);
    charCard.setAttribute('aria-expanded', charPopoverOpen ? 'true' : 'false');
    if (charPop) {
      charPop.classList.toggle('open', charPopoverOpen);
      charPop.setAttribute('aria-hidden', charPopoverOpen ? 'false' : 'true');
    }
    if (charPopoverOpen) {
      renderMeSwitcherDropdown();
      positionSidebarCharPopover();
    }
  });

  document.addEventListener('click', (e) => {
    if (!charPopoverOpen) return;
    if (charWrap?.contains(e.target) || charPop?.contains(e.target)) return;
    closeMeDropdown();
  });

  window.addEventListener('resize', () => {
    if (charPopoverOpen) positionSidebarCharPopover();
  });

  // Quick Action: Toggle In-Game HUD Overlay Edit Mode (Alt+E) — NO extra popup window
  document.getElementById('btn-quick-overlay-edit')?.addEventListener('click', async () => {
    try {
      const res = await api.sendOverlayCommand('toggle-edit');
      notifyDesktopHost('overlay:command', { command: 'toggle-edit' });
      notify(
        res?.message || t('🪟 In-Game Overlay Bearbeitungsmodus (Alt+E) umgeschaltet.', '🪟 Toggled In-Game Overlay Edit Mode (Alt+E).'),
        'success',
        3200
      );
    } catch (err) {
      notify(
        t(`Overlay-Edit konnte nicht umgeschaltet werden: ${err.message}`, `Failed to toggle overlay edit mode: ${err.message}`),
        'warn',
        4200
      );
    }
  });

  // Quick Action: Toggle In-Game HUD Overlay Visibility (Ctrl+Shift+O) — NO extra popup window
  document.getElementById('btn-quick-overlay-toggle')?.addEventListener('click', async () => {
    try {
      let res;
      try {
        res = await api.sendOverlayCommand('toggle-visibility');
      } catch {
        res = await api.toggleOverlayVisibility();
      }
      notifyDesktopHost('overlay:toggle-visibility');
      notify(
        res?.message || t('👁 In-Game Overlay Sichtbarkeit umgeschaltet (Strg+Shift+O).', '👁 Toggled In-Game Overlay visibility (Ctrl+Shift+O).'),
        'info',
        3000
      );
    } catch (err) {
      notify(err.message, 'error');
    }
  });

  // Quick Action: Toggle Overlay Click-Through Lock
  document.getElementById('btn-quick-overlay-lock')?.addEventListener('click', handleToggleOverlayLock);

  // Quick Action: Reset Overlay Position & Unlock
  document.getElementById('btn-quick-overlay-reset')?.addEventListener('click', async () => {
    try {
      const res = await api.resetOverlayPosition();
      if (state.settings?.overlay) {
        state.settings.overlay.posX = res?.posX ?? 40;
        state.settings.overlay.posY = res?.posY ?? 120;
        state.settings.overlay.clickThrough = false;
      }
      notifyDesktopHost('overlay:reset-position');
      syncShellChrome();
      if (state.activeView === 'settings' || state.activeView === 'overlayEditor') renderActiveView();
      notify(
        t('⌖ Overlay entsperrt & Position zurückgesetzt.', '⌖ Overlay unlocked & position reset.'),
        'success'
      );
    } catch (err) {
      notify(err.message, 'error');
    }
  });

  // Quick Action: Start/Stop Combat Simulator
  document.getElementById('btn-quick-sim')?.addEventListener('click', async () => {
    const running = state.combat?.mode === 'simulator' && state.combat?.active;
    try {
      if (running) {
        await api.stopSim();
        notify(t('Combat-Simulator gestoppt', 'Combat Simulator stopped'), 'info');
      } else {
        await api.startSim();
        notify(t('Combat-Simulator gestartet', 'Combat Simulator started'), 'success');
      }
    } catch (err) {
      notify(err.message, 'error');
    }
  });

  // Quick Action: Timer Voice Volume Slider & Mute Toggle (2-way synced with Timers, Settings & SSE)
  const quickVolSlider = document.getElementById('quick-voice-volume');
  const quickVolMuteBtn = document.getElementById('btn-quick-voice-mute');

  const persistQuickVoiceVolume = async (pct) => {
    const clampedPct = Math.max(0, Math.min(100, Math.round(Number(pct) || 0)));
    const next = structuredClone(state.settings);
    next.voiceVolume = clampedPct / 100;
    setLiveVoiceVolume(next.voiceVolume);
    await saveSettings(next, { silent: true, rerender: false });
  };

  if (quickVolSlider) {
    quickVolSlider.addEventListener('input', () => {
      isDraggingQuickVol = true;
      const pct = Math.max(0, Math.min(100, Math.round(Number(quickVolSlider.value) || 0)));
      if (pct > 0) lastNonZeroQuickVolPct = pct;
      setLiveVoiceVolume(pct / 100);
      syncAllVoiceVolumeUis();
      if (quickVolSaveTimer) clearTimeout(quickVolSaveTimer);
      quickVolSaveTimer = setTimeout(() => {
        quickVolSaveTimer = null;
        persistQuickVoiceVolume(pct);
      }, 220);
    });

    quickVolSlider.addEventListener('pointerup', () => {
      isDraggingQuickVol = false;
    });
    quickVolSlider.addEventListener('blur', () => {
      isDraggingQuickVol = false;
    });

    quickVolSlider.addEventListener('change', async () => {
      isDraggingQuickVol = false;
      if (quickVolSaveTimer) {
        clearTimeout(quickVolSaveTimer);
        quickVolSaveTimer = null;
      }
      const pct = Math.max(0, Math.min(100, Math.round(Number(quickVolSlider.value) || 0)));
      if (pct > 0) lastNonZeroQuickVolPct = pct;
      await persistQuickVoiceVolume(pct);
      syncAllVoiceVolumeUis();
    });
  }

  if (quickVolMuteBtn) {
    quickVolMuteBtn.addEventListener('click', async () => {
      if (quickVolSaveTimer) {
        clearTimeout(quickVolSaveTimer);
        quickVolSaveTimer = null;
      }
      const curPct = Math.max(0, Math.min(100, Math.round(getEffectiveVoiceVolume(state.settings?.voiceVolume) * 100)));
      let targetPct;
      if (curPct > 0) {
        lastNonZeroQuickVolPct = curPct;
        targetPct = 0;
      } else {
        targetPct = lastNonZeroQuickVolPct > 0 ? lastNonZeroQuickVolPct : 85;
      }
      setLiveVoiceVolume(targetPct / 100);
      syncAllVoiceVolumeUis();
      await persistQuickVoiceVolume(targetPct);
    });
  }

  // Listen to live volume updates triggered from Timers or Settings sliders
  window.addEventListener('aetherlog:voice-volume', () => {
    syncQuickVoiceVolumeChrome();
  });

  // Listen to global API loading activity for sleek top progress bar + spinning refresh feedback
  window.addEventListener('aetherlog:loading', (ev) => {
    apiLoadingCount = Math.max(0, Number(ev?.detail?.count) || 0);
    syncGlobalLoadingChrome();
  });
}

let updateBannerDismissedTag = '';

function formatBytesHuman(bytes) {
  const n = Number(bytes) || 0;
  if (n <= 0) return '';
  if (n >= 1024 * 1024) return `${(n / (1024 * 1024)).toFixed(1)} MB`;
  if (n >= 1024) return `${Math.round(n / 1024)} KB`;
  return `${n} B`;
}

function formatReleaseNotesHtml(markdown) {
  const raw = String(markdown || '').trim();
  if (!raw) {
    return `<p class="muted" style="font-size:0.8rem;margin:0;">${t(
      'Keine Release-Notes geladen. Klicke auf „Nach Updates suchen“, um das aktuelle GitHub-Release inkl. Changelog abzurufen.',
      'No release notes loaded yet. Click "Check for Updates" to fetch the latest GitHub release and changelog.'
    )}</p>`;
  }

  const inlineFormat = (line) => escapeHtml(line.replace(/\\`/g, '`'))
    .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
    .replace(/(^|[^*])\*([^*]+)\*(?!\*)/g, '$1<em>$2</em>')
    .replace(/`([^`]+)`/g, '<code class="mono patcher-inline-code">$1</code>');

  const lines = raw.split(/\r?\n/);
  let html = '';
  let inList = false;

  const closeList = () => {
    if (inList) {
      html += '</ul>';
      inList = false;
    }
  };

  for (const origLine of lines) {
    const line = origLine.trim();
    if (!line) {
      closeList();
      continue;
    }
    if (line.startsWith('### ')) {
      closeList();
      html += `<h4 class="patcher-notes-h3">${inlineFormat(line.slice(4))}</h4>`;
    } else if (line.startsWith('## ')) {
      closeList();
      html += `<h3 class="patcher-notes-h2">${inlineFormat(line.slice(3))}</h3>`;
    } else if (line.startsWith('# ')) {
      closeList();
      html += `<h3 class="patcher-notes-h2">${inlineFormat(line.slice(2))}</h3>`;
    } else if (/^[-*•]\s+/.test(line)) {
      if (!inList) {
        html += '<ul class="patcher-notes-list">';
        inList = true;
      }
      html += `<li>${inlineFormat(line.replace(/^[-*•]\s+/, ''))}</li>`;
    } else {
      closeList();
      html += `<p class="patcher-notes-p">${inlineFormat(line)}</p>`;
    }
  }
  closeList();
  return html;
}

function syncUpdaterButtonChrome() {
  const btn = document.getElementById('btn-topbar-updater');
  const iconEl = document.getElementById('topbar-updater-icon');
  const labelEl = document.getElementById('topbar-updater-label');
  const badgeEl = document.getElementById('topbar-updater-badge');
  if (!btn || !iconEl || !labelEl || !badgeEl) return;

  const u = state.updateStatus;
  const curVer = u?.currentVersion || state.health?.version || '7.20.0';
  const shortVer = curVer.split('.').slice(0, 2).join('.');
  const hasUpdate = Boolean(u?.updateAvailable);
  const st = u?.state || 'idle';
  const pct = Math.max(0, Math.min(100, Number(u?.downloadProgress) || 0));

  btn.classList.toggle('has-update', hasUpdate);
  btn.classList.toggle('is-busy', st === 'downloading' || st === 'installing' || st === 'checking');

  if (hasUpdate) {
    const tag = u.releaseTag || (u.latestVersion ? `v${u.latestVersion}` : 'Update');
    iconEl.textContent = st === 'ready' ? '✨' : '⬆';
    if (st === 'downloading') {
      labelEl.textContent = t('Lädt still', 'Downloading');
      badgeEl.textContent = `${pct}%`;
    } else if (st === 'installing') {
      labelEl.textContent = t('Patcht…', 'Patching…');
      badgeEl.textContent = tag;
    } else if (st === 'ready') {
      labelEl.textContent = t('Update bereit', 'Update Ready');
      badgeEl.textContent = tag;
    } else {
      labelEl.textContent = 'Update';
      badgeEl.textContent = tag;
    }
    btn.title = st === 'ready'
      ? t(
        `Update ${tag} im Hintergrund geladen & verifiziert — im Client ansehen oder jetzt installieren (kein Fokus-Wechsel im Spiel)`,
        `Update ${tag} downloaded & verified silently in the background — view in client or install now (never steals game focus)`
      )
      : t(
        `Neues Update ${tag} verfügbar — Klicken für Patcher & Release Notes`,
        `New update ${tag} available — click for Patcher & Release Notes`
      );
  } else {
    iconEl.textContent = st === 'up-to-date' ? '✓' : '⬇';
    labelEl.textContent = t('Patcher', 'Patcher');
    badgeEl.textContent = `v${shortVer}`;
    badgeEl.title = t(
      `Patch-Changelog v${curVer} öffnen`,
      `Open Patch Changelog v${curVer}`
    );
    btn.title = t(
      `AetherLog v${curVer} · In-Client Patcher & GitHub Updates öffnen`,
      `AetherLog v${curVer} · Open In-Client Patcher & GitHub Updates`
    );
  }
}

function closePatcherModal() {
  patcherOpen = false;
  const root = document.getElementById('patcher-root');
  if (root) {
    root.innerHTML = '';
    root.setAttribute('aria-hidden', 'true');
  }
}

function openPatcherModal() {
  patcherOpen = true;
  renderPatcherModal();
  // Silently refresh status from backend so release notes & state are fresh
  api.getUpdateStatus().then((upd) => {
    if (upd) {
      state.updateStatus = upd;
      syncUpdaterButtonChrome();
      renderUpdateBanner();
      if (patcherOpen) renderPatcherModal();
    }
  }).catch(() => {});
}

function renderPatcherModal() {
  const root = document.getElementById('patcher-root');
  if (!root || !patcherOpen) return;
  root.setAttribute('aria-hidden', 'false');

  const u = state.updateStatus || {};
  const curVer = u.currentVersion || state.health?.version || '7.20.0';
  const latestVer = u.latestVersion || curVer;
  const latestTag = u.releaseTag || `v${latestVer}`;
  const isAdminClient = Boolean(state.health?.isAdminClient);
  const editionLabel = isAdminClient ? 'Admin Client' : 'User Client';
  const isPortable = u.isPortableInstall === true || (u.isPortableInstall === undefined && u.isInstallerAsset === false && String(u.assetName || '').toLowerCase().endsWith('.zip'));
  const installModeLabel = isPortable ? t('Portable (ZIP)', 'Portable (ZIP)') : t('Installer (Setup)', 'Installer (Setup)');
  const st = patcherChecking ? 'checking' : (u.state || 'idle');
  const hasUpdate = Boolean(u.updateAvailable);
  const isDownloading = st === 'downloading';
  const isInstalling = st === 'installing';
  const isReady = st === 'ready';
  const isBusy = isDownloading || isInstalling || st === 'checking';
  const pct = isReady ? 100 : Math.max(0, Math.min(100, Number(u.downloadProgress) || 0));
  const errMsg = u.error || u.lastError || '';
  const sizeLabel = formatBytesHuman(u.assetSizeBytes);

  const publishedText = u.publishedAtUtc
    ? (() => { try { return new Date(u.publishedAtUtc).toLocaleDateString(); } catch { return ''; } })()
    : '';
  const lastCheckedText = u.lastCheckedUtc
    ? (() => { try { return new Date(u.lastCheckedUtc).toLocaleTimeString(); } catch { return ''; } })()
    : '';

  let statusHeadline = t('Bereit — klicke auf „Nach Updates suchen“.', 'Ready — click "Check for Updates".');
  let statusTone = 'neutral';
  if (st === 'checking') {
    statusHeadline = t('Prüfe GitHub Releases (polearmstrong/AetherLog)…', 'Checking GitHub Releases (polearmstrong/AetherLog)…');
    statusTone = 'info';
  } else if (isInstalling) {
    statusHeadline = t(`Installiere ${latestTag} — AetherLog startet gleich automatisch neu…`, `Installing ${latestTag} — AetherLog will restart automatically…`);
    statusTone = 'info';
  } else if (isDownloading) {
    statusHeadline = t(`Lade Patch ${latestTag} herunter (${pct}%)…`, `Downloading patch ${latestTag} (${pct}%)…`);
    statusTone = 'info';
  } else if (isReady) {
    statusHeadline = t(`Patch ${latestTag} heruntergeladen & bereit zur Installation!`, `Patch ${latestTag} downloaded & ready to install!`);
    statusTone = 'success';
  } else if (hasUpdate) {
    statusHeadline = t(`Neue Version ${latestTag} verfügbar! Dein lokaler data/-Ordner bleibt vollständig erhalten.`, `New version ${latestTag} available! Your local data/ folder is fully preserved.`);
    statusTone = 'success';
  } else if (st === 'up-to-date') {
    statusHeadline = t(`AetherLog v${curVer} ist auf dem neuesten Stand.`, `AetherLog v${curVer} is up to date.`);
    statusTone = 'success';
  } else if (st === 'error' || errMsg) {
    statusHeadline = t('Update-Prüfung / Patch fehlgeschlagen.', 'Update check / patch failed.');
    statusTone = 'error';
  }

  root.innerHTML = `
    <div class="patcher-backdrop" data-patcher-close>
      <div class="patcher-modal" role="dialog" aria-modal="true" aria-label="AetherLog Patcher">
        <div class="patcher-header">
          <div class="flex gap-sm" style="align-items:center;">
            <div class="brand-emblem" style="width:36px;height:36px;font-size:0.9rem;">⬇</div>
            <div>
              <h2 class="patcher-title">${t('AetherLog In-Client Patcher', 'AetherLog In-Client Patcher')}</h2>
              <div class="muted" style="font-size:0.75rem;">GitHub Releases · polearmstrong/AetherLog</div>
            </div>
          </div>
          <button type="button" class="btn btn-xs" id="btn-patcher-close" title="${t('Schließen', 'Close')}">✕</button>
        </div>

        <div class="patcher-kpi-grid">
          <div class="patcher-kpi">
            <span class="patcher-kpi-label">${t('Installiert', 'Installed')}</span>
            <strong class="patcher-kpi-val mono">v${escapeHtml(curVer)}</strong>
          </div>
          <div class="patcher-kpi">
            <span class="patcher-kpi-label">${t('Neuestes Release', 'Latest Release')}</span>
            <strong class="patcher-kpi-val mono ${hasUpdate ? 'is-update' : ''}">${escapeHtml(latestTag)}</strong>
            ${publishedText ? `<span class="patcher-kpi-sub">${escapeHtml(publishedText)}</span>` : ''}
          </div>
          <div class="patcher-kpi">
            <span class="patcher-kpi-label">${t('Edition', 'Edition')}</span>
            <strong class="patcher-kpi-val">
              <span class="badge ${isAdminClient ? 'badge-warn' : 'badge-accent'}" style="font-size:0.68rem;">${escapeHtml(editionLabel)}</span>
            </strong>
          </div>
          <div class="patcher-kpi">
            <span class="patcher-kpi-label">${t('Installationsmodus', 'Install Mode')}</span>
            <strong class="patcher-kpi-val" style="font-size:0.8rem;">${escapeHtml(installModeLabel)}</strong>
            ${sizeLabel ? `<span class="patcher-kpi-sub mono">${escapeHtml(sizeLabel)}</span>` : ''}
          </div>
        </div>

        <div class="patcher-status-box is-${statusTone}">
          <div class="patcher-status-row">
            <span class="patcher-status-text">${escapeHtml(statusHeadline)}</span>
            <div class="flex gap-sm" style="align-items:center; flex-shrink:0;">
              ${u.sha256Verified
                ? `<span class="patcher-sha-badge is-verified">🛡 SHA-256 Verified ✓</span>`
                : (hasUpdate || isDownloading ? `<span class="patcher-sha-badge">🛡 SHA-256</span>` : '')}
              ${(isDownloading || isReady || isInstalling) ? `<span class="mono" style="font-size:0.78rem;font-weight:700;color:#7dd3fc;">${pct}%</span>` : ''}
            </div>
          </div>
          ${(isDownloading || isReady || isInstalling) ? `
            <div class="patcher-progress-track">
              <div class="patcher-progress-fill ${isReady ? 'is-ready' : ''}" style="width:${pct}%;"></div>
            </div>
          ` : ''}
          ${errMsg ? `<div class="patcher-error-msg">⚠ ${escapeHtml(errMsg)}</div>` : ''}
        </div>

        <div class="patcher-notes-section">
          <div class="patcher-notes-head">
            <span>📋 ${t('Release Notes / Changelog', 'Release Notes / Changelog')}</span>
            ${u.assetName ? `<span class="mono muted" style="font-size:0.68rem;">${escapeHtml(u.assetName)}</span>` : ''}
          </div>
          <div class="patcher-notes-box">
            ${formatReleaseNotesHtml(u.releaseNotes)}
          </div>
        </div>

        <div class="patcher-footer">
          <div class="patcher-footer-meta">
            ${u.releaseUrl ? `<a class="btn btn-xs" href="${escapeHtml(u.releaseUrl)}" target="_blank" rel="noopener">↗ GitHub Release</a>` : ''}
            ${lastCheckedText ? `<span class="muted" style="font-size:0.72rem;">${t('Geprüft:', 'Checked:')} <span class="mono">${escapeHtml(lastCheckedText)}</span></span>` : ''}
          </div>
          <div class="patcher-footer-actions">
            <button type="button" class="btn btn-sm" id="btn-patcher-check" ${isBusy ? 'disabled' : ''}>
              🔄 ${st === 'checking' ? t('Prüft…', 'Checking…') : t('Nach Updates suchen', 'Check for Updates')}
            </button>
            <button type="button" class="btn btn-sm btn-primary" id="btn-patcher-install" ${(!hasUpdate || isBusy) ? 'disabled' : ''}>
              ⚡ ${isInstalling
                ? t('Installiert…', 'Installing…')
                : isDownloading
                  ? `${t('Lädt…', 'Downloading…')} ${pct}%`
                  : t('Jetzt patchen & neu starten', 'Patch & Restart Now')}
            </button>
          </div>
        </div>
      </div>
    </div>
  `;

  root.querySelector('[data-patcher-close]')?.addEventListener('click', (e) => {
    if (e.target === e.currentTarget && !isInstalling) closePatcherModal();
  });
  root.querySelector('#btn-patcher-close')?.addEventListener('click', () => {
    if (!isInstalling) closePatcherModal();
  });
  root.querySelector('#btn-patcher-check')?.addEventListener('click', async () => {
    patcherChecking = true;
    renderPatcherModal();
    try {
      const upd = await api.checkUpdate(false);
      if (upd) state.updateStatus = upd;
      syncUpdaterButtonChrome();
      renderUpdateBanner();
      if (upd?.updateAvailable) {
        notify(
          t(`⬆ Update ${upd.releaseTag || upd.latestVersion} gefunden!`, `⬆ Update ${upd.releaseTag || upd.latestVersion} found!`),
          'success',
          3500
        );
      } else {
        notify(t('✓ Du nutzt bereits die neueste Version.', '✓ You are already on the latest version.'), 'info', 2800);
      }
    } catch (err) {
      notify(err?.message || t('Update-Prüfung fehlgeschlagen', 'Update check failed'), 'error');
    } finally {
      patcherChecking = false;
      renderPatcherModal();
    }
  });
  root.querySelector('#btn-patcher-install')?.addEventListener('click', async () => {
    try {
      notify(
        t('⚡ Patch wird vorbereitet & installiert — bitte warten…', '⚡ Preparing & installing patch — please wait…'),
        'info',
        4000
      );
      const res = await api.installUpdate();
      if (res && typeof res === 'object' && res.state) {
        state.updateStatus = res;
      }
      syncUpdaterButtonChrome();
      renderUpdateBanner();
      renderPatcherModal();
    } catch (err) {
      notify(err?.message || String(err), 'error');
      renderPatcherModal();
    }
  });
}

function renderUpdateBanner() {
  const root = document.getElementById('update-banner-root');
  syncUpdaterButtonChrome();
  if (!root) return;
  const u = state.updateStatus;
  if (!u || !u.updateAvailable || (u.releaseTag && u.releaseTag === updateBannerDismissedTag && u.state !== 'downloading' && u.state !== 'installing')) {
    root.innerHTML = '';
    return;
  }

  const verLabel = escapeHtml(u.releaseTag || `v${u.latestVersion}`);
  const isDownloading = u.state === 'downloading';
  const isInstalling = u.state === 'installing';
  const isReady = u.state === 'ready';
  const isSilentPending = Boolean(u.silentInstallPending);
  const gameActiveDeferred = u.deferredReason === 'game-active';
  const pct = Math.max(0, Math.min(100, Number(u.downloadProgress) || 0));

  const titleText = isInstalling
    ? t(`AetherLog ${verLabel} wird still installiert…`, `Installing AetherLog ${verLabel} silently…`)
    : isDownloading
      ? t(`Update ${verLabel} wird still im Hintergrund geladen (${pct}%)`, `Downloading update ${verLabel} silently in the background (${pct}%)`)
      : isReady
        ? t(`Update ${verLabel} bereit${u.sha256Verified ? ' · SHA-256 ✓' : ''}`, `Update ${verLabel} ready${u.sha256Verified ? ' · SHA-256 ✓' : ''}`)
        : t(`Neues AetherLog Update ${verLabel} verfügbar`, `New AetherLog update ${verLabel} available`);

  const subText = isInstalling
    ? t('AetherLog startet gleich im Hintergrund neu — dein Spieltab bleibt unberührt.', 'AetherLog will restart quietly in the background — your game tab stays untouched.')
    : isDownloading
      ? t('Läuft unbemerkt im Hintergrund ohne Spielunterbrechung.', 'Runs quietly in the background without interrupting your game.')
      : isReady
        ? (gameActiveDeferred
          ? t('Im Hintergrund heruntergeladen. Aion 2 ist aktiv — wird automatisch still beim Beenden eingespielt (kein Tab-Wechsel), oder jetzt manuell starten.', 'Downloaded in the background. Aion 2 is active — will install quietly on exit (no focus steal), or click to apply now.')
          : (isSilentPending || u.autoInstallUpdates
            ? t('Im Hintergrund heruntergeladen & verifiziert — wird beim Beenden still installiert oder jetzt per Klick anwenden.', 'Downloaded & verified silently — installs automatically on exit, or click to apply now.')
            : t('Im Hintergrund heruntergeladen & verifiziert — jetzt installieren & neu starten.', 'Downloaded & verified silently — install & restart whenever ready.')))
        : t('Dein lokaler data/-Ordner bleibt vollständig erhalten. Kein Pop-up über dem Spiel.', 'Your local data/ folder is fully preserved. Never pops over your game.');

  root.innerHTML = `
    <div class="a2-update-strip ${isReady ? 'is-ready' : ''} ${isDownloading ? 'is-downloading' : ''}" role="status" aria-live="polite">
      <div class="a2-update-strip-left">
        <span class="a2-update-strip-icon" aria-hidden="true">${isReady ? '✨' : '⬆'}</span>
        <div class="a2-update-strip-copy">
          <div class="a2-update-strip-title-row">
            <span class="a2-update-strip-pill mono">${verLabel}</span>
            <strong class="a2-update-strip-title">${titleText}</strong>
            ${gameActiveDeferred ? `<span class="a2-update-strip-safe-badge">🛡 ${t('Spiel-Fokus geschützt', 'Game Focus Safe')}</span>` : ''}
          </div>
          <div class="a2-update-strip-sub">${subText}</div>
        </div>
        ${isDownloading ? `<div class="a2-update-strip-progress"><div class="a2-update-strip-progress-fill" style="width:${pct}%;"></div></div>` : ''}
      </div>
      <div class="a2-update-strip-actions">
        <button type="button" class="btn btn-xs" id="btn-banner-open-patcher">📋 ${t('Was ist neu?', 'What\'s New')}</button>
        <button type="button" class="btn btn-xs btn-primary" id="btn-banner-install-update" ${(isDownloading || isInstalling) ? 'disabled' : ''}>
          ${isInstalling ? t('Installiert…', 'Installing…') : isDownloading ? `${pct}%` : (isReady ? t('⚡ Jetzt aktualisieren', '⚡ Update Now') : t('⬇ Update laden', '⬇ Download & Update'))}
        </button>
        ${(!isDownloading && !isInstalling) ? `<button type="button" class="btn btn-xs" id="btn-banner-dismiss-update" title="${t('Leiste ausblenden (Topbar-Hinweis bleibt sichtbar)', 'Hide bar (topbar badge stays visible)')}">×</button>` : ''}
      </div>
    </div>
  `;

  root.querySelector('#btn-banner-open-patcher')?.addEventListener('click', () => {
    openPatcherModal();
  });
  root.querySelector('#btn-banner-install-update')?.addEventListener('click', async () => {
    try {
      await api.installUpdate();
    } catch (err) {
      notify(err?.message || String(err), 'error');
    }
  });
  root.querySelector('#btn-banner-dismiss-update')?.addEventListener('click', () => {
    updateBannerDismissedTag = u.releaseTag || `v${u.latestVersion}`;
    renderUpdateBanner();
  });
}

function getCurrentChangelogVersion() {
  return String(state.health?.version || APP_VERSION || CHANGELOG_VERSION || '7.20.0').trim();
}

function dismissChangelogBanner() {
  markChangelogSeen(getCurrentChangelogVersion());
}

function renderChangelogWhatsNewBanner() {
  const root = document.getElementById('changelog-banner-root');
  if (!root) return;
  const bannerVersion = getCurrentChangelogVersion();
  let seen = '';
  try {
    seen = String(window.localStorage?.getItem(SEEN_CHANGELOG_STORAGE_KEY) || '').trim();
  } catch {
    seen = bannerVersion;
  }
  if (seen === bannerVersion) {
    root.innerHTML = '';
    return;
  }

  root.innerHTML = `
    <div class="a2-changelog-banner" role="status">
      <div class="a2-changelog-banner-left">
        <span class="a2-changelog-banner-spark" aria-hidden="true">✨</span>
        <span class="a2-changelog-banner-text">
          ${t(
            `Neu in AetherLog v${bannerVersion} — Changelog ansehen`,
            `New in AetherLog v${bannerVersion} — View Changelog`
          )}
        </span>
      </div>
      <div class="a2-changelog-banner-actions">
        <button type="button" class="btn btn-xs btn-primary" id="btn-changelog-banner-open">
          📋 ${t('Changelog ansehen', 'View Changelog')}
        </button>
        <button type="button" class="btn btn-xs" id="btn-changelog-banner-dismiss" title="${t('Ausblenden', 'Dismiss')}">✕</button>
      </div>
    </div>
  `;

  root.querySelector('#btn-changelog-banner-open')?.addEventListener('click', () => {
    markChangelogSeen(bannerVersion);
    navigate('changelog');
  });
  root.querySelector('#btn-changelog-banner-dismiss')?.addEventListener('click', () => {
    markChangelogSeen(bannerVersion);
  });
}

// ==================== FIRST-RUN INTERACTIVE GUIDED TOUR ====================

let tourActive = false;
let tourStepIndex = -1; // -1 = welcome ask modal, 0..N-1 = guided steps

function getTourSteps() {
  return [
    {
      view: 'dashboard',
      navKey: 'dashboard',
      icon: '❖',
      titleDe: '1. Home & Shop-/Odyle-Übersicht',
      titleEn: '1. Home & Shop / Odyle Overview',
      bodyDe: 'Dein zentrales Cockpit: Hier siehst du auf einen Blick Odyle-Energie, wöchentliche Shop-Limits, Live-DPS, nächste Boss-Timer und deine Checklisten.',
      bodyEn: 'Your central cockpit: track Odyle Energy, weekly shop limits, live DPS, upcoming boss timers, and checklists at a glance.'
    },
    {
      view: 'overlayEditor',
      navKey: 'overlayEditor',
      icon: '🪟',
      titleDe: '2. In-Game HUD Overlay (Alt+E)',
      titleEn: '2. In-Game HUD Overlay (Alt+E)',
      bodyDe: 'Drücke im Spiel Alt+E für den Overlay-Edit-Modus (oder Strg+Shift+O zum Ein-/Ausblenden). Beim Klick zurück ins Spiel sperrt sich das Overlay automatisch, sodass deine Skill-Tasten (1, 2, 3…) immer funktionieren.',
      bodyEn: 'Press Alt+E in-game to open Overlay Edit Mode (or Ctrl+Shift+O to toggle visibility). Clicking back into Aion 2 auto-locks the HUD so your skill keys (1, 2, 3…) always work.'
    },
    {
      view: 'dps',
      navKey: 'dps',
      icon: '⚔',
      titleDe: '3. Live DPS, Crit, Back% & Double%',
      titleEn: '3. Live DPS, Crit, Back% & Double%',
      bodyDe: 'Passives Npcap-Tracking erkennt AION2.exe automatisch und misst DPS, HPS, Base vs. Multi-Hit, Crit%, Back Attack%, Double Hit% und offizielle Skill-Icons inkl. Kampf-Historie.',
      bodyEn: 'Passive Npcap capture auto-detects AION2.exe and tracks DPS, HPS, Base vs. Multi-Hit, Crit%, Back Attack%, Double Hit% and official skill icons with full combat history.'
    },
    {
      view: 'pvp',
      navKey: 'pvp',
      icon: '🔥',
      titleDe: '4. PvP, Abyss-Sessions & Arena',
      titleEn: '4. PvP, Abyss Sessions & Arena',
      bodyDe: 'Sobald du den Abyss betrittst, startet die Session automatisch und trackt Kills, AP, Kinah und Loot. Arena of Solitude-Matches werden ebenfalls automatisch mitprotokolliert.',
      bodyEn: 'Entering the Abyss automatically starts a session tracking kills, AP, Kinah, and loot. Arena of Solitude matches are automatically recorded too.'
    },
    {
      view: 'timers',
      navKey: 'timers',
      icon: '⏱',
      titleDe: '5. Event- & Boss-Timer mit Sprach-Alerts',
      titleEn: '5. Event & Boss Timers with Voice Alerts',
      bodyDe: 'Server-genaue Timer für Shugo Festival, World- & Fieldbosse inkl. Fraktionsfilter (Asmodian/Elyos) und einer sequenziellen Neural-Sprachausgabe ohne Überlappung.',
      bodyEn: 'Server-accurate timers for Shugo Festival, World & Field Bosses with faction filters (Asmodian/Elyos) and sequential neural voice alerts.'
    },
    {
      view: 'checklists',
      navKey: 'checklists',
      icon: '☑',
      titleDe: '6. Daily & Weekly Checklisten (Auto-Sync)',
      titleEn: '6. Daily & Weekly Checklists (Auto-Sync)',
      bodyDe: 'Pro Charakter getrennte Daily- & Weekly-Aufgaben. Dungeons, Abyss, Arena, Fieldbosse, Hidden Cubes und Odyle-Aktivität werden im Spiel automatisch abgehakt.',
      bodyEn: 'Per-character Daily & Weekly tasks. Dungeons, Abyss, Arena, Field Bosses, Hidden Cubes, and Odyle activity auto-tick as you play.'
    },
    {
      view: 'armory',
      navKey: 'armory',
      icon: '🛡',
      titleDe: '7. Armory, Daevanion & Skill Specialties',
      titleEn: '7. Armory, Daevanion & Skill Specialties',
      bodyDe: 'Durchsuche Spieler direkt über PlayNC, prüfe Gear, Stigmas, lokale Skill-Specialties und das interaktive Daevanion-Board mit immer sichtbaren Node-Beschriftungen.',
      bodyEn: 'Inspect any character live from PlayNC — gear, stigmas, local skill specialties, and the interactive Daevanion Board with always-visible node labels.'
    },
    {
      view: 'prebuilder',
      navKey: 'prebuilder',
      icon: '✦',
      titleDe: '8. Soul Binding & Daevanion Pre-Builder',
      titleEn: '8. Soul Binding & Daevanion Pre-Builder',
      bodyDe: 'Plane deine Daevanion-Pfade, Skillpunkte und Soul-Binding-Rolls im Voraus und vergleiche Builds komplett lokal.',
      bodyEn: 'Plan your Daevanion paths, skill points, and Soul Binding rolls ahead of time and compare builds completely locally.'
    },
    {
      view: 'settings',
      navKey: 'settings',
      icon: '⚙',
      titleDe: '9. Themes, Stimme & Auto-Updater',
      titleEn: '9. Themes, Voice & Auto-Updater',
      bodyDe: 'Passe Themes, Klassenfarben, TTS-Lautstärke und automatische GitHub-Updates an. Hier kannst du diese Einführung jederzeit erneut starten!',
      bodyEn: 'Customize themes, class colors, TTS volume, and automatic GitHub updates. You can also replay this guided tour here anytime!'
    }
  ];
}

function clearTourSpotlights() {
  document.querySelectorAll('.tour-nav-spotlight').forEach((el) => el.classList.remove('tour-nav-spotlight'));
}

async function markOnboardingCompleted() {
  try {
    if (state.settings && !state.settings.onboardingCompleted) {
      const next = structuredClone(state.settings);
      next.onboardingCompleted = true;
      await saveSettings(next, { silent: true, rerender: false });
    }
  } catch {
    // non-fatal
  }
}

function closeGuidedTour({ complete = true } = {}) {
  tourActive = false;
  tourStepIndex = -1;
  clearTourSpotlights();
  const root = document.getElementById('tour-root');
  if (root) {
    root.innerHTML = '';
    root.setAttribute('aria-hidden', 'true');
  }
  if (complete) {
    void markOnboardingCompleted();
  }
}

function renderGuidedTour() {
  const root = document.getElementById('tour-root');
  if (!root || !tourActive) return;
  root.setAttribute('aria-hidden', 'false');
  clearTourSpotlights();

  if (tourStepIndex < 0) {
    root.innerHTML = `
      <div class="tour-backdrop" role="dialog" aria-modal="true">
        <div class="tour-card">
          <div style="display:flex;align-items:center;gap:12px;margin-bottom:12px;">
            <div class="brand-emblem" style="width:42px;height:42px;font-size:1rem;flex-shrink:0;">A2</div>
            <div>
              <h2 style="margin:0;font-size:1.15rem;color:#f8fafc;">${t('Willkommen bei AetherLog!', 'Welcome to AetherLog!')}</h2>
              <div class="muted" style="font-size:0.8rem;">${t('Dein nativer Aion 2 Companion & In-Game HUD', 'Your native Aion 2 Companion & In-Game HUD')}</div>
            </div>
          </div>
          <p style="font-size:0.88rem;line-height:1.55;color:#cbd5e1;margin:0 0 18px 0;">
            ${t(
              'Möchtest du eine kurze, interaktive Einführung durch alle Funktionen (Overlay, Live DPS, Abyss-Tracker, Boss-Timer, Checklisten, Armory & Daevanion)? Dauert ca. 45 Sekunden.',
              'Would you like a quick interactive guided tour through all modules (Overlay, Live DPS, Abyss Tracker, Boss Timers, Checklists, Armory & Daevanion)? Takes ~45 seconds.'
            )}
          </p>
          <div style="display:flex;justify-content:flex-end;gap:10px;flex-wrap:wrap;">
            <button type="button" class="btn" id="btn-tour-skip">${t('Überspringen', 'Skip')}</button>
            <button type="button" class="btn" id="btn-tour-setup-direct">⚙ ${t('Grundeinstellungen', 'Initial Setup')}</button>
            <button type="button" class="btn btn-primary btn-cta" id="btn-tour-begin">▶ ${t('Einführung starten', 'Start Guided Tour')}</button>
          </div>
        </div>
      </div>
    `;
    root.querySelector('#btn-tour-skip')?.addEventListener('click', () => closeGuidedTour({ complete: true }));
    root.querySelector('#btn-tour-setup-direct')?.addEventListener('click', () => {
      closeGuidedTour({ complete: false });
      openInitialSetupWizard({ fromOnboarding: true });
    });
    root.querySelector('#btn-tour-begin')?.addEventListener('click', () => {
      tourStepIndex = 0;
      navigateToTourStep();
    });
    return;
  }

  const steps = getTourSteps();
  const step = steps[tourStepIndex];
  if (!step) {
    closeGuidedTour({ complete: true });
    return;
  }

  const navBtn = document.querySelector(`.nav-item[data-nav-key="${step.navKey}"]`);
  if (navBtn) {
    navBtn.classList.add('tour-nav-spotlight');
    try { navBtn.scrollIntoView({ block: 'nearest', behavior: 'smooth' }); } catch {}
  }

  const isFirst = tourStepIndex === 0;
  const isLast = tourStepIndex === steps.length - 1;
  const pct = Math.round(((tourStepIndex + 1) / steps.length) * 100);

  root.innerHTML = `
    <div class="tour-backdrop is-step-mode" role="dialog" aria-modal="false">
      <div class="tour-card">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;margin-bottom:10px;">
          <span class="badge badge-accent" style="font-size:0.74rem;">🎓 ${t(`Schritt ${tourStepIndex + 1} von ${steps.length}`, `Step ${tourStepIndex + 1} of ${steps.length}`)}</span>
          <button type="button" class="btn btn-xs" id="btn-tour-close" title="${t('Beenden', 'Close')}">✕</button>
        </div>
        <div style="height:4px;border-radius:99px;background:rgba(148,163,184,0.18);overflow:hidden;margin-bottom:14px;">
          <div style="height:100%;width:${pct}%;background:linear-gradient(90deg,#38bdf8,#8b5cf6);transition:width 0.25s ease;"></div>
        </div>
        <h3 style="margin:0 0 8px 0;font-size:1.05rem;color:#f8fafc;display:flex;align-items:center;gap:8px;">
          <span>${step.icon}</span>
          <span>${t(step.titleDe, step.titleEn)}</span>
        </h3>
        <p style="margin:0 0 18px 0;font-size:0.86rem;line-height:1.55;color:#cbd5e1;">
          ${t(step.bodyDe, step.bodyEn)}
        </p>
        <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;">
          <button type="button" class="btn btn-sm" id="btn-tour-prev" ${isFirst ? 'disabled' : ''}>← ${t('Zurück', 'Back')}</button>
          <div style="display:flex;gap:8px;">
            <button type="button" class="btn btn-sm" id="btn-tour-finish-skip">${t('Beenden', 'Skip')}</button>
            <button type="button" class="btn btn-primary btn-sm btn-cta" id="btn-tour-next">
              ${isLast ? `${t('Weiter → Grundeinstellungen', 'Next → Initial Setup')}` : `${t('Weiter', 'Next')} →`}
            </button>
          </div>
        </div>
      </div>
    </div>
  `;

  root.querySelector('#btn-tour-close')?.addEventListener('click', () => closeGuidedTour({ complete: true }));
  root.querySelector('#btn-tour-finish-skip')?.addEventListener('click', () => closeGuidedTour({ complete: true }));
  root.querySelector('#btn-tour-prev')?.addEventListener('click', () => {
    if (tourStepIndex > 0) {
      tourStepIndex--;
      navigateToTourStep();
    }
  });
  root.querySelector('#btn-tour-next')?.addEventListener('click', () => {
    if (isLast) {
      closeGuidedTour({ complete: false });
      openInitialSetupWizard({ fromOnboarding: true });
    } else {
      tourStepIndex++;
      navigateToTourStep();
    }
  });
}

function navigateToTourStep() {
  const steps = getTourSteps();
  const step = steps[tourStepIndex];
  if (step && state.activeView !== step.view) {
    navigate(step.view);
  }
  renderGuidedTour();
}

function startGuidedTour({ skipAsk = false } = {}) {
  closeInitialSetupWizard({ complete: false });
  tourActive = true;
  tourStepIndex = skipAsk ? 0 : -1;
  if (skipAsk) {
    navigateToTourStep();
  } else {
    renderGuidedTour();
  }
}

// ==================== GUIDED INITIAL SETUP WIZARD (GRUNDEINSTELLUNGEN) ====================

let setupWizardState = null;

function closeInitialSetupWizard({ complete = false } = {}) {
  setupWizardOpen = false;
  setupWizardState = null;
  const root = document.getElementById('tour-root');
  if (root && !tourActive) {
    root.innerHTML = '';
    root.setAttribute('aria-hidden', 'true');
  }
  if (complete) {
    void markOnboardingCompleted();
  }
}

function openInitialSetupWizard({ fromOnboarding = false } = {}) {
  tourActive = false;
  clearTourSpotlights();
  setupWizardOpen = true;
  const s = state.settings || {};
  const ov = s.overlay || {};
  const curRegion = String(s.defaultRegion || 'eu').toLowerCase();
  const validRegions = ['eu', 'nae', 'naw', 'la', 'as'];
  setupWizardState = {
    fromOnboarding: Boolean(fromOnboarding),
    language: getActiveLanguage(),
    defaultRegion: validRegions.includes(curRegion) ? curRegion : 'eu',
    soundAlertsEnabled: s.soundAlertsEnabled !== false,
    voiceAlertsEnabled: s.voiceAlertsEnabled !== false,
    voiceVolumePct: Math.max(0, Math.min(100, Math.round(getEffectiveVoiceVolume(s.voiceVolume) * 100))),
    alertLeadMinutes: [1, 3, 5, 10].includes(Number(s.alertLeadMinutes)) ? Number(s.alertLeadMinutes) : 5,
    timerPopupEnabled: ov.timerPopupEnabled !== false,
    timerPopupFieldBosses: ov.timerPopupFieldBosses !== false,
    timerPopupWorldBosses: ov.timerPopupWorldBosses !== false,
    timerPopupEvents: ov.timerPopupEvents !== false,
    autoStartNpcap: s.autoStartNpcap !== false,
    overlayEnabled: ov.enabled !== false
  };
  renderInitialSetupWizard();
}

function renderInitialSetupWizard() {
  const root = document.getElementById('tour-root');
  if (!root || !setupWizardOpen || !setupWizardState) return;
  root.setAttribute('aria-hidden', 'false');

  const draft = setupWizardState;
  const isEn = draft.language === 'en';
  const lbl = (de, en) => (isEn ? en : de);
  const s = state.settings || {};
  const ov = s.overlay || {};
  const kbEdit = formatHotkeyDisplay(ov.hotkeyControls || 'Alt+E');
  const kbLock = formatHotkeyDisplay(s.overlayEditHotkey || 'Ctrl+Shift+L');
  const kbToggle = formatHotkeyDisplay(s.overlayToggleHotkey || 'Ctrl+Shift+O');
  const kbSearch = formatHotkeyDisplay(s.quickSearchHotkey || 'Ctrl+K');
  const kbBack = formatHotkeyDisplay(s.navBackHotkey || 'Alt+Left');

  const regions = [
    { id: 'eu', label: 'EU' },
    { id: 'nae', label: 'NA East' },
    { id: 'naw', label: 'NA West' },
    { id: 'la', label: 'LATAM' },
    { id: 'as', label: 'Asia' }
  ];
  const leadOptions = [1, 3, 5, 10];
  const volIcon = draft.voiceVolumePct === 0 ? '🔇' : draft.voiceVolumePct < 50 ? '🔉' : '🔊';

  root.innerHTML = `
    <div class="tour-backdrop" data-setup-backdrop role="dialog" aria-modal="true" aria-label="${escapeHtml(lbl('Grundeinstellungen einrichten', 'Initial Setup'))}">
      <div class="tour-card setup-wizard-card">
        <div class="setup-wizard-header">
          <div class="flex gap-sm" style="align-items:center;">
            <div class="brand-emblem" style="width:38px;height:38px;font-size:1rem;flex-shrink:0;">⚙</div>
            <div>
              <h2 style="margin:0;font-size:1.12rem;color:#f8fafc;">${escapeHtml(lbl('Grundeinstellungen einrichten', 'Initial Setup'))}</h2>
              <div class="muted" style="font-size:0.78rem;">${escapeHtml(lbl('Stelle Sprache, Region, Timer-Audio & Overlay in 15 Sekunden ein', 'Configure Language, Region, Timer Audio & Overlay in 15 seconds'))}</div>
            </div>
          </div>
          <button type="button" class="btn btn-xs" id="btn-setup-close" title="${escapeHtml(lbl('Schließen', 'Close'))}">✕</button>
        </div>

        <div class="setup-wizard-body">
          <!-- 1. Sprache & Region -->
          <div class="setup-wizard-section">
            <div class="setup-wizard-section-title">🌍 ${escapeHtml(lbl('1. Sprache & Region', '1. Language & Region'))}</div>
            <div class="setup-wizard-grid">
              <div class="setup-wizard-field">
                <span class="setup-wizard-label">${escapeHtml(lbl('App-Sprache', 'App Language'))}</span>
                <div class="setup-wizard-toggle-group">
                  <button type="button" class="setup-wizard-seg-btn ${draft.language === 'de' ? 'active' : ''}" data-setup-lang="de">🇩🇪 Deutsch</button>
                  <button type="button" class="setup-wizard-seg-btn ${draft.language === 'en' ? 'active' : ''}" data-setup-lang="en">🇬🇧 English</button>
                </div>
              </div>
              <div class="setup-wizard-field">
                <span class="setup-wizard-label">${escapeHtml(lbl('Standard-Region', 'Default Region'))}</span>
                <div class="setup-wizard-toggle-group setup-wizard-regions">
                  ${regions.map((r) => `
                    <button type="button" class="setup-wizard-seg-btn ${draft.defaultRegion === r.id ? 'active' : ''}" data-setup-region="${r.id}">${escapeHtml(r.label)}</button>
                  `).join('')}
                </div>
              </div>
            </div>
          </div>

          <!-- 2. Timer Alerts & Audio -->
          <div class="setup-wizard-section">
            <div class="setup-wizard-section-title">🔔 ${escapeHtml(lbl('2. Timer-Alerts & Audio', '2. Timer Alerts & Audio'))}</div>
            <div class="setup-wizard-row">
              <label class="setup-wizard-switch">
                <input type="checkbox" id="setup-sound-alerts" ${draft.soundAlertsEnabled ? 'checked' : ''} />
                <span>🔊 ${escapeHtml(lbl('Sound-Alerts', 'Sound Alerts'))}</span>
              </label>
              <label class="setup-wizard-switch">
                <input type="checkbox" id="setup-voice-alerts" ${draft.voiceAlertsEnabled ? 'checked' : ''} />
                <span>🎙 ${escapeHtml(lbl('Sprach-Alerts (Neural TTS)', 'Voice Alerts (Neural TTS)'))}</span>
              </label>
              <label class="setup-wizard-switch">
                <input type="checkbox" id="setup-timer-popups" ${draft.timerPopupEnabled ? 'checked' : ''} />
                <span>🪟 ${escapeHtml(lbl('Overlay Spawn Pop-ups', 'Overlay Spawn Pop-ups'))}</span>
              </label>
            </div>

            <div class="setup-wizard-grid" style="margin-top:0.55rem;">
              <div class="setup-wizard-field">
                <div class="flex" style="justify-content:space-between;align-items:center;">
                  <span class="setup-wizard-label">${volIcon} ${escapeHtml(lbl('Lautstärke', 'Volume'))}</span>
                  <span id="setup-vol-val" class="mono" style="font-size:0.78rem;font-weight:700;color:var(--accent);">${draft.voiceVolumePct}%</span>
                </div>
                <input type="range" id="setup-voice-vol" class="sidebar-volume-slider" min="0" max="100" step="5" value="${draft.voiceVolumePct}" />
              </div>
              <div class="setup-wizard-field">
                <span class="setup-wizard-label">⏱ ${escapeHtml(lbl('Vorwarnzeit', 'Lead Time'))}</span>
                <div class="setup-wizard-toggle-group">
                  ${leadOptions.map((m) => `
                    <button type="button" class="setup-wizard-seg-btn ${draft.alertLeadMinutes === m ? 'active' : ''}" data-setup-lead="${m}">${m} Min</button>
                  `).join('')}
                </div>
              </div>
            </div>

            <div class="setup-wizard-checks">
              <span class="setup-wizard-label" style="margin-right:4px;">${escapeHtml(lbl('Pop-up-Kategorien:', 'Pop-up Categories:'))}</span>
              <label class="setup-wizard-check">
                <input type="checkbox" id="setup-cat-field" ${draft.timerPopupFieldBosses ? 'checked' : ''} />
                <span>${escapeHtml(lbl('Field-Bosse', 'Field Bosses'))}</span>
              </label>
              <label class="setup-wizard-check">
                <input type="checkbox" id="setup-cat-world" ${draft.timerPopupWorldBosses ? 'checked' : ''} />
                <span>${escapeHtml(lbl('World-Bosse', 'World Bosses'))}</span>
              </label>
              <label class="setup-wizard-check">
                <input type="checkbox" id="setup-cat-events" ${draft.timerPopupEvents ? 'checked' : ''} />
                <span>${escapeHtml(lbl('Events', 'Events'))}</span>
              </label>
            </div>
          </div>

          <!-- 3. Overlay & Live Capture -->
          <div class="setup-wizard-section">
            <div class="setup-wizard-section-title">⚔ ${escapeHtml(lbl('3. Overlay & Live-Erfassung', '3. Overlay & Live Capture'))}</div>
            <div class="setup-wizard-row">
              <label class="setup-wizard-switch">
                <input type="checkbox" id="setup-auto-npcap" ${draft.autoStartNpcap ? 'checked' : ''} />
                <span>📡 ${escapeHtml(lbl('Npcap Live-Capture automatisch starten', 'Auto-Start Npcap Live Capture'))}</span>
              </label>
              <label class="setup-wizard-switch">
                <input type="checkbox" id="setup-overlay-enabled" ${draft.overlayEnabled ? 'checked' : ''} />
                <span>🪟 ${escapeHtml(lbl('In-Game Overlay aktivieren', 'Enable In-Game Overlay'))}</span>
              </label>
            </div>

            <div class="setup-wizard-keybind-list">
              <span class="setup-wizard-keybind-chip"><kbd class="kbd-chip">${escapeHtml(kbEdit)}</kbd> ${escapeHtml(lbl('Overlay Edit', 'Overlay Edit'))}</span>
              <span class="setup-wizard-keybind-chip"><kbd class="kbd-chip">${escapeHtml(kbLock)}</kbd> ${escapeHtml(lbl('Overlay Lock', 'Overlay Lock'))}</span>
              <span class="setup-wizard-keybind-chip"><kbd class="kbd-chip">${escapeHtml(kbToggle)}</kbd> ${escapeHtml(lbl('Overlay An/Aus', 'Overlay Toggle'))}</span>
              <span class="setup-wizard-keybind-chip"><kbd class="kbd-chip">${escapeHtml(kbSearch)}</kbd> ${escapeHtml(lbl('Suche', 'Search'))}</span>
              <span class="setup-wizard-keybind-chip"><kbd class="kbd-chip">${escapeHtml(kbBack)}</kbd> ${escapeHtml(lbl('Zurück', 'Back'))}</span>
            </div>
          </div>
        </div>

        <div class="setup-wizard-footer">
          <button type="button" class="btn btn-sm" id="btn-setup-cancel">${escapeHtml(lbl('Später', 'Later'))}</button>
          <button type="button" class="btn btn-primary btn-sm btn-cta" id="btn-setup-save">✓ ${escapeHtml(lbl('Speichern & Starten', 'Save & Start'))}</button>
        </div>
      </div>
    </div>
  `;

  root.querySelector('[data-setup-backdrop]')?.addEventListener('click', (e) => {
    if (e.target === e.currentTarget) closeInitialSetupWizard({ complete: draft.fromOnboarding });
  });
  root.querySelector('#btn-setup-close')?.addEventListener('click', () => {
    closeInitialSetupWizard({ complete: draft.fromOnboarding });
  });
  root.querySelector('#btn-setup-cancel')?.addEventListener('click', () => {
    closeInitialSetupWizard({ complete: draft.fromOnboarding });
  });

  root.querySelectorAll('[data-setup-lang]').forEach((btn) => {
    btn.addEventListener('click', () => {
      draft.language = btn.dataset.setupLang === 'en' ? 'en' : 'de';
      renderInitialSetupWizard();
    });
  });

  root.querySelectorAll('[data-setup-region]').forEach((btn) => {
    btn.addEventListener('click', () => {
      draft.defaultRegion = btn.dataset.setupRegion || 'eu';
      renderInitialSetupWizard();
    });
  });

  root.querySelectorAll('[data-setup-lead]').forEach((btn) => {
    btn.addEventListener('click', () => {
      draft.alertLeadMinutes = Number(btn.dataset.setupLead) || 5;
      renderInitialSetupWizard();
    });
  });

  root.querySelector('#setup-sound-alerts')?.addEventListener('change', (e) => {
    draft.soundAlertsEnabled = Boolean(e.target.checked);
  });
  root.querySelector('#setup-voice-alerts')?.addEventListener('change', (e) => {
    draft.voiceAlertsEnabled = Boolean(e.target.checked);
  });
  root.querySelector('#setup-timer-popups')?.addEventListener('change', (e) => {
    draft.timerPopupEnabled = Boolean(e.target.checked);
  });
  root.querySelector('#setup-cat-field')?.addEventListener('change', (e) => {
    draft.timerPopupFieldBosses = Boolean(e.target.checked);
  });
  root.querySelector('#setup-cat-world')?.addEventListener('change', (e) => {
    draft.timerPopupWorldBosses = Boolean(e.target.checked);
  });
  root.querySelector('#setup-cat-events')?.addEventListener('change', (e) => {
    draft.timerPopupEvents = Boolean(e.target.checked);
  });
  root.querySelector('#setup-auto-npcap')?.addEventListener('change', (e) => {
    draft.autoStartNpcap = Boolean(e.target.checked);
  });
  root.querySelector('#setup-overlay-enabled')?.addEventListener('change', (e) => {
    draft.overlayEnabled = Boolean(e.target.checked);
  });

  const volSlider = root.querySelector('#setup-voice-vol');
  const volVal = root.querySelector('#setup-vol-val');
  volSlider?.addEventListener('input', (e) => {
    const pct = Math.max(0, Math.min(100, Math.round(Number(e.target.value) || 0)));
    draft.voiceVolumePct = pct;
    if (volVal) volVal.textContent = `${pct}%`;
    setLiveVoiceVolume(pct / 100);
    syncAllVoiceVolumeUis();
  });

  root.querySelector('#btn-setup-save')?.addEventListener('click', async () => {
    const saveBtn = root.querySelector('#btn-setup-save');
    if (saveBtn) saveBtn.disabled = true;
    const wasOnboarding = draft.fromOnboarding;
    const next = structuredClone(state.settings || {});
    next.language = draft.language;
    next.defaultRegion = draft.defaultRegion;
    next.soundAlertsEnabled = draft.soundAlertsEnabled;
    next.voiceAlertsEnabled = draft.voiceAlertsEnabled;
    next.voiceVolume = draft.voiceVolumePct / 100;
    next.alertLeadMinutes = draft.alertLeadMinutes;
    next.autoStartNpcap = draft.autoStartNpcap;
    next.onboardingCompleted = true;
    next.overlay = {
      ...(next.overlay || {}),
      enabled: draft.overlayEnabled,
      timerPopupEnabled: draft.timerPopupEnabled,
      timerPopupFieldBosses: draft.timerPopupFieldBosses,
      timerPopupWorldBosses: draft.timerPopupWorldBosses,
      timerPopupEvents: draft.timerPopupEvents
    };

    closeInitialSetupWizard({ complete: false });
    setLiveVoiceVolume(next.voiceVolume);
    await saveSettings(next, { silent: true, rerender: true });
    syncAllVoiceVolumeUis();
    if (wasOnboarding) {
      navigate('dashboard');
    }
    notify(
      next.language === 'en'
        ? '✓ Initial setup saved — have fun in Atreia!'
        : '✓ Grundeinstellungen gespeichert — viel Spaß in Atreia!',
      'success',
      3800
    );
  });
}

function syncEditionAndVersionChrome() {
  const ver = state.health?.version || '7.20.0';
  const shortVer = ver.split('.').slice(0, 2).join('.');
  const isAdminClient = Boolean(state.health?.isAdminClient);
  const sub = document.getElementById('sidebar-version-sub');
  if (sub) {
    sub.textContent = isAdminClient ? `Aion 2 · v${shortVer} Admin` : `Aion 2 · v${shortVer}`;
  }
  const badge = document.getElementById('sidebar-edition-badge');
  if (badge) {
    badge.style.display = isAdminClient ? 'inline-flex' : 'none';
  }
  document.title = isAdminClient
    ? `AetherLog Admin v${shortVer} // Aion 2 Companion`
    : `AetherLog v${shortVer} // Aion 2 Companion`;
  syncUpdaterButtonChrome();
}

async function boot() {
  applyTheme(state.settings);
  bindShellEvents();
  syncShellChrome();

  await refreshAll();
  syncEditionAndVersionChrome();
  renderChangelogWhatsNewBanner();

  // Global Speed Optimization: silently pre-warm active character Armory right after boot (<50ms Armory open!)
  setTimeout(() => {
    void prewarmActiveArmoryCharacter();
  }, 450);

  // First-Run Onboarding Prompt (shown once until user starts or skips the tour)
  if (state.settings && state.settings.onboardingCompleted === false) {
    setTimeout(() => {
      if (!tourActive) startGuidedTour({ skipAsk: false });
    }, 650);
  }

  // Connect live SSE combat, settings & active-character stream
  api.subscribeCombat(
    (snapshot) => {
      state.combat = snapshot;
      syncCombatChrome(snapshot);
      if (state.activeView === 'dps' && typeof updateDpsLive === 'function') {
        try { updateDpsLive(viewRoot, snapshot, ctx); } catch {}
      } else if (state.activeView === 'dashboard' && typeof updateDashboardLive === 'function') {
        try { updateDashboardLive(viewRoot, snapshot, ctx); } catch {}
      }
    },
    (status) => {
      state.combatStreamStatus = status;
    },
    (updatedSettings) => {
      if (!updatedSettings) return;
      // CRITICAL GUARD: never let a stale/in-flight SSE settings snapshot within 5s of a user language click revert EN -> DE!
      const incoming = { ...updatedSettings };
      if (isWithinLanguageLockWindow(5000)) {
        incoming.language = getLanguageLockTarget();
      } else if (incoming.language === 'en' || incoming.language === 'de') {
        setActiveLanguage(incoming.language, { markUserIntent: false });
      } else {
        incoming.language = getActiveLanguage();
      }
      state.settings = ensureShopTrackerWidgetInSettings(incoming);
      setLiveVoiceVolume(state.settings.voiceVolume);
      applyTheme(state.settings);
      applyStaticI18n();
      syncShellChrome();
      syncAllVoiceVolumeUis();
      if (state.activeView === 'overlayEditor') {
        if (!isOverlayEditorInteracting()) renderActiveView();
      } else if (state.activeView === 'settings') {
        const ae = document.activeElement;
        const isTyping = Boolean(
          ae && viewRoot?.contains(ae) &&
          (ae.tagName === 'TEXTAREA' || (ae.tagName === 'INPUT' && ['text', 'number', 'search', 'url', 'range'].includes((ae.type || 'text').toLowerCase())))
        );
        if (!isTyping) renderActiveView();
      }
    },
    async (updatedMe) => {
      if (!updatedMe) return;
      const prevName = state.myCharacter?.name;
      const prevServerId = state.myCharacter?.serverId || state.myCharacter?.profile?.serverId || '';
      const prevRegion = state.myCharacter?.region || '';
      state.myCharacter = updatedMe;
      try {
        const langCode = getPlayNcLang();
        const nextRegion = updatedMe.region || state.settings?.defaultRegion || 'eu';
        const nextServerId = updatedMe.serverId || updatedMe.profile?.serverId || '';
        const nextCharId = getActiveShopCharacterId();
        const serverChanged = String(nextServerId) !== String(prevServerId) || nextRegion !== prevRegion;
        const tasks = [
          api.getRoster(),
          api.getChecklists(langCode),
          api.getShopTracker(nextCharId, langCode)
        ];
        if (serverChanged) {
          tasks.push(api.getTimers(langCode, nextRegion, nextServerId));
          if (nextRegion !== prevRegion) {
            tasks.push(api.getServers(nextRegion, langCode));
          }
        }
        const resArr = await Promise.allSettled(tasks);
        if (resArr[0].status === 'fulfilled' && Array.isArray(resArr[0].value)) {
          state.roster = resArr[0].value;
        }
        if (resArr[1].status === 'fulfilled' && resArr[1].value) {
          state.checklists = resArr[1].value;
        }
        if (resArr[2].status === 'fulfilled' && resArr[2].value) {
          state.shopTracker = resArr[2].value;
        }
        if (serverChanged && resArr[3]?.status === 'fulfilled' && Array.isArray(resArr[3].value)) {
          state.timers = resArr[3].value;
        }
        if (serverChanged && resArr[4]?.status === 'fulfilled' && Array.isArray(resArr[4].value)) {
          state.servers = resArr[4].value;
        }
      } catch {}
      syncShellChrome();
      if (updatedMe.detected && updatedMe.name && updatedMe.name !== prevName) {
        notify(
          t(
            `✨ Charakter erkannt: ${updatedMe.name}${updatedMe.serverName ? ` (${updatedMe.serverName})` : ''}`,
            `✨ Character detected: ${updatedMe.name}${updatedMe.serverName ? ` (${updatedMe.serverName})` : ''}`
          ),
          'success',
          4600
        );
        lastPrewarmKey = '';
        void prewarmActiveArmoryCharacter();
        renderActiveView();
      } else if (state.activeView === 'timers' || state.activeView === 'servers' || state.activeView === 'dashboard') {
        renderActiveView();
      }
    },
    {
      onPvp: (pvpState) => {
        if (!pvpState) return;
        state.pvp = pvpState;
        if (state.activeView === 'pvp' && typeof updatePvpLive === 'function') {
          try { updatePvpLive(viewRoot, pvpState, ctx); } catch {}
        }
      },
      onAbyssLoot: () => {
        if (state.activeView === 'pvp' && typeof onPvpAbyssLootEvent === 'function') {
          try { onPvpAbyssLootEvent(viewRoot, ctx); } catch {}
        }
      },
      onShopTracker: (updatedShop) => {
        if (!updatedShop || (!Array.isArray(updatedShop.items) && !Array.isArray(updatedShop.entries))) return;
        state.shopTracker = updatedShop;
        state.shopTrackerStatus = 'ready';
        state.shopTrackerError = '';
        if (state.activeView === 'dashboard') {
          try { updateDashboardShopTracker(viewRoot, ctx); } catch {}
        }
      },
      onBossKilled: (syncedTimer) => {
        if (!syncedTimer || !syncedTimer.id) return;
        if (!Array.isArray(state.timers)) state.timers = [];
        const idx = state.timers.findIndex((tm) => tm.id === syncedTimer.id);
        if (idx >= 0) state.timers[idx] = { ...state.timers[idx], ...syncedTimer };
        else state.timers.push(syncedTimer);
        notify(
          t(
            `☠ ${syncedTimer.name || 'Boss'} per Npcap als besiegt erkannt — Respawn synchronisiert.`,
            `☠ ${syncedTimer.name || 'Boss'} detected killed via Npcap — respawn synced.`
          ),
          'info',
          4200
        );
        if (state.activeView === 'timers') renderActiveView();
      },
      onChecklists: (updatedChecklists) => {
        if (!updatedChecklists) return;
        state.checklists = updatedChecklists;
        if (state.activeView === 'checklists') {
          try { updateChecklistsLive(viewRoot, ctx); } catch {}
        } else if (state.activeView === 'dashboard') {
          try { updateDashboardChecklists(viewRoot, ctx); } catch {}
        }
      },
      onUpdateStatus: (upd) => {
        if (!upd) return;
        state.updateStatus = upd;
        renderUpdateBanner();
        if (patcherOpen) renderPatcherModal();
        if (state.activeView === 'settings') {
          try { renderActiveView(); } catch {}
        }
      }
    }
  );

  // Hydrate initial GitHub Auto-Updater status
  api.getUpdateStatus().then((upd) => {
    if (upd) {
      state.updateStatus = upd;
      renderUpdateBanner();
      if (patcherOpen) renderPatcherModal();
    }
  }).catch(() => {});

  // 1-second clock + timer alert loop
  updateClocksAndAlerts();
  setInterval(updateClocksAndAlerts, 1000);

  // 20-second live regional ping refresh loop
  setInterval(() => {
    refreshLivePing();
  }, 20_000);
}

boot();
