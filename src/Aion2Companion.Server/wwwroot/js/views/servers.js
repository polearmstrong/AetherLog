// AetherLog v6 — Dedicated Server Status, Live In-Game/TCP Regional Ping & Any-vs-Any Abyss Matchups View
// Supports Cross-Faction (Elyos ⚔ Asmodian) AND Same-Faction (Asmodian ⚔ Asmodian / Elyos ⚔ Elyos) Abyss rotations,
// Live In-Game Packet (0x400A) / Npcap (0x3645) / Custom / Default Rotation source badges, In-Game vs TCP Ping indicator,
// 1-click inline editor, Reset Pairings, and 100% EN/DE.

import { renderSignalBars } from '../state.js';

const REGIONS = [
  { id: 'eu', short: 'EU', labelDe: 'Europa', labelEn: 'Europe' },
  { id: 'nae', short: 'NAE', labelDe: 'NA Ost', labelEn: 'NA East' },
  { id: 'naw', short: 'NAW', labelDe: 'NA West', labelEn: 'NA West' },
  { id: 'la', short: 'SA', labelDe: 'Südamerika', labelEn: 'South America' },
  { id: 'as', short: 'Asia', labelDe: 'Asien', labelEn: 'Asia' },
  { id: 'kr', short: 'KR', labelDe: 'Korea', labelEn: 'Korea' },
  { id: 'tw', short: 'TW', labelDe: 'Taiwan', labelEn: 'Taiwan' }
];

const ui = {
  initialized: false,
  lastLangRev: -1,
  region: 'eu',
  query: '',
  factionFilter: 'all',
  statusFilter: 'all',
  servers: [],
  pairingEntries: [],
  pairingMeta: new Map(),
  riftByServer: new Map(),
  livePing: null,
  pingSamplesByRegion: new Map(),
  pingLoading: false,
  loading: false,
  savingPair: false,
  resettingPairings: false,
  error: null,
  lastUpdated: null,
  editingServerA: null,
  editingHero: false
};

function esc(val) {
  return String(val ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function fixServerSpelling(name) {
  return String(name || '').replace(/tahavatha/gi, 'Tahabata');
}

function normalizeServerList(list) {
  return (Array.isArray(list) ? list : []).map((s) => ({
    ...s,
    name: fixServerSpelling(s.name),
    pairedWith: fixServerSpelling(s.pairedWith),
    riftPairedWith: fixServerSpelling(s.riftPairedWith || s.riftOpponentName || '')
  }));
}

function normalizeRegion(reg) {
  const r = String(reg || 'eu').toLowerCase().trim();
  if (r === 'naev') return 'nae';
  if (r === 'sa') return 'la';
  if (r === 'asia') return 'as';
  return REGIONS.some((x) => x.id === r) ? r : 'eu';
}

function pairLookupKey(a, b) {
  const x = fixServerSpelling(a).trim().toLowerCase();
  const y = fixServerSpelling(b).trim().toLowerCase();
  if (!x || !y) return '';
  return x < y ? `${x}|${y}` : `${y}|${x}`;
}

function parsePairingMetadata(raw) {
  const entries = [];
  const meta = new Map();
  const riftByServer = new Map();

  const register = (serverA, serverB, source = 'rotation-default', updatedAtUtc = '', factionA = '', factionB = '', riftOpponentName = '', riftOpponentB = '') => {
    const a = fixServerSpelling(serverA).trim();
    const b = fixServerSpelling(serverB).trim();
    if (!a || !b || a.toLowerCase() === b.toLowerCase()) return;
    const riftA = fixServerSpelling(riftOpponentName).trim();
    const riftB = fixServerSpelling(riftOpponentB).trim();
    const entry = {
      serverA: a,
      factionA: factionA || '',
      serverB: b,
      factionB: factionB || '',
      riftOpponentA: riftA || '',
      riftOpponentB: riftB || '',
      riftOpponentName: riftA || riftB || '',
      source: String(source || 'rotation-default').trim().toLowerCase(),
      updatedAtUtc: updatedAtUtc || ''
    };
    entries.push(entry);
    const pKey = pairLookupKey(a, b);
    if (pKey) meta.set(`pair:${pKey}`, entry);
    meta.set(`srv:${a.toLowerCase()}`, entry);
    meta.set(`srv:${b.toLowerCase()}`, entry);
    if (riftA) {
      riftByServer.set(a.toLowerCase(), riftA);
      if (!riftByServer.has(riftA.toLowerCase())) riftByServer.set(riftA.toLowerCase(), a);
    }
    if (riftB) {
      riftByServer.set(b.toLowerCase(), riftB);
      if (!riftByServer.has(riftB.toLowerCase())) riftByServer.set(riftB.toLowerCase(), b);
    }
  };

  if (Array.isArray(raw)) {
    for (const item of raw) {
      if (!item || typeof item !== 'object') continue;
      register(
        item.serverA || item.elyosServer || item.left,
        item.serverB || item.asmodianServer || item.right,
        item.source || 'rotation-default',
        item.updatedAtUtc || '',
        item.factionA || '',
        item.factionB || '',
        item.riftOpponentA || item.riftOpponentName || item.riftOpponent || item.riftPartner || '',
        item.riftOpponentB || item.riftOpponentNameB || ''
      );
    }
  } else if (raw && typeof raw === 'object') {
    const list = Array.isArray(raw.pairings)
      ? raw.pairings
      : Array.isArray(raw.entries)
        ? raw.entries
        : null;
    if (list) {
      for (const item of list) {
        if (!item || typeof item !== 'object') continue;
        register(
          item.serverA || item.elyosServer || item.left,
          item.serverB || item.asmodianServer || item.right,
          item.source || 'rotation-default',
          item.updatedAtUtc || '',
          item.factionA || '',
          item.factionB || '',
          item.riftOpponentA || item.riftOpponentName || item.riftOpponent || item.riftPartner || '',
          item.riftOpponentB || item.riftOpponentNameB || ''
        );
      }
    } else {
      // Legacy dictionary shape: { "Kaisinel": "Zikel", ... }
      for (const [k, v] of Object.entries(raw)) {
        if (typeof v === 'string' && v.trim()) {
          register(k, v, 'rotation-default');
        }
      }
    }
  }

  return { entries, meta, riftByServer };
}

function resolveRiftOpponent(serverObj, pairMeta) {
  if (!serverObj?.name) return '';
  const nameLower = String(serverObj.name).trim().toLowerCase();
  const direct = fixServerSpelling(serverObj.riftPairedWith || serverObj.riftOpponentName || serverObj.riftPartner || '').trim();
  if (direct && direct.toLowerCase() !== nameLower) return direct;
  const fromMap = ui.riftByServer.get(nameLower);
  if (fromMap && fromMap.toLowerCase() !== nameLower) return fromMap;
  if (pairMeta) {
    if (String(pairMeta.serverA || '').trim().toLowerCase() === nameLower && pairMeta.riftOpponentA) {
      return fixServerSpelling(pairMeta.riftOpponentA).trim();
    }
    if (String(pairMeta.serverB || '').trim().toLowerCase() === nameLower && pairMeta.riftOpponentB) {
      return fixServerSpelling(pairMeta.riftOpponentB).trim();
    }
    if (!pairMeta.riftOpponentA && !pairMeta.riftOpponentB) {
      const fromMeta = fixServerSpelling(pairMeta.riftOpponentName || '').trim();
      if (fromMeta && fromMeta.toLowerCase() !== nameLower) return fromMeta;
    }
  }
  return '';
}

function smoothRegionalPing(regionKey, rawMs) {
  const n = Math.round(Number(rawMs || 0));
  if (!Number.isFinite(n) || n <= 0) return 0;
  const key = normalizeRegion(regionKey);
  const buf = ui.pingSamplesByRegion.get(key) || [];
  if (buf.length >= 2) {
    const sorted = [...buf].sort((a, b) => a - b);
    const med = sorted[Math.floor(sorted.length / 2)];
    // Guard against isolated transient TCP spikes (>3x median & >180ms when median <80ms)
    if (med > 0 && med < 80 && n > Math.max(180, med * 3)) {
      const damped = Math.round(med * 0.75 + Math.min(n, med * 2) * 0.25);
      buf.push(damped);
      if (buf.length > 5) buf.shift();
      ui.pingSamplesByRegion.set(key, buf);
      const nextSorted = [...buf].sort((a, b) => a - b);
      return nextSorted[Math.floor(nextSorted.length / 2)];
    }
  }
  buf.push(n);
  if (buf.length > 5) buf.shift();
  ui.pingSamplesByRegion.set(key, buf);
  const sorted = [...buf].sort((a, b) => a - b);
  return sorted[Math.floor(sorted.length / 2)];
}

function resolvePairMeta(pairServers) {
  if (!Array.isArray(pairServers) || pairServers.length === 0) return null;
  if (pairServers.length >= 2) {
    const pKey = pairLookupKey(pairServers[0].name, pairServers[1].name);
    if (pKey && ui.pairingMeta.has(`pair:${pKey}`)) {
      return ui.pairingMeta.get(`pair:${pKey}`);
    }
  }
  const first = ui.pairingMeta.get(`srv:${String(pairServers[0].name || '').toLowerCase()}`);
  if (first) return first;
  if (pairServers[1]) {
    const second = ui.pairingMeta.get(`srv:${String(pairServers[1].name || '').toLowerCase()}`);
    if (second) return second;
  }
  return null;
}

function sourceRank(source) {
  const s = String(source || '').toLowerCase();
  if (s.includes('400a') || s.includes('packet')) return 0;
  if (s.includes('live') || s.includes('npcap')) return 1;
  if (s.includes('custom') || s.includes('manual') || s.includes('user')) return 2;
  return 3;
}

function isLivePairingSource(source) {
  const r = sourceRank(source);
  return r === 0 || r === 1;
}

function pairingSourceBadge(source, t) {
  const s = String(source || '').toLowerCase();
  if (s.includes('400a') || s.includes('packet')) {
    return `<span class="badge" style="background:rgba(34,197,94,0.18);color:#4ade80;border:1px solid rgba(34,197,94,0.58);font-size:0.71em;padding:2px 8px;box-shadow:0 0 12px rgba(34,197,94,0.24);" title="${t('Direkt aus dem echten Aion 2 Abyss-Matchup-Paket (0x400A) erkannt', 'Decoded directly from the live Aion 2 Abyss Matchup packet (0x400A)')}">🟢 ${t('Live-Paket (0x400A)', 'Live Packet (0x400A)')}</span>`;
  }
  if (s.includes('live') || s.includes('npcap')) {
    return `<span class="badge" style="background:rgba(34,197,94,0.16);color:#4ade80;border:1px solid rgba(34,197,94,0.48);font-size:0.71em;padding:2px 8px;box-shadow:0 0 10px rgba(34,197,94,0.18);">🟢 ${t('Live Npcap erkannt', 'Live Npcap Detected')}</span>`;
  }
  if (s.includes('custom') || s.includes('manual') || s.includes('user')) {
    return `<span class="badge" style="background:rgba(245,158,11,0.15);color:#fbbf24;border:1px solid rgba(245,158,11,0.45);font-size:0.71em;padding:2px 8px;">✎ ${t('Manuell angepasst', 'Manual Override')}</span>`;
  }
  return `<span class="badge" style="background:rgba(56,189,248,0.13);color:#bae6fd;border:1px solid rgba(56,189,248,0.38);font-size:0.71em;padding:2px 8px;">📅 ${t('Offiziell Season 2 (16. Dez.)', 'Official Season 2 (Dec 16)')}</span>`;
}

function isInGamePingSource(pingSource) {
  const s = String(pingSource || '').trim().toLowerCase();
  return s.includes('ingame') || s.includes('in-game') || s.includes('packet') || s.includes('npcap') || s === 'game';
}

function renderPingSourceBadge(pingSource, t) {
  if (isInGamePingSource(pingSource)) {
    return `<span class="badge badge-live" style="font-size:0.69em;padding:2px 7px;" title="${t('Echte In-Game-Latenz direkt aus dem laufenden Aion 2 Spielstream gemessen', 'Real in-game latency measured directly from the live Aion 2 game stream')}">🎮 ${t('In-Game Ping', 'In-Game Ping')}</span>`;
  }
  return `<span class="badge" style="background:rgba(56,189,248,0.12);color:#7dd3fc;border:1px solid rgba(56,189,248,0.35);font-size:0.69em;padding:2px 7px;" title="${t('Regionaler TCP-Socket-Ping zum Spielserver (Fallback wenn Aion 2 nicht aktiv ist)', 'Regional TCP socket ping to game server (fallback when Aion 2 is idle)')}">📡 ${t('TCP Ping', 'TCP Ping')}</span>`;
}

function matchupTypeMeta(matchupType, t) {
  if (matchupType === 'same-asmo') {
    return {
      label: t('Abyss Matchup · Asmodian vs Asmodian', 'Abyss Matchup · Asmodian vs Asmodian'),
      shortLabel: t('Asmodian ⚔ Asmodian', 'Asmodian ⚔ Asmodian'),
      color: '#c4b5fd',
      bg: 'rgba(139,92,246,0.16)',
      border: 'rgba(167,139,250,0.45)'
    };
  }
  if (matchupType === 'same-elyos') {
    return {
      label: t('Abyss Matchup · Elyos vs Elyos', 'Abyss Matchup · Elyos vs Elyos'),
      shortLabel: t('Elyos ⚔ Elyos', 'Elyos ⚔ Elyos'),
      color: '#fde68a',
      bg: 'rgba(245,158,11,0.16)',
      border: 'rgba(251,191,36,0.45)'
    };
  }
  if (matchupType === 'cross') {
    return {
      label: t('Abyss Matchup · Elyos vs Asmodian', 'Abyss Matchup · Elyos vs Asmodian'),
      shortLabel: t('Elyos ⚔ Asmodian', 'Elyos ⚔ Asmodian'),
      color: '#fbbf24',
      bg: 'rgba(244,63,94,0.14)',
      border: 'rgba(244,63,94,0.42)'
    };
  }
  return {
    label: t('Ungepaarter Welt-Server', 'Unpaired World Server'),
    shortLabel: t('Ungepaart', 'Unpaired'),
    color: '#94a3b8',
    bg: 'rgba(148,163,184,0.12)',
    border: 'rgba(148,163,184,0.32)'
  };
}

function factionColor(faction) {
  return String(faction || '').toLowerCase() === 'elyos' ? '#fde68a' : '#c4b5fd';
}

function factionGlyph(faction) {
  return String(faction || '').toLowerCase() === 'elyos' ? '☀' : '☽';
}

function getMyServerInfo(ctx) {
  const me = ctx?.state?.myCharacter;
  const activeRoster = (ctx?.state?.roster || []).find((r) => r.isActive);
  const name = fixServerSpelling(me?.serverName || me?.profile?.server || activeRoster?.serverName || ctx?.state?.settings?.defaultServer || '');
  const region = normalizeRegion(me?.region || me?.profile?.region || activeRoster?.region || ctx?.state?.settings?.defaultRegion || 'eu');
  const charName = me?.name || me?.profile?.name || activeRoster?.name || '';
  return { name: String(name || '').trim(), region, charName };
}

function statusMeta(status, t) {
  const s = String(status || 'Online').toLowerCase();
  if (s === 'online') return { color: '#22c55e', bg: 'rgba(34,197,94,0.14)', border: 'rgba(34,197,94,0.42)', label: 'Online' };
  if (s === 'busy') return { color: '#f59e0b', bg: 'rgba(245,158,11,0.14)', border: 'rgba(245,158,11,0.42)', label: t('Hoch', 'Busy') };
  if (s === 'full') return { color: '#ef4444', bg: 'rgba(239,68,68,0.14)', border: 'rgba(239,68,68,0.45)', label: t('Voll', 'Full') };
  return { color: '#94a3b8', bg: 'rgba(148,163,184,0.14)', border: 'rgba(148,163,184,0.35)', label: t('Wartung', 'Maintenance') };
}

function pingColor(ms) {
  const n = Number(ms || 0);
  if (n <= 0) return '#94a3b8';
  if (n <= 55) return '#22c55e';
  if (n <= 115) return '#f59e0b';
  return '#ef4444';
}

function pingQualityLabel(ms, t) {
  const n = Number(ms || 0);
  if (n <= 0) return t('Nicht gemessen', 'Not measured');
  if (n <= 45) return t('Exzellent', 'Excellent');
  if (n <= 80) return t('Stabil', 'Good');
  if (n <= 130) return t('Mittel', 'Moderate');
  return t('Hoch', 'High');
}

function factionBadge(faction) {
  const isElyos = String(faction || '').toLowerCase() === 'elyos';
  return `<span class="badge ${isElyos ? 'badge-elyos' : 'badge-asmodian'}" style="font-size:0.72em;padding:2px 7px;">${isElyos ? '☀ Elyos' : '☽ Asmodian'}</span>`;
}

async function refreshPingOnly(container, ctx, showToast = false) {
  const t = ctx.t || ((de, en) => en);
  ui.pingLoading = true;
  draw(container, ctx);

  try {
    const snap = ctx.api?.getLivePing
      ? await ctx.api.getLivePing(ui.region)
      : await fetch(`/api/servers/ping?region=${encodeURIComponent(ui.region)}`).then((r) => r.json());
    if (snap && typeof snap === 'object') {
      const rawMs = Number(snap.pingMs ?? snap.latencyMs ?? 0);
      const ms = smoothRegionalPing(snap.region || ui.region, rawMs);
      ui.livePing = {
        region: snap.region || ui.region,
        pingMs: ms,
        rawPingMs: rawMs,
        pingSource: String(snap.pingSource || snap.source || 'tcp').toLowerCase(),
        targetHost: snap.targetHost || '',
        measuredAtUtc: snap.measuredAtUtc || new Date().toISOString(),
        status: snap.status || 'ok'
      };
      if (ms > 0) {
        ui.servers = ui.servers.map((s) => ({ ...s, pingMs: ms }));
      }
      ui.lastUpdated = new Date();
      if (ctx.state && ui.region === normalizeRegion(ctx.state.myCharacter?.region || ctx.state.settings?.defaultRegion || 'eu')) {
        ctx.state.livePing = ui.livePing;
        ctx.syncChrome?.();
      }
      if (showToast) {
        const srcTag = isInGamePingSource(ui.livePing.pingSource) ? 'In-Game' : 'TCP';
        ctx.notify?.(
          t(`⚡ Live-Ping (${ui.region.toUpperCase()} · ${srcTag}): ${ms} ms`, `⚡ Live Ping (${ui.region.toUpperCase()} · ${srcTag}): ${ms} ms`),
          ms > 0 && ms <= 95 ? 'success' : 'warn',
          2400
        );
      }
    }
  } catch (err) {
    if (showToast) {
      ctx.notify?.(t(`Ping-Messung fehlgeschlagen: ${err?.message || err}`, `Ping probe failed: ${err?.message || err}`), 'warn');
    }
  } finally {
    ui.pingLoading = false;
    if (container.querySelector('[data-servers-root]')) draw(container, ctx);
  }
}

async function fetchPairingsOnly(ctx) {
  try {
    const raw = ctx.api?.getServerPairings
      ? await ctx.api.getServerPairings(ui.region)
      : await fetch(`/api/servers/pairings?region=${encodeURIComponent(ui.region)}`).then((r) => (r.ok ? r.json() : null));
    if (raw) {
      const parsed = parsePairingMetadata(raw);
      ui.pairingEntries = parsed.entries;
      ui.pairingMeta = parsed.meta;
      ui.riftByServer = parsed.riftByServer;
    }
  } catch {
    // non-fatal
  }
}

async function loadServers(container, ctx, forceToast = false) {
  const t = ctx.t || ((de, en) => en);
  ui.loading = true;
  ui.error = null;
  draw(container, ctx);

  try {
    const [srvRes, pingRes, pairRes] = await Promise.allSettled([
      ctx.api?.getServers
        ? ctx.api.getServers(ui.region)
        : fetch(`/api/armory/servers?region=${encodeURIComponent(ui.region)}`).then((r) => {
            if (!r.ok) throw new Error(`HTTP ${r.status}`);
            return r.json();
          }),
      ctx.api?.getLivePing
        ? ctx.api.getLivePing(ui.region)
        : fetch(`/api/servers/ping?region=${encodeURIComponent(ui.region)}`).then((r) => (r.ok ? r.json() : null)),
      ctx.api?.getServerPairings
        ? ctx.api.getServerPairings(ui.region)
        : fetch(`/api/servers/pairings?region=${encodeURIComponent(ui.region)}`).then((r) => (r.ok ? r.json() : null))
    ]);

    if (srvRes.status === 'fulfilled') {
      ui.servers = normalizeServerList(srvRes.value);
    } else {
      throw srvRes.reason;
    }

    if (pairRes.status === 'fulfilled' && pairRes.value) {
      const parsed = parsePairingMetadata(pairRes.value);
      ui.pairingEntries = parsed.entries;
      ui.pairingMeta = parsed.meta;
      ui.riftByServer = parsed.riftByServer;
    } else {
      ui.pairingEntries = [];
      ui.pairingMeta = new Map();
      ui.riftByServer = new Map();
    }

    if (pingRes.status === 'fulfilled' && pingRes.value) {
      const snap = pingRes.value;
      const rawMs = Number(snap.pingMs ?? snap.latencyMs ?? 0);
      const ms = smoothRegionalPing(snap.region || ui.region, rawMs);
      ui.livePing = {
        region: snap.region || ui.region,
        pingMs: ms,
        rawPingMs: rawMs,
        pingSource: String(snap.pingSource || snap.source || 'tcp').toLowerCase(),
        targetHost: snap.targetHost || '',
        measuredAtUtc: snap.measuredAtUtc || new Date().toISOString(),
        status: snap.status || 'ok'
      };
      if (ms > 0) {
        ui.servers = ui.servers.map((s) => ({
          ...s,
          pingMs: ms
        }));
      }
    }

    if (ctx.state && ui.region === normalizeRegion(ctx.state.settings?.defaultRegion || 'eu')) {
      ctx.state.servers = ui.servers;
      if (ui.livePing) {
        ctx.state.livePing = ui.livePing;
        ctx.syncChrome?.();
      }
    }
    ui.lastUpdated = new Date();
    if (forceToast) {
      ctx.notify?.(
        t(`Server-Status & Abyss-Matchups (${ui.region.toUpperCase()}) aktualisiert.`, `Server status & Abyss matchups (${ui.region.toUpperCase()}) refreshed.`),
        'success',
        2200
      );
    }
  } catch (err) {
    ui.error = err?.message || t('Server konnten nicht geladen werden', 'Failed to fetch servers');
    ui.servers = [];
  } finally {
    ui.loading = false;
    if (container.querySelector('[data-servers-root]')) draw(container, ctx);
  }
}

/**
 * Faction-agnostic Any-vs-Any pairing builder.
 * Pairs ANY two servers whose pairedWith points to each other cleanly regardless of faction
 * (supports Elyos ⚔ Asmodian, Asmodian ⚔ Asmodian, AND Elyos ⚔ Elyos rotations!).
 */
function buildPairs(servers, myServerName = '') {
  const list = Array.isArray(servers) ? servers : [];
  const byName = new Map();
  for (const s of list) {
    if (s?.name) byName.set(String(s.name).trim().toLowerCase(), s);
  }

  const seen = new Set();
  const rawPairs = [];
  const keyOf = (s) => String(s.id || s.name || '').trim().toLowerCase();

  // Pass 1: Mutual symmetric pairings (A.pairedWith == B && B.pairedWith == A)
  for (const s of list) {
    const sKey = keyOf(s);
    if (!sKey || seen.has(sKey)) continue;
    const pName = String(s.pairedWith || '').trim().toLowerCase();
    if (!pName) continue;
    const partner = byName.get(pName);
    if (!partner) continue;
    const pKey = keyOf(partner);
    if (pKey === sKey || seen.has(pKey)) continue;
    const backName = String(partner.pairedWith || '').trim().toLowerCase();
    if (backName === String(s.name || '').trim().toLowerCase()) {
      seen.add(sKey);
      seen.add(pKey);
      rawPairs.push([s, partner]);
    }
  }

  // Pass 2: One-way pairings (A.pairedWith == B or B.pairedWith == A)
  for (const s of list) {
    const sKey = keyOf(s);
    if (!sKey || seen.has(sKey)) continue;
    const sName = String(s.name || '').trim().toLowerCase();
    const pName = String(s.pairedWith || '').trim().toLowerCase();
    let partner = pName ? byName.get(pName) : null;
    if (partner && (keyOf(partner) === sKey || seen.has(keyOf(partner)))) {
      partner = null;
    }
    if (!partner) {
      partner = list.find((x) => {
        const xKey = keyOf(x);
        if (xKey === sKey || seen.has(xKey)) return false;
        return String(x.pairedWith || '').trim().toLowerCase() === sName;
      }) || null;
    }
    seen.add(sKey);
    if (partner) {
      seen.add(keyOf(partner));
      rawPairs.push([s, partner]);
    } else {
      rawPairs.push([s]);
    }
  }

  const myLower = String(myServerName || '').trim().toLowerCase();

  return rawPairs.map((pairList) => {
    const sorted = [...pairList];
    if (sorted.length === 2) {
      sorted.sort((a, b) => {
        const aMine = myLower && String(a.name || '').toLowerCase() === myLower ? 0 : 1;
        const bMine = myLower && String(b.name || '').toLowerCase() === myLower ? 0 : 1;
        if (aMine !== bMine) return aMine - bMine;
        const aFac = String(a.faction || '').toLowerCase();
        const bFac = String(b.faction || '').toLowerCase();
        if (aFac !== bFac) return aFac === 'elyos' ? -1 : 1;
        return String(a.name || '').localeCompare(String(b.name || ''));
      });
    }

    let matchupType = 'solo';
    if (sorted.length === 2) {
      const f0 = String(sorted[0].faction || '').toLowerCase();
      const f1 = String(sorted[1].faction || '').toLowerCase();
      if (f0 !== f1) matchupType = 'cross';
      else matchupType = f0 === 'elyos' ? 'same-elyos' : 'same-asmo';
    }

    const meta = resolvePairMeta(sorted);
    return {
      servers: sorted,
      matchupType,
      source: meta?.source || 'rotation-default',
      updatedAtUtc: meta?.updatedAtUtc || ''
    };
  });
}

function renderAllServersSelect(allServers, excludeServerName, currentPartnerName, dataAttr, t) {
  const excl = String(excludeServerName || '').trim().toLowerCase();
  const cur = String(currentPartnerName || '').trim().toLowerCase();
  const elyos = allServers
    .filter((s) => String(s.faction || '').toLowerCase() === 'elyos' && String(s.name || '').toLowerCase() !== excl)
    .sort((a, b) => String(a.name || '').localeCompare(String(b.name || '')));
  const asmos = allServers
    .filter((s) => String(s.faction || '').toLowerCase() !== 'elyos' && String(s.name || '').toLowerCase() !== excl)
    .sort((a, b) => String(a.name || '').localeCompare(String(b.name || '')));

  return `
    <select class="select" ${dataAttr} style="flex:1;min-width:170px;padding:5px 9px;font-size:0.8em;">
      <option value="">— ${t('Gegner-Server wählen…', 'Select opponent server…')} —</option>
      ${elyos.length > 0 ? `
        <optgroup label="☀ Elyos (${elyos.length})">
          ${elyos.map((s) => `<option value="${esc(s.name)}" ${String(s.name || '').toLowerCase() === cur ? 'selected' : ''}>☀ ${esc(s.name)} (Elyos)</option>`).join('')}
        </optgroup>` : ''}
      ${asmos.length > 0 ? `
        <optgroup label="☽ Asmodian (${asmos.length})">
          ${asmos.map((s) => `<option value="${esc(s.name)}" ${String(s.name || '').toLowerCase() === cur ? 'selected' : ''}>☽ ${esc(s.name)} (Asmodian)</option>`).join('')}
        </optgroup>` : ''}
    </select>
  `;
}

function renderServerRow(s, myServerName, fallbackPing, t) {
  const isMine = myServerName && String(s.name || '').toLowerCase() === myServerName.toLowerCase();
  const sm = statusMeta(s.status, t);
  const pop = Math.max(0, Math.min(100, Number(s.populationPercent || 0)));
  const popColor = pop >= 90 ? '#ef4444' : pop >= 70 ? '#f59e0b' : '#22c55e';
  const ping = Number(s.pingMs || fallbackPing || 0);
  const pCol = pingColor(ping);

  return `
    <div style="
      padding:10px 12px;
      border-radius:10px;
      background:${isMine ? 'rgba(var(--accent-rgb), 0.11)' : 'rgba(255,255,255,0.025)'};
      border:1px solid ${isMine ? 'rgba(var(--accent-rgb), 0.58)' : 'rgba(148,163,184,0.12)'};
      transition:border-color 0.15s ease;
    ">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:7px;">
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          <span style="display:inline-block;width:8px;height:8px;border-radius:50%;background:${sm.color};box-shadow:0 0 8px ${sm.color};flex-shrink:0;"></span>
          <strong style="font-size:0.96em;letter-spacing:-0.01em;">${esc(s.name)}</strong>
          ${factionBadge(s.faction)}
          ${isMine ? `<span class="badge badge-accent" style="font-size:0.7em;padding:2px 7px;">★ ${t('Dein Server', 'Your Server')}</span>` : ''}
          ${s.creationLocked ? `<span class="badge" style="background:rgba(239,68,68,0.14);color:#fca5a5;border:1px solid rgba(239,68,68,0.42);font-size:0.7em;padding:2px 7px;">🔒 ${t('Gesperrt', 'Locked')}</span>` : ''}
        </div>
        <div style="display:flex;align-items:center;gap:8px;">
          <span class="badge" style="background:${sm.bg};color:${sm.color};border:1px solid ${sm.border};font-size:0.72em;padding:2px 7px;">${sm.label}</span>
          <span class="pill mono" style="font-size:0.75em;color:${pCol};padding:2px 8px;gap:5px;">
            ${renderSignalBars(ping)}
            <span>${ping > 0 ? `${ping} ms` : '—'}</span>
          </span>
          <button type="button" class="btn btn-ghost btn-xs" data-server-armory="${esc(s.id || '')}" data-server-name="${esc(s.name)}" title="${t('Im Armory nach Spielern auf diesem Server suchen', 'Search players on this server in Armory')}">
            🛡
          </button>
        </div>
      </div>
      <div style="display:flex;align-items:center;gap:10px;">
        <span style="font-size:0.73em;color:var(--text-muted);min-width:68px;">${t('Auslastung', 'Population')}</span>
        <div style="flex:1;height:6px;border-radius:999px;background:rgba(148,163,184,0.14);overflow:hidden;">
          <div style="width:${pop}%;height:100%;border-radius:999px;background:${popColor};transition:width 0.3s ease;"></div>
        </div>
        <span class="mono" style="font-size:0.76em;color:var(--text-secondary);min-width:34px;text-align:right;">${pop}%</span>
      </div>
    </div>
  `;
}

function renderActiveMatchupHero(myServerObj, all, myInfo, regionPing, t) {
  if (!myServerObj) return '';
  const opponentObj = myServerObj.pairedWith
    ? all.find((s) => String(s.name || '').toLowerCase() === String(myServerObj.pairedWith || '').toLowerCase())
    : null;
  const pairMeta = resolvePairMeta(opponentObj ? [myServerObj, opponentObj] : [myServerObj]);
  const source = pairMeta?.source || 'rotation-default';
  const mySm = statusMeta(myServerObj.status, t);
  const myPing = Number(myServerObj.pingMs || regionPing || 0);
  const oppSm = opponentObj ? statusMeta(opponentObj.status, t) : null;
  const riftOppName = resolveRiftOpponent(myServerObj, pairMeta);
  const riftOppObj = riftOppName
    ? all.find((s) => String(s.name || '').toLowerCase() === riftOppName.toLowerCase())
    : null;
  const riftOppFaction = riftOppObj?.faction || (String(myServerObj.faction || '').toLowerCase() === 'elyos' ? 'Asmodian' : 'Elyos');

  let mType = 'solo';
  if (opponentObj) {
    const f0 = String(myServerObj.faction || '').toLowerCase();
    const f1 = String(opponentObj.faction || '').toLowerCase();
    mType = f0 !== f1 ? 'cross' : (f0 === 'elyos' ? 'same-elyos' : 'same-asmo');
  }
  const mt = matchupTypeMeta(mType, t);

  return `
    <div class="card" style="padding:14px 18px;margin-bottom:12px;border:1px solid rgba(var(--accent-rgb), 0.56);background:linear-gradient(135deg, rgba(var(--accent-rgb), 0.14), rgba(15,23,42,0.88) 55%, rgba(244,63,94,0.10));box-shadow:0 0 26px rgba(var(--accent-rgb), 0.12);">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          <span style="font-size:0.78em;font-weight:800;text-transform:uppercase;letter-spacing:0.08em;color:var(--accent);">
            ⚔ ${t('Dein Aktives Server-Matchup', 'Your Active Server Matchup')}${myInfo.charName ? ` · ${esc(myInfo.charName)}` : ''}
          </span>
          <span class="badge" style="background:${mt.bg};color:${mt.color};border:1px solid ${mt.border};font-size:0.71em;padding:2px 8px;">
            ⚔ ${t('Abyss', 'Abyss')}: ${mt.shortLabel}
          </span>
          ${pairingSourceBadge(source, t)}
        </div>
        <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
          <button type="button" class="btn btn-warning btn-sm" data-edit-hero-pair>
            ✎ ${ui.editingHero ? t('Abbrechen', 'Cancel') : t('Matchup anpassen', 'Edit Matchup')}
          </button>
          <button type="button" class="btn btn-primary btn-sm btn-cta" data-server-armory="${esc(myServerObj.id || '')}" data-server-name="${esc(myServerObj.name)}">
            🛡 ${t('Armory öffnen', 'Open Armory')}
          </button>
        </div>
      </div>

      ${ui.editingHero ? `
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:11px;padding:9px 11px;border-radius:9px;background:rgba(9,13,24,0.82);border:1px solid rgba(245,158,11,0.48);">
          <span style="font-size:0.8em;font-weight:700;color:${factionColor(myServerObj.faction)};white-space:nowrap;">
            ${factionGlyph(myServerObj.faction)} ${esc(myServerObj.name)} <span style="color:#f43f5e;margin:0 4px;">⚔</span>
          </span>
          ${renderAllServersSelect(all, myServerObj.name, myServerObj.pairedWith, `data-pair-target-select="__hero__"`, t)}
          <button type="button" class="btn btn-primary btn-sm btn-cta" data-save-pair="${esc(myServerObj.name)}" data-save-select-key="__hero__" ${ui.savingPair ? 'disabled' : ''}>
            💾 ${ui.savingPair ? t('Speichere…', 'Saving…') : t('Matchup speichern', 'Save Matchup')}
          </button>
          <button type="button" class="btn btn-ghost btn-sm" data-cancel-pair>✕</button>
        </div>
      ` : ''}

      <div style="display:grid;grid-template-columns:minmax(0,1fr) auto minmax(0,1fr);gap:12px;align-items:center;">
        <!-- My Server Side -->
        <div style="padding:10px 13px;border-radius:11px;background:rgba(9,13,24,0.68);border:1px solid rgba(var(--accent-rgb), 0.44);">
          <div style="font-size:0.68em;text-transform:uppercase;letter-spacing:0.08em;color:var(--accent);font-weight:700;margin-bottom:3px;">
            ${t('Dein Heimserver', 'Your Home Server')}
          </div>
          <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
            <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
              <strong style="font-size:1.1rem;color:${factionColor(myServerObj.faction)};">${factionGlyph(myServerObj.faction)} ${esc(myServerObj.name)}</strong>
              ${factionBadge(myServerObj.faction)}
            </div>
            <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
              <span class="badge" style="background:${mySm.bg};color:${mySm.color};border:1px solid ${mySm.border};font-size:0.72em;">● ${mySm.label}</span>
              <span class="pill mono" style="font-size:0.76em;color:${pingColor(myPing)};gap:5px;padding:2px 8px;">
                ${renderSignalBars(myPing)}
                <strong>${myPing > 0 ? `${myPing} ms` : '—'}</strong>
              </span>
              ${myPing > 0 ? renderPingSourceBadge(ui.livePing?.pingSource, t) : ''}
            </div>
          </div>
        </div>

        <!-- VS Crest -->
        <div style="display:flex;flex-direction:column;align-items:center;justify-content:center;padding:0 4px;">
          <div style="width:40px;height:40px;border-radius:50%;display:grid;place-items:center;background:linear-gradient(135deg, rgba(244,63,94,0.28), rgba(245,158,11,0.24));border:1.5px solid rgba(244,63,94,0.6);color:#fda4af;font-weight:900;font-size:0.95rem;box-shadow:0 0 16px rgba(244,63,94,0.25);">
            ⚔
          </div>
          <span style="font-size:0.66em;font-weight:800;letter-spacing:0.12em;color:#fda4af;margin-top:3px;">VS</span>
        </div>

        <!-- Opponent Server Side -->
        <div style="padding:10px 13px;border-radius:11px;background:rgba(9,13,24,0.68);border:1px solid ${opponentObj ? 'rgba(244,63,94,0.42)' : 'rgba(148,163,184,0.22)'};">
          <div style="font-size:0.68em;text-transform:uppercase;letter-spacing:0.08em;color:#fda4af;font-weight:700;margin-bottom:3px;">
            ${t('Aktueller Abyss-Gegner', 'Current Abyss Opponent')}
          </div>
          ${opponentObj ? `
            <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
              <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
                <strong style="font-size:1.1rem;color:${factionColor(opponentObj.faction)};">${factionGlyph(opponentObj.faction)} ${esc(opponentObj.name)}</strong>
                ${factionBadge(opponentObj.faction)}
              </div>
              <div style="display:flex;align-items:center;gap:8px;">
                <span class="badge" style="background:${oppSm.bg};color:${oppSm.color};border:1px solid ${oppSm.border};font-size:0.72em;">● ${oppSm.label}</span>
                <span class="pill mono" style="font-size:0.75em;padding:2px 8px;">${Number(opponentObj.populationPercent || 0)}%</span>
                <button type="button" class="btn btn-ghost btn-xs" data-server-armory="${esc(opponentObj.id || '')}" data-server-name="${esc(opponentObj.name)}" title="${t('Gegner-Server im Armory durchsuchen', 'Inspect opponent server in Armory')}">🛡</button>
              </div>
            </div>
          ` : myServerObj.pairedWith ? `
            <div style="display:flex;align-items:center;gap:8px;">
              <strong style="font-size:1.05rem;color:#fda4af;">⚔ ${esc(myServerObj.pairedWith)}</strong>
            </div>
          ` : `
            <div style="font-size:0.84em;color:var(--text-muted);">
              ${t('Noch kein Gegner zugeordnet — klicke oben auf „Matchup anpassen“.', 'No opponent paired yet — click "Edit Matchup" above.')}
            </div>
          `}
        </div>
      </div>

      ${riftOppName ? `
        <div style="margin-top:10px;padding:8px 12px;border-radius:9px;background:rgba(14,116,144,0.14);border:1px solid rgba(56,189,248,0.38);display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;">
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;font-size:0.83em;">
            <span class="badge" style="background:rgba(56,189,248,0.18);color:#7dd3fc;border:1px solid rgba(56,189,248,0.5);font-size:0.74em;">🌀 ${t('Spacetime Rift', 'Spacetime Rift')}</span>
            <strong style="color:${factionColor(myServerObj.faction)};">${factionGlyph(myServerObj.faction)} ${esc(myServerObj.name)} (${esc(myServerObj.faction)})</strong>
            <span style="color:#38bdf8;font-weight:800;">vs</span>
            <strong style="color:${factionColor(riftOppFaction)};">${factionGlyph(riftOppFaction)} ${esc(riftOppName)} (${esc(riftOppFaction)})</strong>
          </div>
          ${riftOppObj ? `
            <button type="button" class="btn btn-ghost btn-xs" data-server-armory="${esc(riftOppObj.id || '')}" data-server-name="${esc(riftOppObj.name)}" title="${t('Rift-Gegner im Armory durchsuchen', 'Inspect Rift opponent server in Armory')}">
              🛡 ${esc(riftOppName)}
            </button>` : ''}
        </div>
      ` : ''}
    </div>
  `;
}

function draw(container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const myInfo = getMyServerInfo(ctx);
  const all = Array.isArray(ui.servers) ? ui.servers : [];

  // Build all Any-vs-Any pairs first so filtering never splits a live matchup in half
  const allPairs = buildPairs(all, myInfo.name);
  const q = ui.query.trim().toLowerCase();

  const pairs = allPairs.filter((pairObj) => {
    const srvs = pairObj.servers;
    if (ui.factionFilter !== 'all') {
      const hasFaction = srvs.some((s) => String(s.faction || '').toLowerCase() === ui.factionFilter.toLowerCase());
      if (!hasFaction) return false;
    }
    if (ui.statusFilter !== 'all') {
      const hasStatus = srvs.some((s) => String(s.status || '').toLowerCase() === ui.statusFilter.toLowerCase());
      if (!hasStatus) return false;
    }
    if (q) {
      const hay = srvs.map((s) => `${s.name || ''} ${s.pairedWith || ''} ${s.faction || ''} ${s.id || ''}`).join(' ').toLowerCase();
      if (!hay.includes(q)) return false;
    }
    return true;
  });

  // Sort pairs: User's active matchup first, then Live Npcap Detected, then Custom, then full pairs before solo
  pairs.sort((a, b) => {
    if (myInfo.name) {
      const aMine = a.servers.some((s) => String(s.name || '').toLowerCase() === myInfo.name.toLowerCase()) ? 0 : 1;
      const bMine = b.servers.some((s) => String(s.name || '').toLowerCase() === myInfo.name.toLowerCase()) ? 0 : 1;
      if (aMine !== bMine) return aMine - bMine;
    }
    const srA = sourceRank(a.source);
    const srB = sourceRank(b.source);
    if (srA !== srB) return srA - srB;
    if (a.servers.length !== b.servers.length) return b.servers.length - a.servers.length;
    return String(a.servers[0]?.name || '').localeCompare(String(b.servers[0]?.name || ''));
  });

  const onlineCount = all.filter((s) => String(s.status || '').toLowerCase() === 'online').length;
  const busyOrFull = all.filter((s) => ['busy', 'full'].includes(String(s.status || '').toLowerCase())).length;
  const liveDetectedCount = allPairs.filter((p) => isLivePairingSource(p.source)).length;
  const customCount = allPairs.filter((p) => sourceRank(p.source) === 2).length;
  const sameFactionCount = allPairs.filter((p) => p.matchupType === 'same-asmo' || p.matchupType === 'same-elyos').length;

  const regionPing = Number(ui.livePing?.pingMs || 0) || (all.length > 0
    ? Math.round(all.reduce((sum, s) => sum + Number(s.pingMs || 0), 0) / all.length)
    : 0);
  const myServerObj = all.find((s) => myInfo.name && String(s.name || '').toLowerCase() === myInfo.name.toLowerCase());
  const currentRegionObj = REGIONS.find((r) => r.id === ui.region) || REGIONS[0];

  container.innerHTML = `
    <div data-servers-root>
      <div class="view-header" style="margin-bottom:0.9rem;">
        <div>
          <h1 class="view-title">🌐 ${t('Aion 2 Server, Abyss-Matchups & Live-Ping', 'Aion 2 Servers, Abyss Matchups & Live Ping')}</h1>
          <p class="view-subtitle">${t('Flexible Server-vs-Server Abyss-Paarungen (Cross-Faction & Same-Faction), Live-Npcap-Erkennung, echte TCP-Latenz & Auslastung.', 'Flexible Any-vs-Any Abyss server matchups (Cross-Faction & Same-Faction), Live Npcap detection, real TCP latency & population.')}</p>
        </div>
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          ${ui.lastUpdated ? `<span class="pill mono" style="font-size:0.74em;">${t('Stand', 'Updated')}: ${ui.lastUpdated.toLocaleTimeString(ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE')}</span>` : ''}
          <button type="button" class="btn btn-sm btn-cta" data-srv-reset-pairings ${ui.resettingPairings ? 'disabled' : ''} title="${t('Alle benutzerdefinierten & erkannten Paarungen dieser Region zurücksetzen', 'Reset all custom & detected pairings for this region')}">
            ${ui.resettingPairings ? t('Setze zurück…', 'Resetting…') : `↺ ${t('Paarungen zurücksetzen', 'Reset Pairings')}`}
          </button>
          <button type="button" class="btn btn-sm btn-cta" data-srv-ping-refresh ${ui.pingLoading ? 'disabled' : ''}>
            ${ui.pingLoading ? t('Messe Ping…', 'Pinging…') : `⚡ ${t('Ping Refresh', 'Ping Refresh')}`}
          </button>
          <button type="button" class="btn btn-primary btn-sm btn-cta" data-srv-refresh ${ui.loading ? 'disabled' : ''}>
            ${ui.loading ? t('Lade…', 'Loading…') : `↻ ${t('Aktualisieren', 'Refresh')}`}
          </button>
        </div>
      </div>

      <!-- Pinned Prominent Active Server Matchup Banner -->
      ${renderActiveMatchupHero(myServerObj, all, myInfo, regionPing, t)}

      <!-- Region Switcher + Live Regional Latency Strip -->
      <div class="card" style="padding:12px 14px;margin-bottom:12px;">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
            ${REGIONS.map((r) => {
              const active = ui.region === r.id;
              const isMyReg = myInfo.region === r.id;
              return `
                <button type="button" class="btn btn-sm ${active ? 'btn-primary' : 'btn-ghost'}" data-srv-region="${r.id}"
                  style="${active ? '' : 'border:1px solid var(--border-subtle);'}padding:5px 11px;">
                  <span>${r.short}</span>
                  ${isMyReg ? `<span style="width:6px;height:6px;border-radius:50%;background:${active ? '#090b12' : '#22c55e'};display:inline-block;"></span>` : ''}
                </button>`;
            }).join('')}
          </div>
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
            <span class="pill"><span style="color:#22c55e;">●</span> ${onlineCount} Online</span>
            ${busyOrFull > 0 ? `<span class="pill"><span style="color:#f59e0b;">●</span> ${busyOrFull} ${t('Ausgelastet', 'Busy/Full')}</span>` : ''}
            ${liveDetectedCount > 0 ? `<span class="pill" style="color:#4ade80;border-color:rgba(34,197,94,0.4);">🟢 ${liveDetectedCount} ${t('Live erkannt', 'Live Detected')}</span>` : ''}
            ${customCount > 0 ? `<span class="pill" style="color:#fbbf24;border-color:rgba(245,158,11,0.4);">✎ ${customCount} ${t('Angepasst', 'Custom')}</span>` : ''}
            ${sameFactionCount > 0 ? `<span class="pill" style="color:#c4b5fd;border-color:rgba(167,139,250,0.4);">⚔ ${sameFactionCount} ${t('Same-Faction', 'Same-Faction')}</span>` : ''}
            <span class="pill mono" style="color:${pingColor(regionPing)}; gap:6px;" title="${t('Geglätteter Median-Ping (Spitzenwerte gefiltert)', 'Smoothed median ping (transient spikes filtered)')}">
              ${renderSignalBars(regionPing)}
              <strong>${regionPing > 0 ? `${regionPing} ms` : '—'}</strong>
              <span style="opacity:0.8; font-family:var(--font-sans);">(${pingQualityLabel(regionPing, t)})</span>
            </span>
            ${regionPing > 0 ? renderPingSourceBadge(ui.livePing?.pingSource, t) : ''}
            <span class="pill">${all.length} ${t('Welten', 'Worlds')}</span>
          </div>
        </div>

        ${(ui.livePing?.targetHost || isInGamePingSource(ui.livePing?.pingSource)) ? `
          <div class="flex-between flex-wrap" style="font-size:0.74em; color:var(--text-secondary); padding:6px 10px; margin-bottom:10px; border-radius:7px; background:rgba(9,13,22,0.55); border:1px solid var(--border-subtle); gap:8px;">
            <span>
              ${isInGamePingSource(ui.livePing?.pingSource)
                ? `🎮 ${t('Live Spielverbindung', 'Live Game Connection')}: <strong class="mono" style="color:#4ade80;">${esc(ui.livePing?.targetHost || 'AION2.exe')}</strong> (${esc(currentRegionObj.short)})`
                : `📡 ${t('Gemessener Endpunkt', 'Measured Endpoint')}: <strong class="mono" style="color:var(--text-primary);">${esc(ui.livePing.targetHost)}</strong> (${esc(currentRegionObj.short)})`}
            </span>
            <span class="flex gap-sm" style="align-items:center;">
              <span class="mono">${t('Latenz', 'Latency')}: <strong style="color:${pingColor(regionPing)};">${regionPing} ms</strong></span>
              ${renderPingSourceBadge(ui.livePing?.pingSource, t)}
            </span>
          </div>
        ` : ''}

        <div style="display:grid;grid-template-columns:minmax(200px,1.8fr) minmax(130px,0.9fr) minmax(130px,0.9fr);gap:8px;">
          <input class="input" data-srv-search value="${esc(ui.query)}" placeholder="${t('Servername oder Abyss-Gegner suchen…', 'Filter by server or Abyss opponent…')}" />
          <select class="select" data-srv-faction>
            <option value="all" ${ui.factionFilter === 'all' ? 'selected' : ''}>${t('Alle Fraktionen', 'All Factions')}</option>
            <option value="Elyos" ${ui.factionFilter === 'Elyos' ? 'selected' : ''}>☀ Elyos</option>
            <option value="Asmodian" ${ui.factionFilter === 'Asmodian' ? 'selected' : ''}>☽ Asmodian</option>
          </select>
          <select class="select" data-srv-status>
            <option value="all" ${ui.statusFilter === 'all' ? 'selected' : ''}>${t('Alle Status', 'All Statuses')}</option>
            <option value="Online" ${ui.statusFilter === 'Online' ? 'selected' : ''}>● Online</option>
            <option value="Busy" ${ui.statusFilter === 'Busy' ? 'selected' : ''}>● ${t('Hoch (Busy)', 'Busy')}</option>
            <option value="Full" ${ui.statusFilter === 'Full' ? 'selected' : ''}>● ${t('Voll (Full)', 'Full')}</option>
            <option value="Maintenance" ${ui.statusFilter === 'Maintenance' ? 'selected' : ''}>● ${t('Wartung', 'Maintenance')}</option>
          </select>
        </div>
      </div>

      ${ui.error ? `<div class="card" style="padding:12px 14px;margin-bottom:12px;border-color:rgba(239,68,68,0.45);color:#fca5a5;">⚠ ${esc(ui.error)}</div>` : ''}

      <!-- Any-vs-Any Paired Abyss Servers Grid -->
      ${ui.loading && all.length === 0
        ? `<div class="card" style="padding:36px;text-align:center;color:var(--text-secondary);">${t(`Lade PlayNC Server für ${currentRegionObj.short}…`, `Loading PlayNC servers for ${currentRegionObj.short}…`)}</div>`
        : pairs.length === 0
          ? `<div class="card" style="padding:32px;text-align:center;color:var(--text-secondary);">${t('Keine Server entsprechen deinem Filter.', 'No servers match your current filter.')}</div>`
          : `
            <div class="grid-2" style="gap:12px;">
              ${pairs.map((pairObj) => {
                const pair = pairObj.servers;
                const sA = pair[0];
                const sB = pair[1] || null;
                const pairHasMine = myInfo.name && pair.some((s) => String(s.name || '').toLowerCase() === myInfo.name.toLowerCase());
                const isEditing = Boolean(sA && ui.editingServerA && ui.editingServerA.toLowerCase() === String(sA.name || '').toLowerCase());
                const mt = matchupTypeMeta(pairObj.matchupType, t);

                return `
                  <div class="card" style="padding:13px 14px;${pairHasMine ? 'border-color:rgba(var(--accent-rgb), 0.58); box-shadow:0 0 18px rgba(var(--accent-rgb),0.14);' : ''}">
                    <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:9px;flex-wrap:wrap;">
                      <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                        <span style="font-size:0.72em;font-weight:800;text-transform:uppercase;letter-spacing:0.06em;color:${mt.color};">
                          ⚔ ${mt.label}
                        </span>
                        ${pairingSourceBadge(pairObj.source, t)}
                        ${(() => {
                          const pMeta = resolvePairMeta(pair);
                          const rNameA = resolveRiftOpponent(sA, pMeta);
                          const rNameB = sB ? resolveRiftOpponent(sB, pMeta) : '';
                          if (!rNameA && !rNameB) return '';
                          const badges = [];
                          const myLow = myInfo.name ? myInfo.name.toLowerCase() : '';
                          if (rNameA) {
                            const mineA = myLow && String(sA.name || '').toLowerCase() === myLow;
                            badges.push(`<span class="badge" style="background:rgba(56,189,248,${mineA ? '0.2' : '0.12'});color:${mineA ? '#bae6fd' : '#7dd3fc'};border:1px solid rgba(56,189,248,${mineA ? '0.58' : '0.34'});font-size:0.68em;padding:1px 7px;" title="${esc(`${t('Spacetime Rift', 'Spacetime Rift')}: ${sA.name} vs ${rNameA}`)}">🌀 Rift: ${esc(sA.name)} vs ${esc(rNameA)}</span>`);
                          }
                          if (rNameB && (!rNameA || rNameB.toLowerCase() !== String(sA.name || '').toLowerCase())) {
                            const mineB = myLow && String(sB.name || '').toLowerCase() === myLow;
                            badges.push(`<span class="badge" style="background:rgba(56,189,248,${mineB ? '0.2' : '0.12'});color:${mineB ? '#bae6fd' : '#7dd3fc'};border:1px solid rgba(56,189,248,${mineB ? '0.58' : '0.34'});font-size:0.68em;padding:1px 7px;" title="${esc(`${t('Spacetime Rift', 'Spacetime Rift')}: ${sB.name} vs ${rNameB}`)}">🌀 Rift: ${esc(sB.name)} vs ${esc(rNameB)}</span>`);
                          }
                          return badges.join('');
                        })()}
                      </div>
                      <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                        <span style="font-size:0.8em;color:var(--text-primary);font-weight:700;">
                          ${sB
                            ? `<span style="color:${factionColor(sA.faction)};">${factionGlyph(sA.faction)} ${esc(sA.name)}</span> <span style="color:#f43f5e;margin:0 4px;">⚔</span> <span style="color:${factionColor(sB.faction)};">${factionGlyph(sB.faction)} ${esc(sB.name)}</span>`
                            : `<span style="color:${factionColor(sA.faction)};">${factionGlyph(sA.faction)} ${esc(sA.name)}</span>`}
                        </span>
                        ${all.length > 1 ? `
                          <button type="button" class="btn btn-ghost btn-xs" data-edit-pair="${esc(sA.name)}" title="${t('Beliebigen Gegner-Server für dieses Abyss-Matchup setzen (Cross- & Same-Faction)', 'Set any opponent server for this Abyss matchup (Cross- & Same-Faction)')}"
                            style="border:1px solid ${isEditing ? 'rgba(245,158,11,0.65)' : 'var(--border-subtle)'};color:${isEditing ? '#fbbf24' : 'var(--text-secondary)'};">
                            ✎
                          </button>
                        ` : ''}
                      </div>
                    </div>

                    ${isEditing ? `
                      <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;margin-bottom:9px;padding:8px 10px;border-radius:8px;background:rgba(15,23,42,0.78);border:1px solid rgba(245,158,11,0.45);">
                        <span style="font-size:0.76em;color:${factionColor(sA.faction)};font-weight:700;white-space:nowrap;">
                          ${factionGlyph(sA.faction)} ${esc(sA.name)} <span style="color:#f43f5e;">⚔</span>
                        </span>
                        ${renderAllServersSelect(all, sA.name, sB?.name || sA.pairedWith || '', `data-pair-target-select="${esc(sA.name)}"`, t)}
                        <button type="button" class="btn btn-primary btn-sm btn-cta" data-save-pair="${esc(sA.name)}" data-save-select-key="${esc(sA.name)}" ${ui.savingPair ? 'disabled' : ''}>
                          💾 ${ui.savingPair ? t('Speichere…', 'Saving…') : t('Speichern', 'Save')}
                        </button>
                        <button type="button" class="btn btn-ghost btn-sm" data-cancel-pair>✕</button>
                      </div>
                    ` : ''}

                    <div style="display:flex;flex-direction:column;gap:8px;">
                      ${pair.map((s) => renderServerRow(s, myInfo.name, regionPing, t)).join('')}
                    </div>
                  </div>`;
              }).join('')}
            </div>`
      }
    </div>
  `;

  bindEvents(container, ctx);
}

async function savePairing(anchorName, targetName, container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const a = fixServerSpelling(anchorName).trim();
  const b = fixServerSpelling(targetName).trim();
  if (!a || !b || a.toLowerCase() === b.toLowerCase()) {
    ctx.notify?.(t('Bitte zwei unterschiedliche Server auswählen.', 'Please select two different servers.'), 'warn');
    return;
  }

  const srvAObj = ui.servers.find((s) => String(s.name || '').toLowerCase() === a.toLowerCase());
  const srvBObj = ui.servers.find((s) => String(s.name || '').toLowerCase() === b.toLowerCase());
  const facA = String(srvAObj?.faction || '').toLowerCase();
  const facB = String(srvBObj?.faction || '').toLowerCase();

  // Populate both modern (serverA/serverB) AND legacy (elyosServer/asmodianServer) fields cleanly
  const elyosServer = facA === 'elyos' ? a : (facB === 'elyos' ? b : a);
  const asmodianServer = facA === 'asmodian' && elyosServer !== a
    ? a
    : (facB === 'asmodian' && elyosServer !== b ? b : (elyosServer === a ? b : a));

  const payload = {
    region: ui.region,
    serverA: a,
    serverB: b,
    elyosServer,
    asmodianServer
  };

  ui.savingPair = true;
  draw(container, ctx);

  try {
    if (ctx.api?.updateServerPairing) {
      await ctx.api.updateServerPairing(payload);
    } else {
      const res = await fetch('/api/servers/pairings', {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload)
      });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
    }
    ui.editingServerA = null;
    ui.editingHero = false;
    ctx.notify?.(
      t(`⚔ Abyss-Matchup gespeichert: ${a} ⚔ ${b}`, `⚔ Abyss matchup saved: ${a} ⚔ ${b}`),
      'success',
      2800
    );
    await loadServers(container, ctx, false);
  } catch (err) {
    ctx.notify?.(
      t(`Speichern fehlgeschlagen: ${err?.message || err}`, `Save failed: ${err?.message || err}`),
      'warn'
    );
  } finally {
    ui.savingPair = false;
    if (container.querySelector('[data-servers-root]')) draw(container, ctx);
  }
}

async function resetRegionPairings(container, ctx) {
  const t = ctx.t || ((de, en) => en);
  if (ui.resettingPairings) return;
  ui.resettingPairings = true;
  draw(container, ctx);

  try {
    if (ctx.api?.resetServerPairings) {
      await ctx.api.resetServerPairings(ui.region);
    } else {
      const res = await fetch(`/api/servers/pairings?region=${encodeURIComponent(ui.region)}`, {
        method: 'DELETE'
      });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
    }
    ui.editingServerA = null;
    ui.editingHero = false;
    ctx.notify?.(
      t(
        `↺ Abyss-Paarungen (${ui.region.toUpperCase()}) auf Standard-Rotation zurückgesetzt.`,
        `↺ Abyss pairings (${ui.region.toUpperCase()}) reset to default rotation.`
      ),
      'success',
      2600
    );
    await loadServers(container, ctx, false);
  } catch (err) {
    ctx.notify?.(
      t(`Zurücksetzen fehlgeschlagen: ${err?.message || err}`, `Reset failed: ${err?.message || err}`),
      'warn'
    );
  } finally {
    ui.resettingPairings = false;
    if (container.querySelector('[data-servers-root]')) draw(container, ctx);
  }
}

function bindEvents(container, ctx) {
  container.querySelector('[data-srv-refresh]')?.addEventListener('click', () => {
    loadServers(container, ctx, true);
  });

  container.querySelector('[data-srv-ping-refresh]')?.addEventListener('click', () => {
    refreshPingOnly(container, ctx, true);
  });

  container.querySelector('[data-srv-reset-pairings]')?.addEventListener('click', () => {
    resetRegionPairings(container, ctx);
  });

  container.querySelectorAll('[data-srv-region]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const reg = btn.getAttribute('data-srv-region');
      if (!reg || reg === ui.region) return;
      ui.region = reg;
      ui.livePing = null;
      ui.editingServerA = null;
      ui.editingHero = false;
      loadServers(container, ctx, false);
    });
  });

  container.querySelector('[data-srv-search]')?.addEventListener('input', (e) => {
    ui.query = e.target.value || '';
    const pos = e.target.selectionStart;
    draw(container, ctx);
    const inp = container.querySelector('[data-srv-search]');
    if (inp) {
      inp.focus();
      try { inp.setSelectionRange(pos, pos); } catch {}
    }
  });

  container.querySelector('[data-srv-faction]')?.addEventListener('change', (e) => {
    ui.factionFilter = e.target.value || 'all';
    draw(container, ctx);
  });

  container.querySelector('[data-srv-status]')?.addEventListener('change', (e) => {
    ui.statusFilter = e.target.value || 'all';
    draw(container, ctx);
  });

  container.querySelector('[data-edit-hero-pair]')?.addEventListener('click', () => {
    ui.editingHero = !ui.editingHero;
    if (ui.editingHero) ui.editingServerA = null;
    draw(container, ctx);
  });

  container.querySelectorAll('[data-edit-pair]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const srv = btn.getAttribute('data-edit-pair');
      ui.editingServerA = ui.editingServerA === srv ? null : srv;
      if (ui.editingServerA) ui.editingHero = false;
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-cancel-pair]').forEach((btn) => {
    btn.addEventListener('click', () => {
      ui.editingServerA = null;
      ui.editingHero = false;
      draw(container, ctx);
    });
  });

  container.querySelectorAll('[data-save-pair]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const anchorName = btn.getAttribute('data-save-pair') || '';
      const selectKey = btn.getAttribute('data-save-select-key') || anchorName;
      const sel = container.querySelector(`[data-pair-target-select="${CSS.escape(selectKey)}"]`);
      const targetName = sel?.value || '';
      savePairing(anchorName, targetName, container, ctx);
    });
  });

  container.querySelectorAll('[data-server-armory]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const serverId = btn.getAttribute('data-server-armory') || '';
      if (ctx.state) {
        ctx.state.selectedArmoryServerId = serverId || null;
        ctx.state.selectedArmoryRegion = ui.region;
      }
      ctx.navigate?.('armory', { serverId, region: ui.region });
    });
  });
}

export function renderServers(container, ctx) {
  if (!container) return;
  const rev = ctx.state?.languageRevision || 0;

  if (!ui.initialized || ui.lastLangRev !== rev) {
    ui.initialized = true;
    ui.lastLangRev = rev;
    const myInfo = getMyServerInfo(ctx);
    ui.region = myInfo.region || 'eu';
    if (ctx.state?.livePing?.pingMs > 0 && ctx.state.livePing.region === ui.region) {
      ui.livePing = ctx.state.livePing;
    }
    if (Array.isArray(ctx.state?.servers) && ctx.state.servers.length > 0 && ui.region === normalizeRegion(ctx.state.settings?.defaultRegion || 'eu')) {
      ui.servers = normalizeServerList(ctx.state.servers);
      ui.lastUpdated = new Date();
      draw(container, ctx);
      // Always pull pairing metadata (Live Npcap / Custom / Default Rotation) and fresh ping
      Promise.allSettled([
        fetchPairingsOnly(ctx),
        !ui.livePing?.pingMs ? refreshPingOnly(container, ctx, false) : Promise.resolve()
      ]).then(() => {
        if (container.querySelector('[data-servers-root]')) draw(container, ctx);
      });
      return;
    }
    draw(container, ctx);
    loadServers(container, ctx, false);
    return;
  }

  draw(container, ctx);
}
