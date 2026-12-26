// AetherLog v6 — Dedicated Boss & Event Timers View
// Categorized tabs (All | Events | World & Abyss Bosses | Field Bosses | ★ Favorites),
// Region/Zone sub-filters (All | Verteron | Altgard | Abyss) for all 56 individual bosses,
// Live Npcap 0x8D04 + 1-click "Mark Killed Now" respawn sync, inline TTS Volume slider (0%-100%),
// Favorite stars pinned to the In-Game Timers Overlay, and strict FIFO Neural Voice Alerts.

import {
  playAlertChime,
  setLiveVoiceVolume,
  getEffectiveVoiceVolume
} from '../state.js';

const WEEKDAYS_DE = ['So', 'Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa'];
const WEEKDAYS_EN = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
const TIMER_CATEGORIES = ['Events', 'WorldBoss', 'FieldBoss', 'Custom'];
const KILL_SYNC_STORAGE_KEY = 'aetherlog_fieldboss_kills_v1';

const ui = {
  tab: 'all', // all | events | worldboss | fieldboss | favorites
  factionFilter: 'auto', // auto | asmodian | elyos | all
  zoneFilter: 'all', // all | verteron | altgard | abyss
  search: '',
  timerModalOpen: false,
  editingTimerId: null,
  timerDraft: null,
  testingVoice: false,
  testingQueue: false,
  testingPopup: false,
  syncingLive: false,
  lastSyncedKey: '',
  lastNonZeroVolPct: 85
};

function getActiveCharacterServerContext(ctx) {
  const me = ctx?.state?.myCharacter || null;
  const activeRoster = (ctx?.state?.roster || []).find((r) => r.isActive) || null;
  const settings = ctx?.state?.settings || {};
  const servers = Array.isArray(ctx?.state?.servers) ? ctx.state.servers : [];

  const charName = String(me?.name || me?.profile?.name || activeRoster?.name || '').trim();
  const region = String(me?.region || me?.profile?.region || activeRoster?.region || settings.defaultRegion || 'eu').toLowerCase().trim() || 'eu';
  let serverId = Number(me?.serverId || me?.profile?.serverId || activeRoster?.serverId || 0);
  let serverName = String(me?.serverName || me?.profile?.server || activeRoster?.serverName || settings.defaultServer || '').trim();
  let faction = String(me?.profile?.faction || me?.faction || activeRoster?.faction || '').trim();

  const matchedSrv = servers.find((s) =>
    (serverId > 0 && Number(s.id || 0) === serverId) ||
    (serverName && String(s.name || '').toLowerCase() === serverName.toLowerCase())
  );
  if (matchedSrv) {
    if (!serverId && Number(matchedSrv.id) > 0) serverId = Number(matchedSrv.id);
    if (!serverName && matchedSrv.name) serverName = matchedSrv.name;
    if (!faction && matchedSrv.faction) faction = matchedSrv.faction;
  }

  const facLower = faction.toLowerCase();
  const ownFactionRegion = facLower.includes('asmo')
    ? 'altgard'
    : facLower.includes('elyos')
      ? 'verteron'
      : '';

  return { charName, region, serverId, serverName, faction, ownFactionRegion };
}

// Persistent deduplication set keyed by `${timer.id}:${nextTriggerEpochMinute}` (+ phase)
// Survives view re-mounts and fast ticks so a timer NEVER double-fires.
const firedTimerAlerts = new Set();
const MAX_FIRED_ALERT_KEYS = 400;

function getT(ctx) {
  if (typeof ctx?.t === 'function') return ctx.t;
  return (de, en) => (ctx?.state?.settings?.language === 'en' ? (en ?? de) : de);
}

function recordFiredAlertKey(key) {
  if (firedTimerAlerts.size >= MAX_FIRED_ALERT_KEYS) {
    const first = firedTimerAlerts.values().next().value;
    if (first !== undefined) firedTimerAlerts.delete(first);
  }
  firedTimerAlerts.add(key);
}

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function normalizeCategory(cat) {
  const raw = String(cat || '').trim().toLowerCase();
  if (raw === 'worldboss' || raw === 'world boss' || raw === 'boss' || raw === 'abyssboss') return 'WorldBoss';
  if (raw === 'fieldboss' || raw === 'field boss') return 'FieldBoss';
  if (raw === 'events' || raw === 'event' || raw === 'siege' || raw === 'reset') return 'Events';
  return 'Custom';
}

function categoryLabel(cat, t) {
  const norm = normalizeCategory(cat);
  if (norm === 'WorldBoss') return t('World & Abyss Boss', 'World & Abyss Boss');
  if (norm === 'FieldBoss') return t('Fieldboss', 'Field Boss');
  if (norm === 'Events') return t('Event', 'Event');
  return t('Benutzerdefiniert', 'Custom');
}

function defaultCategoryColor(cat) {
  const norm = normalizeCategory(cat);
  if (norm === 'WorldBoss') return '#c084fc';
  if (norm === 'FieldBoss') return '#f97316';
  if (norm === 'Events') return '#38bdf8';
  return '#818cf8';
}

function detectTimerRegion(item) {
  const code = Number(item?.mobCode || 0);
  if (code >= 2100000 && code < 2200000) return 'verteron';
  if (code >= 2400000 && code < 2500000) return 'altgard';
  if (code >= 2600000 && code < 2700000) return 'abyss';

  const hay = `${item?.zone || ''} ${item?.name || ''} ${item?.notes || ''}`.toLowerCase();
  if (hay.includes('verteron') || hay.includes('(elyos)') || hay.includes('elyos')) return 'verteron';
  if (hay.includes('altgard') || hay.includes('(asmodian)') || hay.includes('asmodian')) return 'altgard';
  if (hay.includes('abyss') || hay.includes('reshanta') || normalizeCategory(item?.category) === 'WorldBoss') return 'abyss';
  return 'other';
}

function regionBadgeHtml(region, t) {
  if (region === 'verteron') {
    return `<span class="badge badge-elyos" style="font-size:0.63rem;padding:1px 6px;">☀ Verteron</span>`;
  }
  if (region === 'altgard') {
    return `<span class="badge badge-asmodian" style="font-size:0.63rem;padding:1px 6px;">☽ Altgard</span>`;
  }
  if (region === 'abyss') {
    return `<span class="badge" style="background:rgba(192,132,252,0.14);color:#d8b4fe;border:1px solid rgba(192,132,252,0.42);font-size:0.63rem;padding:1px 6px;">🌌 ${t('Abyss', 'Abyss')}</span>`;
  }
  return '';
}

function formatCountdownLocal(sec) {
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

// ==================== DYNAMIC FIELD BOSS KILL-SYNC STORAGE ====================

function loadKillSyncMap() {
  try {
    const raw = window.localStorage?.getItem(KILL_SYNC_STORAGE_KEY);
    if (!raw) return {};
    const parsed = JSON.parse(raw);
    return parsed && typeof parsed === 'object' ? parsed : {};
  } catch {
    return {};
  }
}

function saveKillSyncMap(map) {
  try {
    window.localStorage?.setItem(KILL_SYNC_STORAGE_KEY, JSON.stringify(map));
  } catch {
    // ignore quota / storage restrictions
  }
}

function getKillSyncEntry(timerId) {
  if (!timerId) return null;
  const map = loadKillSyncMap();
  const entry = map[timerId];
  if (!entry || !Number.isFinite(entry.respawnAtMs)) return null;
  return entry;
}

function setKillSyncEntry(timerId, killedAtMs, intervalHours, source = 'manual') {
  const map = loadKillSyncMap();
  const safeHours = Math.max(1, Number(intervalHours) || 4);
  const respawnAtMs = killedAtMs + safeHours * 3600_000;
  map[timerId] = { killedAtMs, respawnAtMs, intervalHours: safeHours, source };
  saveKillSyncMap(map);
  return map[timerId];
}

function clearKillSyncEntry(timerId) {
  const map = loadKillSyncMap();
  if (timerId in map) {
    delete map[timerId];
    saveKillSyncMap(map);
  }
}

function isKillSyncSupported(timer) {
  const norm = normalizeCategory(timer?.category);
  return norm === 'FieldBoss' || (norm === 'WorldBoss' && timer?.scheduleType === 'interval_hours');
}

function parseIsoMs(iso) {
  if (!iso) return null;
  const ms = Date.parse(iso);
  return Number.isFinite(ms) ? ms : null;
}

function computeOcc(ctx, timer, now) {
  const nowDate = now instanceof Date ? now : new Date(now);
  const nowMs = nowDate.getTime();
  const localEntry = getKillSyncEntry(timer?.id);
  const serverKilledMs = parseIsoMs(timer?.lastKilledUtc);
  const durationMin = Math.max(1, Number(timer?.durationMinutes) || 20);
  const durationMs = durationMin * 60_000;

  // Priority 1: Live per-server `nextSpawnUtc` whenever present & valid (> now - 20m)
  const nextSpawnMs = parseIsoMs(timer?.nextSpawnUtc);
  const liveValidityFloorMs = nowMs - Math.max(20 * 60_000, durationMs);
  if (nextSpawnMs !== null && nextSpawnMs > liveValidityFloorMs) {
    const rawSrc = String(timer?.spawnSource || 'live-server').toLowerCase();
    const isManualMatch = Boolean(
      localEntry &&
      localEntry.source === 'manual' &&
      Number.isFinite(localEntry.respawnAtMs) &&
      Math.abs(localEntry.respawnAtMs - nextSpawnMs) <= 15_000
    );
    const spawnSource = isManualMatch
      ? 'manual'
      : (rawSrc === 'npcap-kill' || rawSrc === 'npcap')
        ? 'npcap-kill'
        : 'live-server';

    if (nowMs >= nextSpawnMs && nowMs < nextSpawnMs + durationMs) {
      const remainingSec = Math.max(0, Math.ceil((nextSpawnMs + durationMs - nowMs) / 1000));
      const elapsedPct = Math.min(100, Math.max(0, ((nowMs - nextSpawnMs) / durationMs) * 100));
      return {
        isActive: true,
        secondsRemaining: remainingSec,
        nextAt: new Date(nextSpawnMs),
        endsAt: new Date(nextSpawnMs + durationMs),
        formattedCountdown: formatCountdownLocal(remainingSec),
        progressPercent: elapsedPct,
        isKillSynced: spawnSource === 'npcap-kill' || spawnSource === 'manual',
        killedAtMs: serverKilledMs ?? localEntry?.killedAtMs ?? null,
        killSyncSource: spawnSource === 'npcap-kill' ? 'npcap' : (spawnSource === 'manual' ? 'manual' : null),
        spawnSource
      };
    }

    if (nextSpawnMs > nowMs) {
      const remainingSec = Math.max(0, Math.ceil((nextSpawnMs - nowMs) / 1000));
      const intervalSec = Math.max(1, Number(timer?.intervalHours) || 4) * 3600;
      const progressPercent = Math.min(100, Math.max(0, (1 - remainingSec / intervalSec) * 100));
      return {
        isActive: false,
        secondsRemaining: remainingSec,
        nextAt: new Date(nextSpawnMs),
        endsAt: new Date(nextSpawnMs + durationMs),
        formattedCountdown: formatCountdownLocal(remainingSec),
        progressPercent,
        isKillSynced: spawnSource === 'npcap-kill' || spawnSource === 'manual',
        killedAtMs: serverKilledMs ?? localEntry?.killedAtMs ?? null,
        killSyncSource: spawnSource === 'npcap-kill' ? 'npcap' : (spawnSource === 'manual' ? 'manual' : null),
        spawnSource
      };
    }
  }

  let effectiveKilledMs = null;
  let killSyncSource = null;

  if (serverKilledMs !== null && localEntry && Number.isFinite(localEntry.killedAtMs)) {
    // If local manual kill matches the server timestamp (within 10s), treat as manual; otherwise pick the newer timestamp
    if (Math.abs(localEntry.killedAtMs - serverKilledMs) <= 10_000) {
      effectiveKilledMs = localEntry.killedAtMs;
      killSyncSource = localEntry.source === 'npcap' ? 'npcap' : 'manual';
    } else if (serverKilledMs > localEntry.killedAtMs) {
      effectiveKilledMs = serverKilledMs;
      killSyncSource = 'npcap';
    } else {
      effectiveKilledMs = localEntry.killedAtMs;
      killSyncSource = localEntry.source === 'npcap' ? 'npcap' : 'manual';
    }
  } else if (serverKilledMs !== null) {
    effectiveKilledMs = serverKilledMs;
    killSyncSource = 'npcap';
  } else if (localEntry && Number.isFinite(localEntry.killedAtMs)) {
    effectiveKilledMs = localEntry.killedAtMs;
    killSyncSource = localEntry.source === 'npcap' ? 'npcap' : 'manual';
  }

  if (effectiveKilledMs !== null && isKillSyncSupported(timer)) {
    const intervalH = Math.max(1, Number(timer?.intervalHours) || Number(localEntry?.intervalHours) || 4);
    const intervalMs = intervalH * 3600_000;
    const spawnSource = killSyncSource === 'npcap' ? 'npcap-kill' : 'manual';

    let spawnMs = effectiveKilledMs + intervalMs;
    if (nowMs >= spawnMs + durationMs) {
      const elapsedCycles = Math.floor((nowMs - spawnMs) / intervalMs) + 1;
      spawnMs += elapsedCycles * intervalMs;
    }

    if (nowMs >= spawnMs && nowMs < spawnMs + durationMs) {
      const remainingSec = Math.max(0, Math.ceil((spawnMs + durationMs - nowMs) / 1000));
      const elapsedPct = Math.min(100, Math.max(0, ((nowMs - spawnMs) / durationMs) * 100));
      return {
        isActive: true,
        secondsRemaining: remainingSec,
        nextAt: new Date(spawnMs),
        endsAt: new Date(spawnMs + durationMs),
        formattedCountdown: formatCountdownLocal(remainingSec),
        progressPercent: elapsedPct,
        isKillSynced: true,
        killedAtMs: effectiveKilledMs,
        killSyncSource,
        spawnSource
      };
    }

    const remainingSec = Math.max(0, Math.ceil((spawnMs - nowMs) / 1000));
    const windowSec = intervalMs / 1000;
    const progressPercent = Math.min(100, Math.max(0, (1 - remainingSec / windowSec) * 100));
    return {
      isActive: false,
      secondsRemaining: remainingSec,
      nextAt: new Date(spawnMs),
      endsAt: new Date(spawnMs + durationMs),
      formattedCountdown: formatCountdownLocal(remainingSec),
      progressPercent,
      isKillSynced: true,
      killedAtMs: effectiveKilledMs,
      killSyncSource,
      spawnSource
    };
  }

  if (ctx?.computeNextOccurrence) {
    const base = ctx.computeNextOccurrence(timer, nowDate);
    return {
      ...base,
      isKillSynced: effectiveKilledMs !== null,
      killedAtMs: effectiveKilledMs,
      killSyncSource,
      spawnSource: base.spawnSource || 'schedule'
    };
  }

  return {
    isActive: false,
    secondsRemaining: 3600,
    nextAt: new Date(nowMs + 3600_000),
    endsAt: new Date(nowMs + 4800_000),
    formattedCountdown: '60:00',
    progressPercent: 0,
    isKillSynced: effectiveKilledMs !== null,
    killedAtMs: effectiveKilledMs,
    killSyncSource,
    spawnSource: 'schedule'
  };
}

function formatLocalTime(dateObj, lang) {
  if (!(dateObj instanceof Date) || Number.isNaN(dateObj.getTime())) return '--:--';
  const locale = lang === 'en' ? 'en-US' : 'de-DE';
  const now = new Date();
  if (dateObj.toDateString() === now.toDateString()) {
    return dateObj.toLocaleTimeString(locale, { hour: '2-digit', minute: '2-digit' });
  }
  return dateObj.toLocaleString(locale, { weekday: 'short', hour: '2-digit', minute: '2-digit' });
}

function formatScheduleBadge(item, lang, t) {
  const st = item?.scheduleType || 'hourly';
  const pad = (v) => String(Math.max(0, Number(v) || 0)).padStart(2, '0');
  if (st === 'hourly') {
    return t(`Stündlich :${pad(item.minuteOfHour)}`, `Hourly :${pad(item.minuteOfHour)}`);
  }
  if (st === 'interval_hours') {
    const h = Math.max(1, Number(item.intervalHours) || 2);
    return normalizeCategory(item.category) === 'FieldBoss'
      ? t(`Respawn ${h} Std.`, `${h}h Respawn`)
      : t(`Alle ${h} Std.`, `Every ${h}h`);
  }
  if (st === 'daily_utc') {
    return t(
      `Täglich ${pad(item.anchorHourUtc)}:${pad(item.minuteOfHour)} UTC`,
      `Daily ${pad(item.anchorHourUtc)}:${pad(item.minuteOfHour)} UTC`
    );
  }
  if (st === 'weekly_utc') {
    const names = lang === 'en' ? WEEKDAYS_EN : WEEKDAYS_DE;
    const days = (Array.isArray(item.daysOfWeek) ? item.daysOfWeek : [])
      .map((d) => names[Number(d)] || '')
      .filter(Boolean)
      .join('/');
    return `${days || names[3]} ${pad(item.anchorHourUtc)}:${pad(item.minuteOfHour)} UTC`;
  }
  return '';
}

// Strictly route ALL voice alerts through the shared FIFO sequential queue (ctx.speakAlert).
// Never call window.speechSynthesis.speak() or raw Audio() directly here.
async function speakNaturalAlert(ctx, text, { force = false } = {}) {
  const cleanText = String(text || '').trim();
  if (!cleanText) return false;

  const lang = ctx?.state?.settings?.language === 'en' ? 'en' : 'de';
  const voice = ctx?.state?.settings?.preferredVoice || ctx?.state?.settings?.voiceName || (lang === 'en' ? 'en-US-AriaNeural' : 'de-DE-KatjaNeural');

  if (typeof ctx?.speakAlert === 'function') {
    try {
      return await ctx.speakAlert(cleanText, { lang, voice, force });
    } catch {
      return false;
    }
  }
  if (typeof ctx?.speakVoiceAlert === 'function') {
    try {
      return await ctx.speakVoiceAlert(cleanText, { lang, voice, force });
    } catch {
      return false;
    }
  }
  return false;
}

function defaultTimerDraft() {
  const defaultCat = ui.tab === 'fieldboss'
    ? 'FieldBoss'
    : ui.tab === 'worldboss'
      ? 'WorldBoss'
      : 'Events';

  return {
    id: '',
    name: '',
    category: defaultCat,
    zone: '',
    scheduleType: defaultCat === 'FieldBoss' ? 'interval_hours' : 'hourly',
    minuteOfHour: 0,
    intervalHours: defaultCat === 'FieldBoss' ? 4 : 3,
    anchorHourUtc: 0,
    daysOfWeek: [4, 6],
    durationMinutes: defaultCat === 'FieldBoss' ? 20 : 30,
    alertEnabled: true,
    favorite: ui.tab === 'favorites',
    color: defaultCategoryColor(defaultCat),
    notes: ''
  };
}

function renderActiveServerSyncBar(ctx, timers, now) {
  const t = getT(ctx);
  const srvCtx = getActiveCharacterServerContext(ctx);
  const nowMs = now.getTime();
  const liveSyncedCount = timers.filter((tm) => {
    const ms = parseIsoMs(tm?.nextSpawnUtc);
    const durMs = Math.max(20, Number(tm?.durationMinutes) || 20) * 60_000;
    return ms !== null && ms > nowMs - durMs && String(tm?.spawnSource || 'live-server').toLowerCase() !== 'npcap-kill';
  }).length;
  const npcapSyncedCount = timers.filter((tm) => String(tm?.spawnSource || '').toLowerCase() === 'npcap-kill' || Boolean(tm?.lastKilledUtc)).length;
  const regUpper = srvCtx.region.toUpperCase();
  const facTag = srvCtx.faction ? ` (${esc(srvCtx.faction)})` : '';

  return `
    <div class="card" style="margin-bottom:10px;padding:10px 14px;border-color:${liveSyncedCount > 0 ? 'rgba(34,197,94,0.45)' : 'rgba(var(--accent-rgb),0.4)'};background:linear-gradient(120deg, rgba(16,185,129,0.09), rgba(15,23,42,0.92) 55%, rgba(var(--accent-rgb),0.1));">
      <div class="flex-between flex-wrap" style="gap:10px;align-items:center;">
        <div class="flex-wrap" style="gap:8px;align-items:center;">
          <span style="font-size:0.84rem;font-weight:700;color:var(--text-primary);">
            🌍 ${srvCtx.charName
              ? `${t('Synchronisiert mit', 'Synced to')} <strong style="color:#fff;">${esc(srvCtx.charName)}</strong> · <span class="mono" style="color:var(--accent);">${esc(regUpper)}</span> · <strong style="color:#e2e8f0;">${esc(srvCtx.serverName || 'Lumiel')}</strong><span class="muted">${facTag}</span>`
              : `${t('Aktiver Server', 'Active Server')}: <span class="mono" style="color:var(--accent);">${esc(regUpper)}</span> · <strong style="color:#e2e8f0;">${esc(srvCtx.serverName || 'Lumiel')}</strong><span class="muted">${facTag}</span>`}
          </span>
          <span class="badge ${liveSyncedCount > 0 ? 'badge-live' : 'badge-idle'}" style="font-size:0.71rem;" title="${t('Echte pro-Server Respawn-Zeitstempel für deinen synchronisierten Server', 'Live per-server respawn timestamps synced to your active character server')}">
            🟢 ${t(`Live Server-Respawns (${liveSyncedCount} synchronisiert)`, `Live Server Respawns (${liveSyncedCount} synced)`)}
          </span>
          ${npcapSyncedCount > 0 ? `
            <span class="badge badge-accent" style="font-size:0.69rem;">
              ☠ ${t(`Live Npcap (${npcapSyncedCount})`, `Live Npcap (${npcapSyncedCount})`)}
            </span>` : ''}
          ${srvCtx.ownFactionRegion ? `
            <span class="badge ${srvCtx.ownFactionRegion === 'altgard' ? 'badge-asmodian' : 'badge-elyos'}" style="font-size:0.68rem;">
              ★ ${srvCtx.ownFactionRegion === 'altgard' ? t('Fokus: Altgard (Asmodian)', 'Focus: Altgard (Asmodian)') : t('Fokus: Verteron (Elyos)', 'Focus: Verteron (Elyos)')}
            </span>` : ''}
        </div>
        <div class="flex gap-sm" style="align-items:center;">
          <button type="button" class="btn btn-primary btn-sm btn-cta" data-sync-live-timers ${ui.syncingLive ? 'disabled' : ''}>
            🔄 ${ui.syncingLive ? t('Synchronisiere…', 'Syncing…') : t('Live-Timer synchronisieren', 'Sync Live Timers')}
          </button>
        </div>
      </div>
    </div>
  `;
}

function renderVoiceControlBar(ctx) {
  const t = getT(ctx);
  const s = ctx.state?.settings || {};
  const isEn = s.language === 'en';
  const voiceOn = s.voiceAlertsEnabled !== false;
  const soundOn = s.soundAlertsEnabled !== false;
  const leadMin = Math.max(1, Number(s.alertLeadMinutes) || 5);
  const voiceBadge = isEn ? 'Neural Voice (Aria / Guy EN)' : 'Neural-Stimme (Katja / Conrad DE)';
  const vol = getEffectiveVoiceVolume(s.voiceVolume);
  const volPct = Math.round(vol * 100);
  const volIcon = volPct === 0 ? '🔇' : volPct < 50 ? '🔉' : '🔊';

  return `
    <div class="card" style="margin-bottom:12px;padding:11px 14px;">
      <div class="flex-between flex-wrap" style="gap:10px;">
        <div class="flex-wrap" style="gap:12px;align-items:center;">
          <label class="switch">
            <input type="checkbox" data-voice-toggle ${voiceOn ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span style="font-weight:700;font-size:0.84rem;">🗣 ${t('Natürliche Sprach-Alerts', 'Natural Voice Alerts')}</span>
          </label>
          <span class="badge badge-accent" style="font-size:0.7rem;">🎙 ${voiceBadge}</span>
          <label class="switch">
            <input type="checkbox" data-sound-toggle ${soundOn ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span style="font-size:0.82rem;">🔔 ${t('Signalton', 'Chime')}</span>
          </label>
          <div class="flex gap-sm" style="font-size:0.8rem;align-items:center;">
            <span class="muted">${t('Vorlauf:', 'Lead:')}</span>
            <select class="select" data-lead-min style="width:auto;padding:4px 8px;">
              ${[1, 2, 3, 5, 10, 15].map((m) => `<option value="${m}" ${leadMin === m ? 'selected' : ''}>${m} ${t('Min.', 'min')}</option>`).join('')}
            </select>
          </div>
        </div>
        <div class="flex gap-sm flex-wrap" style="align-items:center;">
          <div class="pill" style="display:inline-flex;align-items:center;gap:6px;padding:3px 9px;border-color:rgba(var(--accent-rgb),0.4);" title="${t('Text-to-Speech Lautstärke (0% – 100%)', 'Text-to-Speech Voice Volume (0% – 100%)')}">
            <button type="button" class="btn btn-ghost btn-xs" data-timers-voice-mute style="padding:0 2px;min-height:auto;line-height:1;" title="${t('Stummschalten / Ton an', 'Mute / Unmute')}">
              <span data-timers-voice-icon>${volIcon}</span>
            </button>
            <input type="range" min="0" max="100" step="1" value="${volPct}" data-timers-voice-volume aria-label="${t('Sprach-Lautstärke', 'Voice Volume')}" style="width:76px;accent-color:var(--accent);cursor:pointer;" />
            <span class="mono" data-timers-voice-pct style="font-size:0.74rem;font-weight:800;min-width:34px;text-align:right;color:${volPct === 0 ? '#f87171' : 'var(--text-primary)'};">${volPct}%</span>
          </div>
          <button type="button" class="btn btn-sm" data-test-voice ${ui.testingVoice || ui.testingQueue ? 'disabled' : ''}>
            🔊 ${ui.testingVoice ? t('Spiele ab…', 'Speaking…') : t('Stimme testen', 'Test Voice')}
          </button>
          <button type="button" class="btn btn-sm" data-test-voice-queue ${ui.testingVoice || ui.testingQueue ? 'disabled' : ''} title="${t('Reiht 2 Sprach-Alerts nacheinander ein — prüft, dass nichts überlappt.', 'Queues 2 alerts simultaneously to verify strict sequential playback without overlap.')}">
            📋 ${ui.testingQueue ? t('Queue läuft…', 'Playing Queue…') : t('2 Alerts testen (Queue)', 'Test 2 Alerts (Queue)')}
          </button>
          <button type="button" class="btn btn-primary btn-sm btn-cta" data-open-new-timer>+ ${t('Neuer Timer', 'New Timer')}</button>
        </div>
      </div>
    </div>
  `;
}

function renderOverlayPopupControlBar(ctx) {
  const t = getT(ctx);
  const ov = ctx.state?.settings?.overlay || {};
  const enabled = ov.timerPopupEnabled !== false;
  const leadSec = Number(ov.timerPopupLeadSeconds) || 180;
  const staySec = Number(ov.timerPopupStayAfterSpawnSeconds) || 45;
  const showField = ov.timerPopupFieldBosses !== false;
  const showWorld = ov.timerPopupWorldBosses !== false;
  const showEvents = ov.timerPopupEvents !== false;
  const disabledAttr = enabled ? '' : 'disabled';
  const dimStyle = enabled ? '' : 'opacity:0.52;';

  return `
    <div class="card" style="margin-bottom:12px;padding:10px 14px;border-color:${enabled ? 'rgba(245,158,11,0.34)' : 'var(--border-subtle)'};background:linear-gradient(120deg, rgba(245,158,11,0.06), rgba(15,23,42,0.92) 55%, rgba(56,189,248,0.06));">
      <div class="flex-between flex-wrap" style="gap:10px;align-items:center;">
        <div class="flex-wrap" style="gap:10px;align-items:center;">
          <label class="switch">
            <input type="checkbox" data-timer-popup-bool="timerPopupEnabled" ${enabled ? 'checked' : ''} />
            <span class="switch-track"></span>
            <span style="font-weight:700;font-size:0.83rem;">🔔 ${t('Overlay Spawn-Popups', 'Overlay Spawn Popups')}</span>
          </label>
          <div class="flex gap-sm flex-wrap" style="align-items:center;font-size:0.78rem;${dimStyle}">
            <span class="muted">${t('Vorlauf:', 'Lead:')}</span>
            <select class="select" data-timer-popup-num="timerPopupLeadSeconds" style="width:auto;padding:3px 7px;font-size:0.77rem;" ${disabledAttr}>
              <option value="60" ${leadSec === 60 ? 'selected' : ''}>1 ${t('Min. (60s)', 'min (60s)')}</option>
              <option value="180" ${leadSec === 180 ? 'selected' : ''}>3 ${t('Min. (180s)', 'min (180s)')}</option>
              <option value="300" ${leadSec === 300 ? 'selected' : ''}>5 ${t('Min. (300s)', 'min (300s)')}</option>
              <option value="600" ${leadSec === 600 ? 'selected' : ''}>10 ${t('Min. (600s)', 'min (600s)')}</option>
            </select>
            <span class="muted">${t('Nach Spawn:', 'Stay:')}</span>
            <select class="select" data-timer-popup-num="timerPopupStayAfterSpawnSeconds" style="width:auto;padding:3px 7px;font-size:0.77rem;" ${disabledAttr}>
              <option value="30" ${staySec === 30 ? 'selected' : ''}>30s</option>
              <option value="45" ${staySec === 45 ? 'selected' : ''}>45s</option>
              <option value="60" ${staySec === 60 ? 'selected' : ''}>60s</option>
            </select>
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.73rem;">
              <input type="checkbox" data-timer-popup-bool="timerPopupFieldBosses" ${showField ? 'checked' : ''} ${disabledAttr} />
              <span>👹 ${t('Fieldbosse', 'Field Bosses')}</span>
            </label>
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.73rem;">
              <input type="checkbox" data-timer-popup-bool="timerPopupWorldBosses" ${showWorld ? 'checked' : ''} ${disabledAttr} />
              <span>👑 ${t('World-Bosse', 'World Bosses')}</span>
            </label>
            <label class="pill" style="cursor:pointer;gap:4px;font-size:0.73rem;">
              <input type="checkbox" data-timer-popup-bool="timerPopupEvents" ${showEvents ? 'checked' : ''} ${disabledAttr} />
              <span>🌐 ${t('Events', 'Events')}</span>
            </label>
          </div>
        </div>
        <div class="flex gap-sm" style="align-items:center;">
          <button type="button" class="btn btn-sm" data-test-timer-popup ${ui.testingPopup ? 'disabled' : ''} style="border-color:rgba(245,158,11,0.52);color:#fde68a;"
            title="${t('Sendet sofort ein Test-Spawn-Popup an das In-Game Overlay', 'Sends an immediate test spawn popup toast to the In-Game Overlay')}">
            🔔 ${ui.testingPopup ? t('Sende Popup…', 'Sending Popup…') : t('Spawn-Popup testen', 'Test Spawn Popup')}
          </button>
        </div>
      </div>
    </div>
  `;
}

function renderZoneSubFilterBar(ctx, tabItems, allTimersForCounts) {
  const t = getT(ctx);
  const srvCtx = getActiveCharacterServerContext(ctx);
  const myFac = srvCtx.ownFactionRegion === 'altgard' ? 'asmodian' : (srvCtx.ownFactionRegion === 'verteron' ? 'elyos' : '');
  const autoLabel = myFac === 'asmodian'
    ? t('★ Auto (Asmodian)', '★ Auto (Asmodian)')
    : myFac === 'elyos'
      ? t('★ Auto (Elyos)', '★ Auto (Elyos)')
      : t('★ Auto (Fraktion)', '★ Auto (Faction)');

  const factionBarHtml = `
    <div class="flex gap-sm flex-wrap" style="margin-bottom:8px;align-items:center;">
      <span class="muted" style="font-size:0.77rem;font-weight:700;">⚔ ${t('Fraktion:', 'Faction:')}</span>
      <button type="button" class="pill-btn ${ui.factionFilter === 'auto' ? 'active' : ''}" data-timer-faction-filter="auto" title="${t('Zeigt automatisch nur deine Fraktion + gemeinsame Events & Abyss-Bosse', 'Automatically shows only your character faction + shared Events & Abyss Bosses')}">
        ${autoLabel}
      </button>
      <button type="button" class="pill-btn ${ui.factionFilter === 'asmodian' ? 'active' : ''}" data-timer-faction-filter="asmodian" style="${ui.factionFilter === 'asmodian' ? '' : 'border-color:rgba(167,139,250,0.48);color:#c4b5fd;'}">
        ☽ ${t('Asmodian + Shared', 'Asmodian + Shared')}
      </button>
      <button type="button" class="pill-btn ${ui.factionFilter === 'elyos' ? 'active' : ''}" data-timer-faction-filter="elyos" style="${ui.factionFilter === 'elyos' ? '' : 'border-color:rgba(251,191,36,0.45);color:#fde68a;'}">
        ☀ ${t('Elyos + Shared', 'Elyos + Shared')}
      </button>
      <button type="button" class="pill-btn ${ui.factionFilter === 'all' ? 'active' : ''}" data-timer-faction-filter="all">
        🌐 ${t('Beide Fraktionen', 'Both Factions')}
      </button>
    </div>
  `;

  if (ui.tab === 'events') return factionBarHtml;

  const vertCount = tabItems.filter((x) => detectTimerRegion(x) === 'verteron').length;
  const altCount = tabItems.filter((x) => detectTimerRegion(x) === 'altgard').length;
  const abyssCount = tabItems.filter((x) => detectTimerRegion(x) === 'abyss').length;
  const isVertMine = srvCtx.ownFactionRegion === 'verteron';
  const isAltMine = srvCtx.ownFactionRegion === 'altgard';

  if (ui.tab === 'fieldboss') {
    return `${factionBarHtml}
      <div class="flex gap-sm flex-wrap" style="margin-bottom:10px;align-items:center;">
        <span class="muted" style="font-size:0.77rem;font-weight:700;">🗺 ${t('Region / Zone:', 'Region / Zone:')}</span>
        <button type="button" class="pill-btn ${ui.zoneFilter === 'all' ? 'active' : ''}" data-timer-zone-filter="all">
          ${t('Alle Fieldbosse', 'All Field Bosses')} (${tabItems.length})
        </button>
        ${vertCount > 0 ? `<button type="button" class="pill-btn ${ui.zoneFilter === 'verteron' ? 'active' : ''}" data-timer-zone-filter="verteron" style="${ui.zoneFilter === 'verteron' ? '' : `border-color:rgba(251,191,36,${isVertMine ? '0.78' : '0.38'});color:#fde68a;${isVertMine ? 'background:rgba(245,158,11,0.12);' : ''}`}">
          ☀ Verteron (Elyos) (${vertCount})${isVertMine ? ' ★' : ''}
        </button>` : ''}
        ${altCount > 0 ? `<button type="button" class="pill-btn ${ui.zoneFilter === 'altgard' ? 'active' : ''}" data-timer-zone-filter="altgard" style="${ui.zoneFilter === 'altgard' ? '' : `border-color:rgba(167,139,250,${isAltMine ? '0.82' : '0.4'});color:#c4b5fd;${isAltMine ? 'background:rgba(139,92,246,0.16);' : ''}`}">
          ☽ Altgard (Asmodian) (${altCount})${isAltMine ? ' ★' : ''}
        </button>` : ''}
      </div>
    `;
  }

  if (vertCount === 0 && altCount === 0 && abyssCount === 0) return factionBarHtml;

  return `${factionBarHtml}
    <div class="flex gap-sm flex-wrap" style="margin-bottom:10px;align-items:center;">
      <span class="muted" style="font-size:0.77rem;font-weight:700;">🗺 ${t('Zone filtern:', 'Zone Filter:')}</span>
      <button type="button" class="pill-btn ${ui.zoneFilter === 'all' ? 'active' : ''}" data-timer-zone-filter="all">
        ${t('Alle', 'All')} (${tabItems.length})
      </button>
      ${vertCount > 0 ? `
        <button type="button" class="pill-btn ${ui.zoneFilter === 'verteron' ? 'active' : ''}" data-timer-zone-filter="verteron" style="${ui.zoneFilter === 'verteron' ? '' : `border-color:rgba(251,191,36,${isVertMine ? '0.78' : '0.38'});color:#fde68a;${isVertMine ? 'background:rgba(245,158,11,0.12);' : ''}`}">
          ☀ Verteron (Elyos) (${vertCount})${isVertMine ? ' ★' : ''}
        </button>` : ''}
      ${altCount > 0 ? `
        <button type="button" class="pill-btn ${ui.zoneFilter === 'altgard' ? 'active' : ''}" data-timer-zone-filter="altgard" style="${ui.zoneFilter === 'altgard' ? '' : `border-color:rgba(167,139,250,${isAltMine ? '0.82' : '0.4'});color:#c4b5fd;${isAltMine ? 'background:rgba(139,92,246,0.16);' : ''}`}">
          ☽ Altgard (Asmodian) (${altCount})${isAltMine ? ' ★' : ''}
        </button>` : ''}
      ${abyssCount > 0 ? `
        <button type="button" class="pill-btn ${ui.zoneFilter === 'abyss' ? 'active' : ''}" data-timer-zone-filter="abyss" style="${ui.zoneFilter === 'abyss' ? '' : 'border-color:rgba(192,132,252,0.4);color:#d8b4fe;'}">
          🌌 ${t('Abyss', 'Abyss')} (${abyssCount})
        </button>` : ''}
    </div>
  `;
}

function renderSearchFilterBar(ctx, shownCount, totalInTab) {
  const t = getT(ctx);
  const query = ui.search || '';
  return `
    <div class="flex-between flex-wrap" style="gap:10px;margin-bottom:12px;align-items:center;">
      <div style="position:relative;flex:1;min-width:240px;max-width:440px;">
        <input
          type="text"
          class="input"
          data-timer-search
          value="${esc(query)}"
          placeholder="🔍 ${t('Boss, Event oder Zone suchen (z.B. Kaira, Nahma, Verteron, Altgard, Gartua)…', 'Search boss, event, or zone (e.g. Kaira, Nahma, Verteron, Altgard, Gartua)…')}"
          style="padding-right:32px;"
        />
        ${query ? `<button type="button" class="btn btn-ghost btn-xs" data-clear-timer-search style="position:absolute;right:5px;top:50%;transform:translateY(-50%);padding:2px 6px;" title="${t('Suche leeren', 'Clear search')}">✕</button>` : ''}
      </div>
      <div class="flex gap-sm flex-wrap" style="align-items:center;font-size:0.78rem;">
        <span class="muted" data-timer-match-count>
          ${query || ui.zoneFilter !== 'all'
            ? t(`${shownCount} von ${totalInTab} Treffern`, `${shownCount} of ${totalInTab} matches`)
            : t(`${totalInTab} Einträge in dieser Ansicht`, `${totalInTab} entries in this tab`)}
        </span>
        <span class="pill" style="font-size:0.72rem;" title="${t('Npcap 0x8D04 synchronisiert Boss-Kills automatisch — oder klicke „☠ Jetzt besiegt“ für manuellen Shard-Sync.', 'Npcap 0x8D04 auto-syncs boss deaths live — or click "☠ Killed Now" for manual shard sync.')}">
          ☠ ${t('Live Npcap & 1-Klick Respawn-Sync', 'Live Npcap & 1-Click Respawn Sync')}
        </span>
      </div>
    </div>
  `;
}

function renderTimerModalHtml(ctx) {
  const t = getT(ctx);
  if (!ui.timerModalOpen || !ui.timerDraft) return '';
  const d = ui.timerDraft;
  const st = d.scheduleType || 'hourly';
  const normCat = normalizeCategory(d.category);
  const isEn = ctx.state?.settings?.language === 'en';
  const dayNames = isEn ? WEEKDAYS_EN : WEEKDAYS_DE;
  const selectedDays = new Set(Array.isArray(d.daysOfWeek) ? d.daysOfWeek.map(Number) : []);

  return `
    <div class="card" style="margin-bottom:14px;border-color:rgba(var(--accent-rgb),0.6);">
      <div class="flex-between" style="margin-bottom:10px;">
        <h3 class="card-title">${ui.editingTimerId ? t('Timer bearbeiten', 'Edit Timer') : t('Neuen Timer erstellen', 'Create New Timer')}</h3>
        <button type="button" class="btn btn-ghost btn-xs" data-close-timer-form>✕</button>
      </div>
      <form data-timer-form class="stack">
        <div class="grid-3">
          <div class="form-group">
            <label class="form-label">${t('Name', 'Name')} *</label>
            <input class="input" name="name" required value="${esc(d.name)}" placeholder="${t('z.B. Immortal Gartua', 'e.g. Immortal Gartua')}" />
          </div>
          <div class="form-group">
            <label class="form-label">${t('Kategorie', 'Category')}</label>
            <select class="select" name="category">
              ${TIMER_CATEGORIES.map((cat) => `<option value="${cat}" ${normCat === cat ? 'selected' : ''}>${esc(categoryLabel(cat, t))}</option>`).join('')}
            </select>
          </div>
          <div class="form-group">
            <label class="form-label">${t('Zone / Gebiet', 'Zone / Area')}</label>
            <input class="input" name="zone" value="${esc(d.zone)}" placeholder="${t('z.B. Faction Island / Lower Reshanta', 'e.g. Faction Island / Lower Reshanta')}" />
          </div>
        </div>

        <div class="grid-3">
          <div class="form-group">
            <label class="form-label">${t('Zeitplan-Typ', 'Schedule Type')}</label>
            <select class="select" name="scheduleType" data-timer-schedule-type>
              <option value="hourly" ${st === 'hourly' ? 'selected' : ''}>${t('Stündlich (Minute :MM)', 'Hourly (Minute :MM)')}</option>
              <option value="interval_hours" ${st === 'interval_hours' ? 'selected' : ''}>${t('Alle X Stunden / Respawn (UTC)', 'Every X Hours / Respawn (UTC)')}</option>
              <option value="daily_utc" ${st === 'daily_utc' ? 'selected' : ''}>${t('Täglich (UTC Uhrzeit)', 'Daily (UTC Time)')}</option>
              <option value="weekly_utc" ${st === 'weekly_utc' ? 'selected' : ''}>${t('Wöchentlich (Wochentage + UTC)', 'Weekly (Days + UTC)')}</option>
            </select>
          </div>
          <div class="form-group">
            <label class="form-label">${t('Minute (0-59)', 'Minute (0-59)')}</label>
            <input class="input mono" name="minuteOfHour" type="number" min="0" max="59" value="${Number(d.minuteOfHour || 0)}" />
          </div>
          <div class="form-group">
            <label class="form-label">${t('Dauer (Minuten)', 'Duration (Minutes)')}</label>
            <input class="input mono" name="durationMinutes" type="number" min="1" max="360" value="${Number(d.durationMinutes || 20)}" />
          </div>
        </div>

        <div class="grid-3">
          ${st === 'interval_hours' ? `
            <div class="form-group">
              <label class="form-label">${t('Intervall / Respawn (Stunden)', 'Interval / Respawn (Hours)')}</label>
              <input class="input mono" name="intervalHours" type="number" min="1" max="48" value="${Number(d.intervalHours || 4)}" />
            </div>` : ''}
          ${st !== 'hourly' ? `
            <div class="form-group">
              <label class="form-label">${t('Start-Stunde (UTC 0-23)', 'Anchor Hour (UTC 0-23)')}</label>
              <input class="input mono" name="anchorHourUtc" type="number" min="0" max="23" value="${Number(d.anchorHourUtc || 0)}" />
            </div>` : ''}
          <div class="form-group">
            <label class="form-label">${t('Akzentfarbe', 'Accent Color')}</label>
            <input type="color" name="color" value="${esc(d.color || '#818cf8')}" style="width:100%;height:36px;" />
          </div>
        </div>

        ${st === 'weekly_utc' ? `
          <div class="form-group">
            <label class="form-label">${t('Wochentage (UTC)', 'Days of Week (UTC)')}</label>
            <div class="flex-wrap">
              ${dayNames.map((label, idx) => `
                <label class="pill" style="cursor:pointer;">
                  <input type="checkbox" name="daysOfWeek" value="${idx}" ${selectedDays.has(idx) ? 'checked' : ''} />
                  <span>${label}</span>
                </label>`).join('')}
            </div>
          </div>` : ''}

        <div class="form-group">
          <label class="form-label">${t('Notizen / Belohnungen', 'Notes / Rewards')}</label>
          <input class="input" name="notes" value="${esc(d.notes)}" placeholder="${t('z.B. Pantheon-Gear, Amplify Stones & Soulstones', 'e.g. Pantheon Gear, Amplify Stones & Soulstones')}" />
        </div>

        <div class="flex-between flex-wrap">
          <div class="flex gap-md flex-wrap">
            <label class="switch">
              <input type="checkbox" name="alertEnabled" ${d.alertEnabled !== false ? 'checked' : ''} />
              <span class="switch-track"></span>
              <span>🔔 ${t('Sprach-Alert aktiv', 'Voice alert enabled')}</span>
            </label>
            <label class="switch">
              <input type="checkbox" name="favorite" ${d.favorite ? 'checked' : ''} />
              <span class="switch-track"></span>
              <span>★ ${t('Favorit (im In-Game Timer-Overlay)', 'Favorite (In-Game Timers Overlay)')}</span>
            </label>
          </div>
          <div class="flex gap-sm">
            <button type="button" class="btn btn-ghost" data-close-timer-form>${t('Abbrechen', 'Cancel')}</button>
            <button type="submit" class="btn btn-primary btn-cta">💾 ${t('Timer speichern', 'Save Timer')}</button>
          </div>
        </div>
      </form>
    </div>
  `;
}

function matchesEffectiveFaction(item, ctx) {
  const srvCtx = getActiveCharacterServerContext(ctx);
  const effFac = ui.factionFilter === 'auto'
    ? (srvCtx.ownFactionRegion === 'altgard' ? 'asmodian' : (srvCtx.ownFactionRegion === 'verteron' ? 'elyos' : 'all'))
    : ui.factionFilter;

  if (effFac === 'all') return true;
  const reg = detectTimerRegion(item);
  // Shared Events, Abyss World Bosses, and Custom timers ALWAYS show for both factions
  if (reg === 'abyss' || reg === 'other') return true;
  if (effFac === 'asmodian') return reg === 'altgard';
  if (effFac === 'elyos') return reg === 'verteron';
  return true;
}

function getFilteredTimers(ctx, now) {
  const allTimers = Array.isArray(ctx.state?.timers) ? ctx.state.timers : [];
  const timers = allTimers.filter((item) => matchesEffectiveFaction(item, ctx));
  const q = (ui.search || '').trim().toLowerCase();

  const inTab = timers.filter((item) => {
    const norm = normalizeCategory(item.category);
    if (ui.tab === 'events') return norm === 'Events';
    if (ui.tab === 'worldboss') return norm === 'WorldBoss';
    if (ui.tab === 'fieldboss') return norm === 'FieldBoss';
    if (ui.tab === 'favorites') return Boolean(item.favorite);
    return true;
  });

  const inZone = ui.zoneFilter !== 'all' && ui.tab !== 'events'
    ? inTab.filter((item) => detectTimerRegion(item) === ui.zoneFilter)
    : inTab;

  const matched = q
    ? inZone.filter((item) => {
        const hay = `${item.name || ''} ${item.zone || ''} ${item.notes || ''} ${item.category || ''} ${item.mobCode || ''}`.toLowerCase();
        return hay.includes(q);
      })
    : inZone;

  const srvCtx = getActiveCharacterServerContext(ctx);
  const ownFacReg = srvCtx.ownFactionRegion;

  const sorted = matched
    .map((item) => ({ item, occ: computeOcc(ctx, item, now), reg: detectTimerRegion(item) }))
    .sort((a, b) => {
      if (a.occ.isActive !== b.occ.isActive) return a.occ.isActive ? -1 : 1;
      if (Boolean(a.item.favorite) !== Boolean(b.item.favorite)) return a.item.favorite ? -1 : 1;
      // Default-sort active character's own faction field bosses ahead of opposing faction field bosses
      if (ownFacReg && ui.zoneFilter === 'all') {
        const aIsFb = normalizeCategory(a.item.category) === 'FieldBoss';
        const bIsFb = normalizeCategory(b.item.category) === 'FieldBoss';
        if (ui.tab === 'fieldboss' || (aIsFb && bIsFb)) {
          const aOwn = a.reg === ownFacReg ? 0 : 1;
          const bOwn = b.reg === ownFacReg ? 0 : 1;
          if (aOwn !== bOwn) return aOwn - bOwn;
        }
      }
      return a.occ.secondsRemaining - b.occ.secondsRemaining;
    });

  return { timers, inTab, inTabCount: inTab.length, filtered: sorted };
}

function renderTimerCardsHtml(ctx, filtered, lang) {
  const t = getT(ctx);
  if (filtered.length === 0) {
    const hasSearch = Boolean((ui.search || '').trim());
    return `
      <div class="empty-state">
        <div style="font-weight:700;margin-bottom:4px;">
          ${hasSearch
            ? t('Keine passenden Bosse oder Events gefunden', 'No matching bosses or events found')
            : ui.tab === 'favorites'
              ? t('Noch keine Favoriten markiert', 'No favorite timers starred yet')
              : t('Keine Timer in dieser Kategorie', 'No timers in this category')}
        </div>
        <div class="muted" style="font-size:0.82rem;">
          ${hasSearch
            ? t('Versuche einen anderen Bossnamen oder eine andere Zone, oder leere das Suchfeld.', 'Try another boss name or zone, or clear the search filter.')
            : ui.tab === 'favorites'
              ? t('Klicke den Stern (☆) bei beliebigen Bossen oder Events, um sie im In-Game Timer-Overlay anzupinnen.', 'Click the star (☆) on any boss or event to pin it to your In-Game Timers Overlay.')
              : t('Klicke oben auf „+ Neuer Timer“, um einen eigenen Zeitplan anzulegen.', 'Click "+ New Timer" above to create a custom schedule.')}
        </div>
      </div>
    `;
  }

  return `
    <div class="grid-2">
      ${filtered.map(({ item, occ }) => {
        const normCat = normalizeCategory(item.category);
        const color = item.color || defaultCategoryColor(normCat);
        const liveGlow = occ.isActive
          ? `box-shadow:0 0 18px ${color}40;border-color:${color};`
          : `border-left:3px solid ${color};`;
        const pct = Math.max(0, Math.min(100, Number(occ.progressPercent || 0)));
        const nextStr = occ.isActive
          ? `${t('Endet', 'Ends')} ${formatLocalTime(occ.endsAt, lang)}`
          : `${t('Nächster Spawn', 'Next')}: ${formatLocalTime(occ.nextAt, lang)}`;
        const schedBadge = formatScheduleBadge(item, lang, t);
        const canKillSync = isKillSyncSupported(item);
        const region = detectTimerRegion(item);
        const srvCtx = getActiveCharacterServerContext(ctx);
        const isOwnFactionBoss = Boolean(
          normCat === 'FieldBoss' &&
          srvCtx.ownFactionRegion &&
          region === srvCtx.ownFactionRegion
        );
        const syncedTimeStr = occ.isKillSynced && occ.killedAtMs
          ? formatLocalTime(new Date(occ.killedAtMs), lang)
          : '';
        const sourceBadge = occ.spawnSource === 'live-server'
          ? `<span class="badge badge-live" style="font-size:0.65rem;" title="${t(`Live Server-Respawn für ${item.serverName || srvCtx.serverName || 'deinen Server'}`, `Live server respawn synced for ${item.serverName || srvCtx.serverName || 'your server'}`)}">🟢 ${t('Live Server', 'Live Server')}${item.serverName ? ` · ${esc(item.serverName)}` : ''}</span>`
          : occ.spawnSource === 'npcap-kill'
            ? `<span class="badge badge-live" style="font-size:0.65rem;" title="${t(`Live per Npcap erkannt${syncedTimeStr ? ` um ${syncedTimeStr}` : ''} — Respawn synchronisiert`, `Detected live via Npcap${syncedTimeStr ? ` at ${syncedTimeStr}` : ''} — respawn synced`)}">☠ ${t('Live Npcap', 'Live Npcap')}${syncedTimeStr ? ` · ${esc(syncedTimeStr)}` : ''}</span>`
            : occ.spawnSource === 'manual'
              ? `<span class="badge" style="background:rgba(34,197,94,0.14);color:#4ade80;border:1px solid rgba(34,197,94,0.4);font-size:0.65rem;" title="${t(`Manuell als besiegt markiert${syncedTimeStr ? ` um ${syncedTimeStr}` : ''}`, `Marked killed manually${syncedTimeStr ? ` at ${syncedTimeStr}` : ''}`)}">☠ ${t('Jetzt besiegt', 'Killed Now')}${syncedTimeStr ? ` · ${esc(syncedTimeStr)}` : ''}</span>`
              : `<span class="badge" style="background:rgba(148,163,184,0.11);color:#94a3b8;border:1px solid rgba(148,163,184,0.28);font-size:0.63rem;">🕒 ${t('Zeitplan', 'Schedule')}</span>`;
        const ownFactionStyle = isOwnFactionBoss && !occ.isActive
          ? `box-shadow:inset 0 0 0 1px ${region === 'altgard' ? 'rgba(167,139,250,0.3)' : 'rgba(251,191,36,0.28)'};`
          : '';

        return `
          <div class="card ${occ.isActive ? 'timer-live' : ''}" data-timer-id="${esc(item.id)}" style="${liveGlow}${ownFactionStyle}padding:12px 14px;">
            <div style="display:flex;align-items:flex-start;justify-content:space-between;gap:10px;margin-bottom:6px;">
              <div style="min-width:0;">
                <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;margin-bottom:3px;">
                  <strong style="font-size:0.95rem;">${esc(item.name)}</strong>
                  <span data-timer-status>
                    ${occ.isActive
                      ? `<span class="badge badge-live live-pulse" style="font-size:0.7rem;">● ${t('JETZT LIVE', 'LIVE NOW')}</span>`
                      : `<span class="pill" style="font-size:0.68rem;border-color:${color}55;color:${color};">${esc(categoryLabel(normCat, t))}</span>`}
                  </span>
                  ${(normCat === 'FieldBoss' || normCat === 'WorldBoss') ? regionBadgeHtml(region, t) : ''}
                  ${isOwnFactionBoss ? `<span class="badge" style="background:rgba(var(--accent-rgb),0.16);color:#c7d2fe;border:1px solid rgba(var(--accent-rgb),0.45);font-size:0.62rem;padding:1px 6px;">★ ${t('Deine Fraktion', 'Your Faction')}</span>` : ''}
                  ${item.favorite ? `<span class="badge" style="background:rgba(245,158,11,0.14);color:#fbbf24;border:1px solid rgba(245,158,11,0.4);font-size:0.65rem;">★ ${t('Overlay', 'Overlay')}</span>` : ''}
                  ${sourceBadge}
                </div>
                <div class="muted" style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;font-size:0.77rem;">
                  ${item.zone ? `<span>📍 ${esc(item.zone)}</span>` : ''}
                  ${schedBadge ? `<span class="mono" style="opacity:0.85;">⏱ ${esc(schedBadge)}</span>` : ''}
                  ${Number(item.mobCode) > 0 ? `<span class="mono" style="opacity:0.65;font-size:0.7rem;" title="${t('Mit Aion 2 Npcap Boss-Kill-Erkennung (0x8D04) verknüpft', 'Bound to live Aion 2 Npcap boss death detection (0x8D04)')}">#${Number(item.mobCode)}</span>` : ''}
                  <span data-timer-next>${esc(nextStr)}</span>
                </div>
              </div>
              <div style="text-align:right;flex-shrink:0;">
                <div data-timer-countdown class="mono" style="font-size:1.12rem;font-weight:800;color:${occ.isActive ? '#4ade80' : color};">
                  ${esc(occ.formattedCountdown)}
                </div>
                <div class="text-muted" style="font-size:0.7rem;">${occ.isActive ? t('verbleibend', 'remaining') : `${item.durationMinutes || 20}m`}</div>
              </div>
            </div>

            <div class="progress-bar" style="height:5px;margin:7px 0;">
              <div class="progress-fill" data-timer-progress style="width:${pct.toFixed(1)}%;background:${occ.isActive ? '#22c55e' : color};transition:width 0.5s linear;"></div>
            </div>

            <div class="flex-between flex-wrap" style="margin-top:6px;gap:6px;">
              <span class="text-muted" style="font-size:0.75rem;flex:1;min-width:140px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;" title="${esc(item.notes)}">${esc(item.notes || '')}</span>
              <div class="flex" style="gap:3px;flex-shrink:0;align-items:center;">
                ${canKillSync ? `
                  <button type="button" class="btn btn-xs" data-timer-mark-killed="${esc(item.id)}" style="border-color:${color}66;color:#f8fafc;" title="${t('Boss gerade besiegt — Respawn-Countdown ab jetzt neu starten', 'Mark boss killed now — reset respawn countdown from this moment')}">
                    ☠ ${t('Jetzt besiegt', 'Killed Now')}
                  </button>
                  ${occ.isKillSynced ? `<button type="button" class="btn btn-ghost btn-xs" data-timer-reset-kill="${esc(item.id)}" title="${t('Manuellen Respawn-Sync zurücksetzen', 'Clear manual respawn sync')}">↺</button>` : ''}
                ` : ''}
                <button type="button" class="btn btn-ghost btn-xs" data-timer-speak="${esc(item.id)}" title="${t('Sprach-Ansage testen', 'Preview Voice Alert')}">🔊</button>
                <button type="button" class="btn btn-ghost btn-xs" data-timer-toggle-alert="${esc(item.id)}" style="opacity:${item.alertEnabled ? '1' : '0.4'};" title="${item.alertEnabled ? t('Sprach-Alert deaktivieren', 'Disable Voice Alert') : t('Sprach-Alert aktivieren', 'Enable Voice Alert')}">${item.alertEnabled ? '🔔' : '🔕'}</button>
                <button type="button" class="btn btn-ghost btn-xs" data-timer-toggle-fav="${esc(item.id)}" style="color:${item.favorite ? '#f59e0b' : 'inherit'};" title="${t('Im In-Game Timer-Overlay anpinnen (Favorit)', 'Pin to In-Game Timers Overlay (Favorite)')}">${item.favorite ? '★' : '☆'}</button>
                <button type="button" class="btn btn-ghost btn-xs" data-timer-edit="${esc(item.id)}" title="${t('Bearbeiten', 'Edit')}">✎</button>
                <button type="button" class="btn btn-ghost btn-xs" data-timer-delete="${esc(item.id)}" style="color:#fda4af;" title="${t('Löschen', 'Delete')}">✕</button>
              </div>
            </div>
          </div>`;
      }).join('')}
    </div>
  `;
}

function draw(container, ctx) {
  const t = getT(ctx);
  const lang = ctx.state?.settings?.language === 'en' ? 'en' : 'de';
  const now = new Date();
  const { timers, inTab, inTabCount, filtered } = getFilteredTimers(ctx, now);

  const eventsCount = timers.filter((x) => normalizeCategory(x.category) === 'Events').length;
  const worldBossCount = timers.filter((x) => normalizeCategory(x.category) === 'WorldBoss').length;
  const fieldBossCount = timers.filter((x) => normalizeCategory(x.category) === 'FieldBoss').length;
  const favCount = timers.filter((x) => Boolean(x.favorite)).length;

  container.innerHTML = `
    <div data-timers-root>
      <div class="view-header">
        <div>
          <h1 class="view-title">⏳ ${t('Boss- & Event-Timer', 'Boss & Event Timers')}</h1>
          <p class="view-subtitle">${t('Alle 56 Aion 2 Abyss- & Fieldbosse (Verteron / Altgard / Abyss) + World-Events mit Live-Npcap-Respawn-Sync, Favoriten-Overlay (★) & Neural-Sprachansage.', 'All 56 Aion 2 Abyss & Field Bosses (Verteron / Altgard / Abyss) + World Events with live Npcap respawn sync, Favorites Overlay (★) & neural voice alerts.')}</p>
        </div>
        <div class="tabs">
          <button type="button" class="tab-btn ${ui.tab === 'all' ? 'active' : ''}" data-timer-tab="all">
            ${t('Alle', 'All')} (${timers.length})
          </button>
          <button type="button" class="tab-btn ${ui.tab === 'events' ? 'active' : ''}" data-timer-tab="events">
            🌐 ${t('Events', 'Events')} (${eventsCount})
          </button>
          <button type="button" class="tab-btn ${ui.tab === 'worldboss' ? 'active' : ''}" data-timer-tab="worldboss">
            👑 ${t('World & Abyss Bosse', 'World & Abyss Bosses')} (${worldBossCount})
          </button>
          <button type="button" class="tab-btn ${ui.tab === 'fieldboss' ? 'active' : ''}" data-timer-tab="fieldboss">
            👹 ${t('Fieldbosse', 'Field Bosses')} (${fieldBossCount})
          </button>
          <button type="button" class="tab-btn ${ui.tab === 'favorites' ? 'active' : ''}" data-timer-tab="favorites">
            ★ ${t('Favoriten', 'Favorites')} (${favCount})
          </button>
        </div>
      </div>

      ${renderActiveServerSyncBar(ctx, timers, now)}
      ${renderVoiceControlBar(ctx)}
      ${renderOverlayPopupControlBar(ctx)}
      ${renderTimerModalHtml(ctx)}
      ${renderZoneSubFilterBar(ctx, inTab)}
      ${renderSearchFilterBar(ctx, filtered.length, inTabCount)}

      <div data-timers-grid>
        ${renderTimerCardsHtml(ctx, filtered, lang)}
      </div>
    </div>
  `;

  wireEvents(container, ctx);
}

function rerenderGridOnly(container, ctx) {
  const grid = container.querySelector('[data-timers-grid]');
  if (!grid) {
    draw(container, ctx);
    return;
  }
  const t = getT(ctx);
  const lang = ctx.state?.settings?.language === 'en' ? 'en' : 'de';
  const { inTabCount, filtered } = getFilteredTimers(ctx, new Date());

  grid.innerHTML = renderTimerCardsHtml(ctx, filtered, lang);

  const countEl = container.querySelector('[data-timer-match-count]');
  if (countEl) {
    const query = (ui.search || '').trim();
    countEl.textContent = (query || ui.zoneFilter !== 'all')
      ? t(`${filtered.length} von ${inTabCount} Treffern`, `${filtered.length} of ${inTabCount} matches`)
      : t(`${inTabCount} Einträge in dieser Ansicht`, `${inTabCount} entries in this tab`);
  }

  wireCardActions(container, ctx);
}

async function syncTimersState(ctx) {
  const playNcLang = ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE';
  const srvCtx = getActiveCharacterServerContext(ctx);
  const list = ctx.api?.getTimers
    ? await ctx.api.getTimers(playNcLang, srvCtx.region, srvCtx.serverId || '')
    : await fetch(`/api/timers?${new URLSearchParams({
        lang: playNcLang,
        region: srvCtx.region,
        ...(srvCtx.serverId ? { serverId: String(srvCtx.serverId) } : {})
      }).toString()}`).then((r) => r.json());
  if (ctx.state) ctx.state.timers = Array.isArray(list) ? list : [];
  ui.lastSyncedKey = `${playNcLang}:${srvCtx.region}:${srvCtx.serverId}`;
  return ctx.state?.timers || [];
}

async function handleSyncLiveTimers(container, ctx) {
  const t = getT(ctx);
  if (ui.syncingLive) return;
  const srvCtx = getActiveCharacterServerContext(ctx);
  ui.syncingLive = true;
  draw(container, ctx);
  try {
    if (ctx.api?.syncLiveTimers) {
      await ctx.api.syncLiveTimers(srvCtx.region);
    } else {
      await fetch(`/api/timers/sync-live?region=${encodeURIComponent(srvCtx.region)}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ region: srvCtx.region })
      });
    }
    const list = await syncTimersState(ctx);
    const nowMs = Date.now();
    const liveCount = list.filter((tm) => {
      const ms = parseIsoMs(tm?.nextSpawnUtc);
      return ms !== null && ms > nowMs - 20 * 60_000;
    }).length;
    ctx.notify?.(
      t(
        `🔄 Live-Timer für ${srvCtx.serverName || srvCtx.region.toUpperCase()} synchronisiert (${liveCount} Live-Bosse).`,
        `🔄 Synced live timers for ${srvCtx.serverName || srvCtx.region.toUpperCase()} (${liveCount} live bosses).`
      ),
      'success',
      3200
    );
  } catch (err) {
    ctx.notify?.(err?.message || t('Live-Sync fehlgeschlagen.', 'Live timer sync failed.'), 'warn');
  } finally {
    ui.syncingLive = false;
    if (container.querySelector('[data-timers-root]')) draw(container, ctx);
  }
}

function wireCardActions(container, ctx) {
  const t = getT(ctx);
  const lang = ctx.state?.settings?.language === 'en' ? 'en' : 'de';

  container.querySelectorAll('[data-timer-mark-killed]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-timer-mark-killed');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;

      const nowMs = Date.now();
      const intervalH = Math.max(1, Number(item.intervalHours) || 4);
      const entry = setKillSyncEntry(item.id, nowMs, intervalH, 'manual');

      // Sync anchor + lastKilledUtc to backend so Dashboard & Native Overlay also reflect the new respawn cycle
      // Subtract (durationMinutes + 1) so other consumers using computeNextOccurrence immediately exit "LIVE" state
      const durationMin = Math.max(1, Number(item.durationMinutes) || 20);
      const anchorDate = new Date(nowMs - (durationMin + 1) * 60_000);
      const payload = {
        ...item,
        scheduleType: 'interval_hours',
        intervalHours: intervalH,
        anchorHourUtc: anchorDate.getUTCHours(),
        minuteOfHour: anchorDate.getUTCMinutes(),
        lastKilledUtc: new Date(nowMs).toISOString()
      };

      try {
        await ctx.api.updateTimer(id, payload);
        await syncTimersState(ctx);
      } catch {
        // Local kill-sync remains active even if server write fails transiently
      }

      const respawnStr = formatLocalTime(new Date(entry.respawnAtMs), lang);
      ctx.notify?.(
        t(
          `☠ ${item.name} als besiegt markiert! Nächster Respawn: ${respawnStr} (${intervalH} Std.).`,
          `☠ ${item.name} marked killed! Next respawn synced for ${respawnStr} (${intervalH}h).`
        ),
        'success',
        3400
      );
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-reset-kill]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-timer-reset-kill');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      clearKillSyncEntry(id);
      if (item && item.lastKilledUtc) {
        try {
          await ctx.api.updateTimer(id, { ...item, lastKilledUtc: '' });
          await syncTimersState(ctx);
        } catch {
          // Clear locally even if server update fails transiently
          item.lastKilledUtc = '';
        }
      }
      ctx.notify?.(
        t(
          `↺ Respawn-Sync für ${item?.name || 'Boss'} zurückgesetzt.`,
          `↺ Cleared respawn sync for ${item?.name || 'boss'}.`
        ),
        'info',
        2400
      );
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-speak]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-timer-speak');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;
      const vol = getEffectiveVoiceVolume(ctx.state?.settings?.voiceVolume);
      if (vol <= 0.001) {
        ctx.notify?.(t('🔇 Sprach-Lautstärke steht auf 0% (Stumm).', '🔇 Voice volume is muted (0%).'), 'warn', 2600);
        return;
      }
      const leadMin = Math.max(1, Number(ctx.state?.settings?.alertLeadMinutes) || 5);
      const msg = t(`${item.name} startet in ${leadMin} Minuten.`, `${item.name} starts in ${leadMin} minutes.`);
      ctx.notify?.(`🔊 ${Math.round(vol * 100)}% · ${msg}`, 'info', 2600);
      await speakNaturalAlert(ctx, msg, { force: true });
    };
  });

  container.querySelectorAll('[data-timer-toggle-alert]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-timer-toggle-alert');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;
      try {
        await ctx.api.updateTimer(id, { ...item, alertEnabled: !item.alertEnabled });
        await syncTimersState(ctx);
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Aktualisierung fehlgeschlagen.', 'Update failed.'), 'error');
      }
    };
  });

  container.querySelectorAll('[data-timer-toggle-fav]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-timer-toggle-fav');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;
      const nextFav = !item.favorite;
      try {
        await ctx.api.updateTimer(id, { ...item, favorite: nextFav });
        await syncTimersState(ctx);
        ctx.notify?.(
          nextFav
            ? t(`★ ${item.name} im In-Game Timer-Overlay angepinnt.`, `★ ${item.name} pinned to the In-Game Timers Overlay.`)
            : t(`${item.name} aus Timer-Overlay entfernt.`, `${item.name} unpinned from the Timers Overlay.`),
          'info',
          2200
        );
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Aktualisierung fehlgeschlagen.', 'Update failed.'), 'error');
      }
    };
  });

  container.querySelectorAll('[data-timer-edit]').forEach((btn) => {
    btn.onclick = () => {
      const id = btn.getAttribute('data-timer-edit');
      const item = (ctx.state?.timers || []).find((x) => x.id === id);
      if (!item) return;
      ui.editingTimerId = item.id;
      ui.timerDraft = { ...defaultTimerDraft(), ...item, category: normalizeCategory(item.category) };
      ui.timerModalOpen = true;
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-delete]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-timer-delete');
      try {
        await ctx.api.deleteTimer(id);
        clearKillSyncEntry(id);
        await syncTimersState(ctx);
        ctx.notify?.(t('Timer gelöscht.', 'Timer deleted.'), 'info');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Löschen fehlgeschlagen.', 'Delete failed.'), 'error');
      }
    };
  });
}

function wireEvents(container, ctx) {
  const t = getT(ctx);

  container.querySelector('[data-sync-live-timers]')?.addEventListener('click', () => {
    handleSyncLiveTimers(container, ctx);
  });

  container.querySelectorAll('[data-timer-tab]').forEach((btn) => {
    btn.onclick = () => {
      const nextTab = btn.getAttribute('data-timer-tab') || 'all';
      ui.tab = nextTab;
      if (nextTab === 'events' || (nextTab === 'fieldboss' && ui.zoneFilter === 'abyss') || (nextTab === 'worldboss' && (ui.zoneFilter === 'verteron' || ui.zoneFilter === 'altgard'))) {
        ui.zoneFilter = 'all';
      }
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-faction-filter]').forEach((btn) => {
    btn.onclick = () => {
      ui.factionFilter = btn.getAttribute('data-timer-faction-filter') || 'auto';
      ui.zoneFilter = 'all';
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-timer-zone-filter]').forEach((btn) => {
    btn.onclick = () => {
      ui.zoneFilter = btn.getAttribute('data-timer-zone-filter') || 'all';
      draw(container, ctx);
    };
  });

  const searchInput = container.querySelector('[data-timer-search]');
  if (searchInput) {
    searchInput.addEventListener('input', (e) => {
      const hadClear = Boolean(ui.search);
      ui.search = String(e.target.value || '');
      const hasClear = Boolean(ui.search);
      if (hadClear !== hasClear) {
        const pos = e.target.selectionStart ?? ui.search.length;
        draw(container, ctx);
        const nextInput = container.querySelector('[data-timer-search]');
        if (nextInput) {
          nextInput.focus();
          try { nextInput.setSelectionRange(pos, pos); } catch {}
        }
      } else {
        rerenderGridOnly(container, ctx);
      }
    });
  }

  container.querySelector('[data-clear-timer-search]')?.addEventListener('click', () => {
    ui.search = '';
    draw(container, ctx);
    container.querySelector('[data-timer-search]')?.focus();
  });

  container.querySelector('[data-voice-toggle]')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.voiceAlertsEnabled = Boolean(e.target.checked);
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
    ctx.notify?.(
      next.voiceAlertsEnabled
        ? t('Natürliche Sprach-Alerts aktiviert.', 'Natural voice alerts enabled.')
        : t('Sprach-Alerts deaktiviert.', 'Voice alerts disabled.'),
      'info',
      2200
    );
  });

  container.querySelector('[data-sound-toggle]')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.soundAlertsEnabled = Boolean(e.target.checked);
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
  });

  container.querySelector('[data-lead-min]')?.addEventListener('change', async (e) => {
    const next = structuredClone(ctx.state.settings);
    next.alertLeadMinutes = Math.max(1, parseInt(e.target.value, 10) || 5);
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
  });

  // Overlay Spawn Popup settings (persisted cleanly via PUT /api/overlay/settings)
  const persistOverlayPopupPatch = async (patch) => {
    const next = structuredClone(ctx.state.settings);
    if (!next.overlay) next.overlay = {};
    Object.assign(next.overlay, patch);
    ctx.state.settings = next;
    try {
      const res = ctx.api?.saveOverlaySettings
        ? await ctx.api.saveOverlaySettings(patch)
        : null;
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
  };

  container.querySelectorAll('[data-timer-popup-bool]').forEach((chk) => {
    chk.addEventListener('change', async () => {
      const key = chk.getAttribute('data-timer-popup-bool');
      if (!key) return;
      await persistOverlayPopupPatch({ [key]: Boolean(chk.checked) });
      if (key === 'timerPopupEnabled') {
        draw(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-timer-popup-num]').forEach((sel) => {
    sel.addEventListener('change', async () => {
      const key = sel.getAttribute('data-timer-popup-num');
      if (!key) return;
      const val = Math.max(1, parseInt(sel.value, 10) || (key === 'timerPopupLeadSeconds' ? 180 : 45));
      await persistOverlayPopupPatch({ [key]: val });
    });
  });

  container.querySelector('[data-test-timer-popup]')?.addEventListener('click', async () => {
    if (ui.testingPopup) return;
    ui.testingPopup = true;
    draw(container, ctx);
    const category = ui.tab === 'worldboss'
      ? 'world-boss'
      : ui.tab === 'events'
        ? 'event'
        : 'field-boss';
    try {
      const res = ctx.api?.testTimerPopup
        ? await ctx.api.testTimerPopup({ category })
        : await fetch('/api/timers/test-popup', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ category })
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
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    }
  });

  // Inline TTS Voice Volume slider (0% - 100%)
  const volSlider = container.querySelector('[data-timers-voice-volume]');
  const syncInlineVolUi = (pct) => {
    const clampedPct = Math.max(0, Math.min(100, Math.round(Number(pct) || 0)));
    const icon = clampedPct === 0 ? '🔇' : clampedPct < 50 ? '🔉' : '🔊';
    const icEl = container.querySelector('[data-timers-voice-icon]');
    const pctEl = container.querySelector('[data-timers-voice-pct]');
    if (icEl) icEl.textContent = icon;
    if (pctEl) {
      pctEl.textContent = `${clampedPct}%`;
      pctEl.style.color = clampedPct === 0 ? '#f87171' : 'var(--text-primary)';
    }
    if (volSlider && Number(volSlider.value) !== clampedPct) {
      volSlider.value = String(clampedPct);
    }
  };
  if (volSlider) {
    volSlider.addEventListener('input', () => {
      const pct = Math.max(0, Math.min(100, Number(volSlider.value) || 0));
      if (pct > 0) ui.lastNonZeroVolPct = pct;
      setLiveVoiceVolume(pct / 100);
      syncInlineVolUi(pct);
    });
    volSlider.addEventListener('change', async () => {
      const pct = Math.max(0, Math.min(100, Number(volSlider.value) || 0));
      const next = structuredClone(ctx.state.settings);
      next.voiceVolume = Math.round(pct) / 100;
      setLiveVoiceVolume(next.voiceVolume);
      await ctx.saveSettings?.(next, { silent: true, rerender: false });
    });
  }

  container.querySelector('[data-timers-voice-mute]')?.addEventListener('click', async () => {
    const curPct = Math.round(getEffectiveVoiceVolume(ctx.state?.settings?.voiceVolume) * 100);
    const targetPct = curPct > 0 ? 0 : (ui.lastNonZeroVolPct || 85);
    if (curPct > 0) ui.lastNonZeroVolPct = curPct;
    const next = structuredClone(ctx.state.settings);
    next.voiceVolume = targetPct / 100;
    setLiveVoiceVolume(next.voiceVolume);
    syncInlineVolUi(targetPct);
    await ctx.saveSettings?.(next, { silent: true, rerender: false });
  });

  container.querySelector('[data-test-voice]')?.addEventListener('click', async () => {
    if (ui.testingVoice || ui.testingQueue) return;
    const vol = getEffectiveVoiceVolume(ctx.state?.settings?.voiceVolume);
    if (vol <= 0.001) {
      ctx.notify?.(t('🔇 Sprach-Lautstärke steht auf 0% (Stumm).', '🔇 Voice volume is muted (0%).'), 'warn', 2600);
      return;
    }
    const leadMin = Math.max(1, Number(ctx.state?.settings?.alertLeadMinutes) || 5);
    const msg = t(`Watcher Kaira startet in ${leadMin} Minuten.`, `Watcher Kaira starts in ${leadMin} minutes.`);
    ui.testingVoice = true;
    draw(container, ctx);
    try {
      if (ctx.state?.settings?.soundAlertsEnabled) playAlertChime(vol);
      ctx.notify?.(`🔊 ${Math.round(vol * 100)}% · ${msg}`, 'info', 3000);
      await speakNaturalAlert(ctx, msg, { force: true });
    } finally {
      ui.testingVoice = false;
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    }
  });

  container.querySelector('[data-test-voice-queue]')?.addEventListener('click', async () => {
    if (ui.testingVoice || ui.testingQueue) return;
    const vol = getEffectiveVoiceVolume(ctx.state?.settings?.voiceVolume);
    if (vol <= 0.001) {
      ctx.notify?.(t('🔇 Sprach-Lautstärke steht auf 0% (Stumm).', '🔇 Voice volume is muted (0%).'), 'warn', 2600);
      return;
    }
    const leadMin = Math.max(1, Number(ctx.state?.settings?.alertLeadMinutes) || 5);
    const msg1 = t(`Alert 1: Shugo Festival startet in ${leadMin} Minuten.`, `Alert 1: Shugo Festival starts in ${leadMin} minutes.`);
    const msg2 = t('Alert 2: Guardian Lord Nahma ist jetzt im Abyss aktiv.', 'Alert 2: Guardian Lord Nahma is now active in the Abyss.');
    ui.testingQueue = true;
    draw(container, ctx);
    try {
      if (ctx.state?.settings?.soundAlertsEnabled) playAlertChime(vol);
      ctx.notify?.(
        t('📋 2 Alerts gleichzeitig eingereiht — spielen strikt nacheinander ab!', '📋 Queued 2 simultaneous alerts — playing strictly sequentially!'),
        'info',
        4200
      );
      const p1 = speakNaturalAlert(ctx, msg1, { force: true });
      const p2 = speakNaturalAlert(ctx, msg2, { force: true });
      await Promise.all([p1, p2]);
    } finally {
      ui.testingQueue = false;
      if (container.querySelector('[data-timers-root]')) draw(container, ctx);
    }
  });

  container.querySelector('[data-open-new-timer]')?.addEventListener('click', () => {
    ui.editingTimerId = null;
    ui.timerDraft = defaultTimerDraft();
    ui.timerModalOpen = true;
    draw(container, ctx);
  });

  container.querySelectorAll('[data-close-timer-form]').forEach((btn) => {
    btn.onclick = () => {
      ui.timerModalOpen = false;
      ui.editingTimerId = null;
      ui.timerDraft = null;
      draw(container, ctx);
    };
  });

  const schedSel = container.querySelector('[data-timer-schedule-type]');
  if (schedSel) {
    schedSel.onchange = (e) => {
      const form = container.querySelector('[data-timer-form]');
      if (form && ui.timerDraft) {
        const fd = new FormData(form);
        ui.timerDraft = {
          ...ui.timerDraft,
          name: String(fd.get('name') || ''),
          category: normalizeCategory(fd.get('category') || 'Events'),
          zone: String(fd.get('zone') || ''),
          scheduleType: e.target.value,
          minuteOfHour: parseInt(String(fd.get('minuteOfHour') || '0'), 10) || 0,
          intervalHours: parseInt(String(fd.get('intervalHours') || ui.timerDraft.intervalHours || '4'), 10) || 4,
          anchorHourUtc: parseInt(String(fd.get('anchorHourUtc') || ui.timerDraft.anchorHourUtc || '0'), 10) || 0,
          durationMinutes: parseInt(String(fd.get('durationMinutes') || '20'), 10) || 20,
          color: String(fd.get('color') || '#818cf8'),
          notes: String(fd.get('notes') || ''),
          alertEnabled: fd.get('alertEnabled') === 'on',
          favorite: fd.get('favorite') === 'on'
        };
      }
      draw(container, ctx);
    };
  }

  const timerForm = container.querySelector('[data-timer-form]');
  if (timerForm) {
    timerForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(timerForm);
      const days = fd.getAll('daysOfWeek').map((v) => parseInt(String(v), 10)).filter((n) => !Number.isNaN(n));
      const payload = {
        ...(ui.editingTimerId ? { id: ui.editingTimerId } : {}),
        name: String(fd.get('name') || '').trim(),
        category: normalizeCategory(fd.get('category') || 'Events'),
        zone: String(fd.get('zone') || '').trim(),
        scheduleType: String(fd.get('scheduleType') || 'hourly'),
        minuteOfHour: Math.max(0, Math.min(59, parseInt(String(fd.get('minuteOfHour') || '0'), 10) || 0)),
        intervalHours: Math.max(1, Math.min(48, parseInt(String(fd.get('intervalHours') || '4'), 10) || 4)),
        anchorHourUtc: Math.max(0, Math.min(23, parseInt(String(fd.get('anchorHourUtc') || '0'), 10) || 0)),
        daysOfWeek: days.length ? days : [4, 6],
        durationMinutes: Math.max(1, parseInt(String(fd.get('durationMinutes') || '20'), 10) || 20),
        alertEnabled: fd.get('alertEnabled') === 'on',
        favorite: fd.get('favorite') === 'on',
        color: String(fd.get('color') || '#818cf8'),
        notes: String(fd.get('notes') || '').trim()
      };
      if (!payload.name) return;
      try {
        if (ui.editingTimerId) {
          await ctx.api.updateTimer(ui.editingTimerId, payload);
          ctx.notify?.(t('Timer aktualisiert!', 'Timer updated!'), 'success');
        } else {
          await ctx.api.createTimer(payload);
          ctx.notify?.(t('Neuer Timer erstellt!', 'New timer created!'), 'success');
        }
        await syncTimersState(ctx);
        ui.timerModalOpen = false;
        ui.editingTimerId = null;
        ui.timerDraft = null;
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Timer konnte nicht gespeichert werden.', 'Timer save failed.'), 'error');
      }
    };
  }

  wireCardActions(container, ctx);
}

export function renderTimers(container, ctx) {
  draw(container, ctx);
  const playNcLang = ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE';
  const srvCtx = getActiveCharacterServerContext(ctx);
  const key = `${playNcLang}:${srvCtx.region}:${srvCtx.serverId}`;
  if (ui.lastSyncedKey !== key) {
    syncTimersState(ctx)
      .then(() => {
        if (container.querySelector('[data-timers-root]')) draw(container, ctx);
      })
      .catch(() => {});
  }
}

function evaluateTimerAlertsDeduplicated(ctx, timers, now) {
  const s = ctx?.state?.settings;
  if (!s) return;
  const soundOn = Boolean(s.soundAlertsEnabled);
  const voiceOn = Boolean(s.voiceAlertsEnabled);
  if (!soundOn && !voiceOn) return;

  const t = getT(ctx);
  const lang = s.language === 'en' ? 'en' : 'de';
  const leadMin = Math.max(1, Number(s.alertLeadMinutes) || 5);
  const leadSec = leadMin * 60;
  const sharedFired = ctx?.state?.firedAlerts instanceof Set ? ctx.state.firedAlerts : null;

  // Sort deterministically (favorites first, then alphabetical) so simultaneous triggers queue in clean order
  const ordered = [...timers].sort((a, b) => {
    if (Boolean(a.favorite) !== Boolean(b.favorite)) return a.favorite ? -1 : 1;
    return String(a.name || '').localeCompare(String(b.name || ''));
  });

  const dueEvents = [];

  for (const timer of ordered) {
    if (!timer || !timer.alertEnabled || !timer.id) continue;
    const occ = computeOcc(ctx, timer, now);
    if (!(occ?.nextAt instanceof Date) || Number.isNaN(occ.nextAt.getTime())) continue;

    const triggerMs = occ.nextAt.getTime();
    const nextTriggerEpochMinute = Math.floor(triggerMs / 60_000);

    // 1) Lead warning (e.g. 5 minutes before start)
    if (!occ.isActive && occ.secondsRemaining <= leadSec && occ.secondsRemaining > Math.max(0, leadSec - 3)) {
      const minuteKey = `${timer.id}:${nextTriggerEpochMinute}:lead`;
      const appKey = `${timer.id}:lead:${nextTriggerEpochMinute}`;
      if (!firedTimerAlerts.has(minuteKey) && !sharedFired?.has(appKey)) {
        recordFiredAlertKey(minuteKey);
        sharedFired?.add(appKey);
        dueEvents.push({
          kind: 'lead',
          spoken: lang === 'en'
            ? `${timer.name} starts in ${leadMin} minutes.`
            : `Achtung, ${timer.name} startet in ${leadMin} Minuten.`,
          toast: t(
            `⏰ ${timer.name} startet in ${leadMin} Min. (${timer.zone || categoryLabel(timer.category, t)})`,
            `⏰ ${timer.name} starts in ${leadMin} min (${timer.zone || categoryLabel(timer.category, t)})`
          ),
          tone: 'warn'
        });
      }
    }

    // 2) Active now notification (within first 3 seconds of start)
    if (occ.isActive) {
      const elapsedSec = (now.getTime() - triggerMs) / 1000;
      if (elapsedSec >= 0 && elapsedSec <= 3) {
        const minuteKey = `${timer.id}:${nextTriggerEpochMinute}:start`;
        const appKey = `${timer.id}:start:${nextTriggerEpochMinute}`;
        if (!firedTimerAlerts.has(minuteKey) && !sharedFired?.has(appKey)) {
          recordFiredAlertKey(minuteKey);
          sharedFired?.add(appKey);
          dueEvents.push({
            kind: 'start',
            spoken: lang === 'en'
              ? `${timer.name} is now active.`
              : `${timer.name} ist jetzt aktiv.`,
            toast: t(`🔔 ${timer.name} ist jetzt aktiv!`, `🔔 ${timer.name} is now active!`),
            tone: 'success'
          });
        }
      }
    }
  }

  if (dueEvents.length === 0) return;

  // Play at most one volume-scaled chime per tick even if 2+ events trigger in the exact same minute
  if (soundOn) playAlertChime();

  // Push every due alert into the strict FIFO sequential voice queue (never overlapping!)
  for (const ev of dueEvents) {
    if (voiceOn) {
      speakNaturalAlert(ctx, ev.spoken);
    }
    ctx.notify?.(ev.toast, ev.tone, 5800);
  }
}

export function tickTimers(container, ctx) {
  if (!container) return;
  const timers = Array.isArray(ctx?.state?.timers) ? ctx.state.timers : [];
  if (!timers.length) return;
  const lang = ctx?.state?.settings?.language === 'en' ? 'en' : 'de';
  const t = getT(ctx);
  const now = new Date();

  evaluateTimerAlertsDeduplicated(ctx, timers, now);

  const byId = new Map(timers.map((item) => [item.id, item]));
  container.querySelectorAll('[data-timer-id]').forEach((card) => {
    const id = card.getAttribute('data-timer-id');
    const item = byId.get(id);
    if (!item) return;

    const occ = computeOcc(ctx, item, now);
    const normCat = normalizeCategory(item.category);
    const color = item.color || defaultCategoryColor(normCat);

    const cdEl = card.querySelector('[data-timer-countdown]');
    if (cdEl) {
      cdEl.textContent = occ.formattedCountdown;
      cdEl.style.color = occ.isActive ? '#4ade80' : color;
    }

    const nextEl = card.querySelector('[data-timer-next]');
    if (nextEl) {
      nextEl.textContent = occ.isActive
        ? `${t('Endet', 'Ends')} ${formatLocalTime(occ.endsAt, lang)}`
        : `${t('Nächster Spawn', 'Next')}: ${formatLocalTime(occ.nextAt, lang)}`;
    }

    const fillEl = card.querySelector('[data-timer-progress]');
    if (fillEl) {
      const pct = Math.max(0, Math.min(100, Number(occ.progressPercent || 0)));
      fillEl.style.width = `${pct.toFixed(1)}%`;
      fillEl.style.background = occ.isActive ? '#22c55e' : color;
    }

    const statusEl = card.querySelector('[data-timer-status]');
    const wasLive = card.classList.contains('timer-live');
    if (wasLive !== occ.isActive) {
      card.classList.toggle('timer-live', occ.isActive);
      card.style.boxShadow = occ.isActive ? `0 0 18px ${color}40` : '';
      if (statusEl) {
        statusEl.innerHTML = occ.isActive
          ? `<span class="badge badge-live live-pulse" style="font-size:0.7rem;">● ${t('JETZT LIVE', 'LIVE NOW')}</span>`
          : `<span class="pill" style="font-size:0.68rem;border-color:${color}55;color:${color};">${esc(categoryLabel(normCat, t))}</span>`;
      }
    }
  });
}

export function syncTimersVoiceVolume(container, ctx) {
  if (!container) return;
  const pct = Math.max(0, Math.min(100, Math.round(getEffectiveVoiceVolume(ctx?.state?.settings?.voiceVolume) * 100)));
  if (pct > 0) ui.lastNonZeroVolPct = pct;
  const icon = pct === 0 ? '🔇' : pct < 50 ? '🔉' : '🔊';
  const slider = container.querySelector('[data-timers-voice-volume]');
  const icEl = container.querySelector('[data-timers-voice-icon]');
  const pctEl = container.querySelector('[data-timers-voice-pct]');
  if (slider && Number(slider.value) !== pct) slider.value = String(pct);
  if (icEl) icEl.textContent = icon;
  if (pctEl) {
    pctEl.textContent = `${pct}%`;
    pctEl.style.color = pct === 0 ? '#f87171' : 'var(--text-primary)';
  }
}
