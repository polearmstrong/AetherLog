// AetherLog v6 — Live PvP Dashboard (Npcap Auto-Detect Sensor Banner, Live Abyss Artifacts 0xE305/0xE307,
// Live 0x400A Abyss Matchup, Live Loot 0x561E, Enemy Player Kills, Mob Kills & Arena of Solitude Auto-Tracker)

const AION2_CLASSES = [
  'Templar', 'Gladiator', 'Assassin', 'Ranger',
  'Sorcerer', 'Spiritmaster', 'Cleric', 'Chanter', 'Brawler'
];

const ABYSS_ZONES = [
  'Reshanta (Lower Abyss)',
  'Reshanta (Upper Abyss)',
  'Abyss Core (Ereshkigal Gate)',
  'Sky Fortress (Abyss)',
  'Artifact Siege Zone',
  'Chaotic Rift (PvP)'
];

const RARITIES = ['Heroic', 'Unique', 'Special', 'Rare', 'Common'];

const ui = {
  tab: 'abyss', // abyss | arena
  loading: false,
  data: null,
  lootData: [],
  startZone: ABYSS_ZONES[0],
  quickTarget: '',
  quickClass: 'Assassin',
  quickAp: 1450,
  showLootForm: false,
  showArenaForm: false,
  showEmptySessions: false,
  inspectingPlayer: '',
  timerInterval: null,
  pollInterval: null
};

function getT(ctx) {
  if (typeof ctx?.t === 'function') return ctx.t;
  return (de, en) => (ctx?.state?.settings?.language === 'en' ? (en ?? de) : de);
}

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function fmtNum(ctx, n) {
  return ctx?.formatNumber ? ctx.formatNumber(n) : Math.round(Number(n || 0)).toLocaleString();
}

function fmtDur(ctx, sec) {
  if (ctx?.formatDuration) return ctx.formatDuration(sec);
  const s = Math.max(0, Math.floor(Number(sec || 0)));
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const r = s % 60;
  const pad = (v) => String(v).padStart(2, '0');
  return h > 0 ? `${h}:${pad(m)}:${pad(r)}` : `${pad(m)}:${pad(r)}`;
}

function getClassColor(ctx, cls) {
  return ctx?.classColor ? ctx.classColor(cls) : (ctx?.state?.settings?.classColors?.[cls] || '#818cf8');
}

function getClassSlug(cls) {
  const r = String(cls || 'gladiator').trim().toLowerCase();
  if (r.includes('temp')) return 'templar';
  if (r.includes('glad')) return 'gladiator';
  if (r.includes('assa') || r.includes('sin')) return 'assassin';
  if (r.includes('rang') || r.includes('jäger') || r.includes('jaeger')) return 'ranger';
  if (r.includes('sorc') || r.includes('zauber')) return 'sorcerer';
  if (r.includes('spirit') || r.includes('elem') || r.includes('beschw')) return 'spiritmaster';
  if (r.includes('cler') || r.includes('klerik')) return 'cleric';
  if (r.includes('chan') || r.includes('kantor')) return 'chanter';
  if (r.includes('braw') || r.includes('raufbold')) return 'brawler';
  return 'gladiator';
}

function renderClassImg(cls, size = 18, ctx = null, explicitPath = '') {
  const url = (explicitPath && String(explicitPath).includes('/assets/classes/'))
    ? explicitPath
    : typeof ctx?.getClassIconUrl === 'function'
      ? ctx.getClassIconUrl(cls)
      : (typeof window !== 'undefined' && typeof window.getClassIconUrl === 'function')
        ? window.getClassIconUrl(cls)
        : `/assets/classes/${getClassSlug(cls)}.png`;
  return `<img src="${esc(url)}" alt="${esc(cls || '')}" width="${size}" height="${size}" style="width:${size}px;height:${size}px;border-radius:4px;object-fit:contain;vertical-align:middle;flex-shrink:0;" onerror="this.style.display='none'" />`;
}

function getRarity(ctx, raw) {
  const r = String(raw || 'Common').trim().toLowerCase();
  if (r === 'heroic' || r === 'epic' || r === 'mythic') {
    return { key: 'heroic', label: 'Heroic', color: '#ef4444', textColor: '#f87171', bg: 'rgba(239,68,68,0.14)', border: 'rgba(239,68,68,0.56)' };
  }
  if (r === 'unique' || r === 'fabled') {
    return { key: 'unique', label: 'Unique', color: '#f59e0b', textColor: '#fbbf24', bg: 'rgba(245,158,11,0.14)', border: 'rgba(245,158,11,0.56)' };
  }
  if (r === 'special' || r === 'legend') {
    return { key: 'special', label: 'Special', color: '#38bdf8', textColor: '#7dd3fc', bg: 'rgba(56,189,248,0.14)', border: 'rgba(56,189,248,0.54)' };
  }
  if (r === 'rare') {
    return { key: 'rare', label: 'Rare', color: '#4ade80', textColor: '#86efac', bg: 'rgba(74,222,128,0.14)', border: 'rgba(74,222,128,0.52)' };
  }
  return { key: 'common', label: 'Common', color: '#94a3b8', textColor: '#cbd5e1', bg: 'rgba(148,163,184,0.12)', border: 'rgba(148,163,184,0.34)' };
}

function getLootFallbackGlyph(name) {
  const n = String(name || '').toLowerCase();
  if (n.includes('kinah') || n.includes('coin') || n.includes('gold')) return '🪙';
  if (n.includes('abyss point') || n.includes('relic') || n.includes('crown') || n.includes('seal')) return '🔥';
  if (n.includes('manastone') || n.includes('soulstone') || n.includes('enchant') || n.includes('amplify') || n.includes('stone')) return '💎';
  if (n.includes('stigma') || n.includes('odyle') || n.includes('trace') || n.includes('aether')) return '✨';
  if (n.includes('box') || n.includes('chest') || n.includes('bundle') || n.includes('cube') || n.includes('pouch')) return '📦';
  if (n.includes('sword') || n.includes('polearm') || n.includes('bow') || n.includes('staff') || n.includes('dagger') || n.includes('shield')) return '⚔';
  if (n.includes('ring') || n.includes('earring') || n.includes('necklace') || n.includes('bracelet') || n.includes('amulet')) return '💍';
  return '🎁';
}

function renderLootItemIcon(it, rar) {
  const iconUrl = String(it?.iconUrl || it?.icon || '').trim();
  const glyph = getLootFallbackGlyph(it?.itemName || it?.name || '');
  if (!iconUrl) {
    return `<span class="pvp-loot-icon" style="border-color:${rar.border};background:${rar.bg};color:${rar.textColor};">${glyph}</span>`;
  }
  return `<span class="pvp-loot-icon" style="border-color:${rar.border};background:${rar.bg};"><img src="${esc(iconUrl)}" alt="" loading="lazy" referrerpolicy="no-referrer" style="width:100%;height:100%;object-fit:cover;border-radius:5px;display:block;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" /><span style="display:none;width:100%;height:100%;place-items:center;">${glyph}</span></span>`;
}

function renderLootItemNameHtml(it, rar, t) {
  const rawName = String(it?.itemName || it?.name || '').trim();
  const rawIdMatch = rawName.match(/^(?:item\s*#?\s*|#)?(\d{5,})$/i);
  if (!rawName || rawIdMatch) {
    const idDigits = rawIdMatch ? rawIdMatch[1] : String(it?.itemId || '').replace(/\D+/g, '');
    return `
      <span style="display:inline-flex;align-items:center;gap:6px;flex-wrap:wrap;">
        <span style="font-weight:700;color:${rar.textColor};">${t('Abyss-Drop', 'Abyss Drop')}</span>
        ${idDigits ? `<span class="pill mono" style="font-size:0.68rem;padding:1px 7px;border-color:${rar.border};background:${rar.bg};color:${rar.textColor};" title="${t('Aion 2 Item-ID (noch nicht im lokalen Katalog)', 'Aion 2 Item ID (not yet in local catalog)')}">#${esc(idDigits)}</span>` : ''}
      </span>`;
  }
  const titleAttr = it?.itemId ? ` title="Item #${esc(it.itemId)}"` : '';
  return `<strong style="color:${rar.color};font-size:0.88rem;"${titleAttr}>${esc(rawName)}</strong>`;
}

function elapsedSecSince(iso, endIso = null) {
  if (!iso) return 0;
  const start = new Date(iso).getTime();
  const end = endIso ? new Date(endIso).getTime() : Date.now();
  if (!Number.isFinite(start) || !Number.isFinite(end)) return 0;
  return Math.max(0, Math.floor((end - start) / 1000));
}

function sessionDurationSec(sess) {
  return elapsedSecSince(sess?.startedUtc, sess?.endedUtc);
}

function kdRatio(kills, deaths) {
  const k = Number(kills || 0);
  const d = Number(deaths || 0);
  if (d <= 0) return k > 0 ? `${k.toFixed(2)}` : '0.00';
  return (k / d).toFixed(2);
}

function fmtRelativeTime(iso, isEn) {
  if (!iso) return '';
  const ts = new Date(iso).getTime();
  if (!Number.isFinite(ts)) return '';
  const diffSec = Math.max(0, Math.floor((Date.now() - ts) / 1000));
  if (diffSec < 5) return isEn ? 'just now' : 'gerade eben';
  if (diffSec < 60) return isEn ? `${diffSec}s ago` : `vor ${diffSec}s`;
  const min = Math.floor(diffSec / 60);
  if (min < 60) return isEn ? `${min}m ago` : `vor ${min}m`;
  return new Date(ts).toLocaleTimeString(isEn ? 'en-US' : 'de-DE', { hour: '2-digit', minute: '2-digit' });
}

async function fetchPvp(ctx) {
  if (ctx.api?.getPvpState) {
    try { return await ctx.api.getPvpState(); } catch {}
  }
  const r1 = await fetch('/api/pvp/state').catch(() => null);
  if (r1 && r1.ok) return await r1.json();
  const r2 = await fetch('/api/pvp').catch(() => null);
  if (r2 && r2.ok) return await r2.json();
  return null;
}

async function fetchAbyssLoot(ctx) {
  try {
    const res = ctx.api?.getAbyssLoot
      ? await ctx.api.getAbyssLoot()
      : await fetch('/api/pvp/abyss-loot').then((r) => (r.ok ? r.json() : []));
    if (Array.isArray(res)) return res;
    if (Array.isArray(res?.recentLoot)) return res.recentLoot;
    if (Array.isArray(res?.activeSessionLoot)) return res.activeSessionLoot;
    if (Array.isArray(res?.items)) return res.items;
    if (Array.isArray(res?.lootItems)) return res.lootItems;
    return [];
  } catch {
    return [];
  }
}

async function apiAddAbyssLoot(ctx, payload) {
  if (ctx.api?.addAbyssLoot) return await ctx.api.addAbyssLoot(payload);
  const res = await fetch('/api/pvp/abyss-loot', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return await res.json();
}

async function apiDeleteAbyssLoot(ctx, id) {
  if (ctx?.api?.deleteAbyssLoot) return await ctx.api.deleteAbyssLoot(id);
  const res = await fetch(`/api/pvp/abyss-loot/${encodeURIComponent(id)}`, { method: 'DELETE' });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return await res.json().catch(() => ({}));
}

async function apiStartAbyss(ctx, zone) {
  const body = { zone, characterName: ctx.state?.myCharacter?.name || '' };
  if (ctx.api?.startAbyssSession) return await ctx.api.startAbyssSession(body);
  return await fetch('/api/pvp/abyss/start', {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body)
  }).then((r) => r.json());
}

async function apiStopAbyss(ctx) {
  if (ctx.api?.stopAbyssSession) return await ctx.api.stopAbyssSession();
  return await fetch('/api/pvp/abyss/stop', { method: 'POST' }).then((r) => r.json());
}

async function apiAbyssEvent(ctx, payload) {
  if (ctx.api?.recordAbyssEvent) return await ctx.api.recordAbyssEvent(payload);
  return await fetch('/api/pvp/abyss/event', {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload)
  }).then((r) => r.json());
}

async function apiAddArena(ctx, payload) {
  if (ctx.api?.addArenaMatch) return await ctx.api.addArenaMatch(payload);
  return await fetch('/api/pvp/arena', {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload)
  }).then((r) => r.json());
}

async function apiDeleteArena(ctx, id) {
  if (ctx.api?.deleteArenaMatch) return await ctx.api.deleteArenaMatch(id);
  await fetch(`/api/pvp/arena/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

function extractEnemyKills(active, data) {
  const direct = active?.enemyKills || active?.enemyKillLogs || data?.enemyKills || data?.activeEnemyKills;
  if (Array.isArray(direct) && direct.length > 0) return direct;
  const raw = Array.isArray(active?.recentKills) ? active.recentKills : [];
  return raw
    .filter((s) => !/Death|Gefallen|BOSS/i.test(String(s)))
    .map((line) => {
      const m = String(line).match(/^\[([^\]]+)\]\s*(.+?)\s*\(([^)]+)\)\s*([+-]?[\d.,]+)\s*AP/i);
      if (m) {
        return {
          timestampUtc: m[1],
          targetName: m[2].trim(),
          targetClass: m[3].trim(),
          server: active?.zone || 'Abyss',
          apGained: parseInt(m[4].replace(/[^\d-]/g, ''), 10) || 0
        };
      }
      return { timestampUtc: '', targetName: String(line), targetClass: 'Unknown', server: 'Abyss', apGained: 0 };
    });
}

function extractMobKills(active, data) {
  const list = active?.mobKills || data?.mobKills || data?.activeMobKills;
  return Array.isArray(list) ? list : [];
}

function extractLootItems(active, data) {
  if (Array.isArray(active?.lootItems) && active.lootItems.length > 0) return active.lootItems;
  if (Array.isArray(data?.lootItems) && data.lootItems.length > 0) return data.lootItems;
  if (Array.isArray(data?.recentLoot) && data.recentLoot.length > 0) return data.recentLoot;
  return Array.isArray(ui.lootData) ? ui.lootData : [];
}

function getActiveArenaMatch(data) {
  return data?.activeArenaMatch || data?.diagnostics?.activeArenaMatch || null;
}

const CANONICAL_ABYSS_ARTIFACTS = [
  { key: 'root', ids: [1001, 2001], nameEn: "Reshanta's Root", nameDe: 'Reshantas Wurzel', glyph: '🌿' },
  { key: 'sulfur', ids: [1002, 2002], nameEn: 'Sulfur Tree Island', nameDe: 'Schwefelbaum-Insel', glyph: '🌋' },
  { key: 'siel', ids: [1003, 2003], nameEn: "Siel's Wings", nameDe: 'Siels Flügel', glyph: '🪽' }
];

function normalizeArtifactOwner(raw) {
  if (raw === 1 || raw === '1') return 'Elyos';
  if (raw === 2 || raw === '2') return 'Asmodian';
  const s = String(raw || '').trim().toLowerCase();
  if (s.includes('elyos') || s === 'light') return 'Elyos';
  if (s.includes('asmo') || s === 'dark') return 'Asmodian';
  return 'Neutral';
}

function extractAbyssArtifacts(data) {
  const raw =
    data?.artifacts ??
    data?.abyssArtifacts ??
    data?.artifactHoldings ??
    data?.diagnostics?.artifacts ??
    data?.autoDetect?.artifacts ??
    null;

  const byKey = new Map();
  let updatedUtc = data?.artifactsUpdatedUtc || data?.diagnostics?.artifactsUpdatedUtc || '';
  let hasLive = false;

  const matchCanonical = (idNum, nameStr) => {
    const n = String(nameStr || '').toLowerCase();
    for (const def of CANONICAL_ABYSS_ARTIFACTS) {
      if (idNum && def.ids.includes(Number(idNum))) return def;
      if (def.key === 'root' && (n.includes('root') || n.includes('wurzel'))) return def;
      if (def.key === 'sulfur' && (n.includes('sulfur') || n.includes('schwefel'))) return def;
      if (def.key === 'siel' && (n.includes('siel') || n.includes('wing') || n.includes('flügel'))) return def;
    }
    return null;
  };

  if (Array.isArray(raw) && raw.length > 0) {
    for (const item of raw) {
      if (!item || typeof item !== 'object') continue;
      const idNum = Number(item.artifactId ?? item.id ?? 0);
      const rawName = String(item.name || item.artifactName || '').trim();
      const canon = matchCanonical(idNum, rawName);
      const owner = normalizeArtifactOwner(item.owner ?? item.faction ?? item.ownerName ?? item.ownerId ?? item.holder);
      const key = canon ? canon.key : (rawName ? rawName.toLowerCase() : `art-${idNum}`);
      if (item.updatedUtc || item.timestampUtc) updatedUtc = item.updatedUtc || item.timestampUtc;
      hasLive = true;
      byKey.set(key, {
        id: idNum || canon?.ids?.[0] || 0,
        key,
        nameEn: canon ? canon.nameEn : (rawName || `Artifact #${idNum}`),
        nameDe: canon ? canon.nameDe : (rawName || `Artefakt #${idNum}`),
        glyph: canon ? canon.glyph : '🏛',
        owner,
        layer: Number(item.layer || (idNum >= 2000 ? 2 : 1)) || 1,
        isLive: true
      });
    }
  } else if (raw && typeof raw === 'object') {
    for (const [k, v] of Object.entries(raw)) {
      const idNum = /^\d+$/.test(k) ? Number(k) : Number(v?.artifactId ?? v?.id ?? 0);
      const rawName = typeof v === 'object' && v ? (v.name || k) : k;
      const canon = matchCanonical(idNum, rawName);
      const owner = normalizeArtifactOwner(typeof v === 'object' && v ? (v.owner ?? v.faction ?? v.ownerName ?? v.ownerId) : v);
      const key = canon ? canon.key : k.toLowerCase();
      hasLive = true;
      byKey.set(key, {
        id: idNum || canon?.ids?.[0] || 0,
        key,
        nameEn: canon ? canon.nameEn : rawName,
        nameDe: canon ? canon.nameDe : rawName,
        glyph: canon ? canon.glyph : '🏛',
        owner,
        layer: Number(v?.layer || (idNum >= 2000 ? 2 : 1)) || 1,
        isLive: true
      });
    }
  }

  const list = CANONICAL_ABYSS_ARTIFACTS.map((def) => {
    if (byKey.has(def.key)) return byKey.get(def.key);
    return {
      id: def.ids[0],
      key: def.key,
      nameEn: def.nameEn,
      nameDe: def.nameDe,
      glyph: def.glyph,
      owner: 'Neutral',
      layer: 1,
      isLive: false
    };
  });

  // Include any additional live artifacts beyond the 3 canonical ones
  for (const [k, entry] of byKey.entries()) {
    if (!CANONICAL_ABYSS_ARTIFACTS.some((d) => d.key === k)) {
      list.push(entry);
    }
  }

  return { items: list, hasLive, updatedUtc };
}

function getAbyssMatchup0x400A(data) {
  const raw =
    data?.abyssMatchup ||
    data?.liveMatchup ||
    data?.matchup ||
    data?.diagnostics?.abyssMatchup ||
    data?.autoDetect?.abyssMatchup ||
    null;

  const sourceStr = String(
    raw?.source ||
    data?.abyssMatchupSource ||
    data?.detectedOpponentSource ||
    data?.diagnostics?.matchupSource ||
    data?.autoDetect?.matchupSource ||
    ''
  ).toLowerCase();

  const serversArr = Array.isArray(raw?.servers)
    ? raw.servers
    : Array.isArray(raw)
      ? raw
      : Array.isArray(data?.abyssMatchupServers)
        ? data.abyssMatchupServers
        : [];

  let serverA = String(raw?.serverA || raw?.homeServer || raw?.myServer || '').trim();
  let serverB = String(raw?.serverB || raw?.opponentServer || raw?.enemyServer || '').trim();

  if ((!serverA || !serverB) && serversArr.length >= 2) {
    serverA = serverA || String(serversArr[0]?.serverName || serversArr[0]?.name || (serversArr[0]?.serverId ? `#${serversArr[0].serverId}` : '')).trim();
    serverB = serverB || String(serversArr[1]?.serverName || serversArr[1]?.name || (serversArr[1]?.serverId ? `#${serversArr[1].serverId}` : '')).trim();
  }

  const isLive0x400A = Boolean(
    sourceStr.includes('400a') ||
    sourceStr.includes('packet') ||
    raw?.fromPacket0x400A ||
    raw?.isLivePacket ||
    data?.diagnostics?.abyssMatchup0x400ASeen ||
    (serversArr.length >= 2)
  );

  const label = serverA && serverB ? `${serverA} ⚔ ${serverB}` : (serverB || serverA || '');
  return {
    isLive0x400A,
    label,
    serverA,
    serverB,
    updatedUtc: raw?.updatedUtc || raw?.timestampUtc || ''
  };
}

function getLiveLoot0x561EStats(data, lootItems) {
  const packetCount = Number(
    data?.diagnostics?.liveLootPackets ??
    data?.diagnostics?.lootPacketsDecoded ??
    data?.stats?.liveLootPackets ??
    0
  );
  const autoLootItems = (Array.isArray(lootItems) ? lootItems : []).filter((it) =>
    /0x561|live|npcap|packet|auto/i.test(String(it?.source || ''))
  ).length;
  return {
    count: Math.max(packetCount, autoLootItems),
    active: packetCount > 0 || autoLootItems > 0
  };
}

function getDetectedOpponentServer(data) {
  const name =
    data?.detectedOpponentServerName ||
    data?.diagnostics?.detectedOpponentServerName ||
    data?.autoDetect?.detectedOpponentServerName ||
    data?.detectedOpponentServer ||
    data?.diagnostics?.detectedOpponentServer ||
    data?.autoDetect?.detectedOpponentServer ||
    '';
  const id = Number(
    data?.detectedOpponentServerId ??
    data?.diagnostics?.detectedOpponentServerId ??
    data?.autoDetect?.detectedOpponentServerId ??
    0
  );
  return { name: String(name || '').trim(), id };
}

function getOfficialAbyssOpponentFallback(ctx) {
  const me = ctx?.state?.myCharacter;
  const activeRoster = (ctx?.state?.roster || []).find((r) => r.isActive);
  const mySrvName = String(me?.serverName || me?.profile?.server || activeRoster?.serverName || ctx?.state?.settings?.defaultServer || '').trim();
  const mySrvId = Number(me?.serverId || me?.profile?.serverId || activeRoster?.serverId || 0);
  const servers = Array.isArray(ctx?.state?.servers) ? ctx.state.servers : [];
  const srvObj = servers.find((s) =>
    (mySrvId > 0 && Number(s.id || 0) === mySrvId) ||
    (mySrvName && String(s.name || '').trim().toLowerCase() === mySrvName.toLowerCase())
  );
  const opponentName = String(srvObj?.pairedWith || '').trim();
  return {
    myServerName: srvObj?.name || mySrvName,
    opponentName
  };
}

function extractSpottedEnemyPlayers(data, ctx) {
  const raw =
    data?.spottedEnemyPlayers ||
    data?.diagnostics?.spottedEnemyPlayers ||
    data?.autoDetect?.spottedEnemyPlayers ||
    [];
  if (!Array.isArray(raw)) return [];
  const defaultRegion = String(ctx?.state?.myCharacter?.region || ctx?.state?.settings?.defaultRegion || 'eu').toLowerCase();
  return raw
    .filter((p) => p && (p.name || p.playerName))
    .map((p) => ({
      entityId: p.entityId || 0,
      characterId: p.characterId || p.id || '',
      name: String(p.name || p.playerName || '').trim(),
      className: String(p.className || p.jobName || 'Unknown').trim() || 'Unknown',
      classIconUrl: p.classIconUrl || '',
      serverId: Number(p.serverId || 0),
      serverName: String(p.serverName || p.server || (p.serverId ? `#${p.serverId}` : 'Abyss')).trim(),
      region: String(p.region || defaultRegion).toLowerCase(),
      isHostile: Boolean(p.isHostile ?? p.isHostileFaction ?? true),
      isCrossServer: Boolean(p.isCrossServer ?? p.differentServer ?? p.isHostile ?? true),
      lastSeenUtc: p.lastSeenUtc || p.seenUtc || p.timestampUtc || ''
    }));
}

async function inspectPlayerInArmory(ctx, { name, serverId = 0, region = '', characterId = '' }) {
  const t = getT(ctx);
  const cleanName = String(name || '').trim();
  if (!cleanName || typeof ctx?.navigate !== 'function') return;

  const reg = String(region || ctx.state?.myCharacter?.region || ctx.state?.settings?.defaultRegion || 'eu').toLowerCase();
  const srv = Number(serverId || 0);

  // If we already have a real PlayNC characterId, jump directly
  if (characterId && !String(characterId).startsWith('ek-') && !/^\d+$/.test(String(characterId))) {
    ctx.navigate('armory', { characterId, serverId: srv || '', region: reg });
    return;
  }

  ui.inspectingPlayer = cleanName;
  try {
    if (ctx.api?.searchArmory) {
      const res = await ctx.api.searchArmory({
        keyword: cleanName,
        region: reg,
        serverId: srv > 0 ? String(srv) : '',
        live: true
      });
      const list = Array.isArray(res?.results) ? res.results : (Array.isArray(res) ? res : []);
      const exact = list.find((c) =>
        String(c?.name || '').trim().toLowerCase() === cleanName.toLowerCase() &&
        (!srv || Number(c?.serverId || 0) === srv)
      ) || list.find((c) => String(c?.name || '').trim().toLowerCase() === cleanName.toLowerCase()) || list[0];

      if (exact?.id) {
        ctx.navigate('armory', {
          characterId: exact.id,
          serverId: exact.serverId || srv || '',
          region: exact.region || reg
        });
        return;
      }
    }
  } catch {
    // Fall back to Armory quick search below
  } finally {
    ui.inspectingPlayer = '';
  }

  // Fallback: open Armory pre-populated with this player's name
  if (ctx.state) {
    ctx.state.armoryQuickSearch = cleanName;
  }
  ctx.notify?.(
    t(`Suche ${cleanName} in der Armory…`, `Searching ${cleanName} in Armory…`),
    'info',
    2200
  );
  ctx.navigate('armory', { serverId: srv || '', region: reg });
}

function getSessionMobKillsCount(s) {
  const arr = Array.isArray(s?.mobKills) ? s.mobKills : [];
  const fromArr = arr.reduce((a, m) => a + Number(m?.killCount || m?.count || 1), 0);
  return Math.max(Number(s?.mobKillsCount || 0), fromArr);
}

function getSessionBossKillsCount(s) {
  const arr = Array.isArray(s?.mobKills) ? s.mobKills : [];
  return arr.filter((m) => Boolean(m?.isBoss)).reduce((a, m) => a + Number(m?.killCount || m?.count || 1), 0);
}

function getSessionLootKinah(s) {
  const arr = Array.isArray(s?.lootItems) ? s.lootItems : [];
  const fromArr = arr.reduce((a, it) => a + Number(it?.estimatedKinah || 0) * Math.max(1, Number(it?.quantity || 1)), 0);
  return Math.max(Number(s?.totalLootKinah || 0), fromArr);
}

function isEmptyOrLegacySession(s) {
  if (!s) return true;
  const kills = Number(s.kills || 0);
  const deaths = Number(s.deaths || 0);
  const assists = Number(s.assists || 0);
  const ap = Number(s.abyssPointsGained || 0);
  const mobs = getSessionMobKillsCount(s);
  const bosses = getSessionBossKillsCount(s);
  const lootCnt = Array.isArray(s.lootItems) ? s.lootItems.length : 0;
  const kinah = getSessionLootKinah(s);
  return kills === 0 && deaths === 0 && assists === 0 && ap === 0 && mobs === 0 && bosses === 0 && lootCnt === 0 && kinah === 0;
}

function computeSummary(data) {
  const active = data?.activeAbyssSession || null;
  const sessions = Array.isArray(data?.abyssSessions) ? data.abyssSessions : [];
  const matches = Array.isArray(data?.arenaMatches) ? data.arenaMatches : [];

  const allSessions = active ? [active, ...sessions.filter((s) => s && s.id !== active.id)] : sessions.filter(Boolean);
  let totalKills = 0, totalDeaths = 0, totalAssists = 0, totalAp = 0, totalMobs = 0, totalBosses = 0, totalKinah = 0;
  for (const s of allSessions) {
    totalKills += Number(s.kills || 0);
    totalDeaths += Number(s.deaths || 0);
    totalAssists += Number(s.assists || 0);
    totalAp += Number(s.abyssPointsGained || 0);
    totalMobs += getSessionMobKillsCount(s);
    totalBosses += getSessionBossKillsCount(s);
    totalKinah += getSessionLootKinah(s);
  }
  totalMobs = Math.max(totalMobs, Number(data?.stats?.totalMobKills || 0));
  totalBosses = Math.max(totalBosses, Number(data?.stats?.totalBossKills || 0));
  totalKinah = Math.max(totalKinah, Number(data?.stats?.totalLootKinah || 0));

  let wins = 0, losses = 0, draws = 0, netRating = 0;
  const byClass = new Map();
  for (const m of matches) {
    if (!m) continue;
    const r = (m.result || '').toLowerCase();
    if (r === 'win') wins++;
    else if (r === 'loss') losses++;
    else draws++;
    netRating += Number(m.ratingDelta || 0);

    const cls = m.opponentClass || 'Unknown';
    const cur = byClass.get(cls) || { className: cls, wins: 0, losses: 0, draws: 0, total: 0 };
    cur.total++;
    if (r === 'win') cur.wins++;
    else if (r === 'loss') cur.losses++;
    else cur.draws++;
    byClass.set(cls, cur);
  }

  const matchups = [...byClass.values()]
    .map((x) => ({ ...x, winrate: x.total > 0 ? (x.wins / x.total) * 100 : 0 }))
    .sort((a, b) => b.winrate - a.winrate || b.total - a.total);

  return {
    totalKills, totalDeaths, totalAssists, totalAp, totalMobs, totalBosses, totalKinah,
    wins, losses, draws, netRating,
    winrate: matches.length > 0 ? (wins / matches.length) * 100 : 0,
    bestMatchup: matchups[0] || null,
    worstMatchup: matchups.length > 1 ? matchups[matchups.length - 1] : null,
    matchups
  };
}

// ==================== AUTO-DETECTION SENSOR BANNER ====================

function renderSensorBanner(data, ctx) {
  const t = getT(ctx);
  const isEn = ctx.state?.settings?.language === 'en';
  const diag = data?.diagnostics || {};
  const auto = data?.autoDetect || {};
  const stats = data?.stats || {};
  const combat = ctx.state?.combat || {};
  const activeArena = getActiveArenaMatch(data);
  const oppServer = getDetectedOpponentServer(data);
  const matchup400a = getAbyssMatchup0x400A(data);
  const officialFallback = getOfficialAbyssOpponentFallback(ctx);
  const lootItems = extractLootItems(data?.activeAbyssSession || null, data);
  const liveLootInfo = getLiveLoot0x561EStats(data, lootItems);

  const npcapActive = diag.npcapActive ?? (combat.mode === 'npcap' && Boolean(combat.active));
  const streamSynced = diag.streamSynced ?? Boolean(combat.streamSynchronized);
  const captureMode = String(diag.captureMode || combat.mode || 'idle').toLowerCase();

  let sensorStateLabel = t('Standby (Bereit)', 'Standby (Idle)');
  let sensorBadgeClass = 'badge-idle';
  let sensorDotClass = 'dot-maintenance';
  let borderCol = 'rgba(148,163,184,0.28)';

  if (npcapActive && streamSynced) {
    sensorStateLabel = t('Aktiv / Synchronisiert', 'Active / Synced');
    sensorBadgeClass = 'badge-live live-pulse';
    sensorDotClass = 'dot-online';
    borderCol = 'rgba(34,197,94,0.52)';
  } else if (npcapActive) {
    sensorStateLabel = t('Aktiv · Warte auf Spielstream', 'Active · Listening for Game');
    sensorBadgeClass = 'badge-accent';
    sensorDotClass = 'dot-busy';
    borderCol = 'rgba(56,189,248,0.48)';
  } else if (captureMode === 'simulator') {
    sensorStateLabel = t('Simulator-Modus', 'Simulator Mode');
    sensorBadgeClass = 'badge-sim live-pulse';
    sensorDotClass = 'dot-busy';
    borderCol = 'rgba(168,85,247,0.48)';
  }

  const playersSpotted = Number(diag.playersSpottedCount ?? diag.knownPlayerEntitiesCount ?? auto.hostilePlayersSeen ?? 0);
  const knownPlayers = Number(diag.knownPlayerEntitiesCount ?? playersSpotted);
  const pvpHits = Number(diag.pvpHitsDetected ?? stats.pvpHitsDetected ?? stats.liveCombatHitsObserved ?? 0);
  const abyssMobs = Number(diag.abyssMobsSeen ?? auto.abyssMobsSeen ?? 0);
  const lastReason = diag.lastAutoDetectReason || auto.lastSignalReason || '';
  const lastRel = fmtRelativeTime(auto.lastSignalUtc, isEn);

  return `
    <div class="card" style="padding:11px 14px;margin-bottom:14px;border-color:${borderCol};background:linear-gradient(100deg,rgba(15,23,42,0.94),rgba(11,18,34,0.9));">
      <div class="flex-between flex-wrap" style="gap:10px;align-items:center;">
        <div class="flex-wrap" style="gap:8px;align-items:center;">
          <span class="badge ${sensorBadgeClass}">
            <span class="dot ${sensorDotClass}"></span>
            📡 Npcap PvP Sensor: ${sensorStateLabel}
          </span>
          ${auto.inAbyss ? `<span class="badge badge-danger" style="font-size:0.7rem;">🌌 ${esc(auto.currentZone || 'Abyss')}</span>` : ''}
          ${matchup400a.isLive0x400A && (matchup400a.label || oppServer.name) ? `
            <span class="badge badge-live" style="font-size:0.72rem;font-weight:700;box-shadow:0 0 12px rgba(34,197,94,0.22);" title="${t('Live Abyss Server-Matchup direkt aus Spiel-Paket 0x400A', 'Live Abyss server matchup decoded directly from game packet 0x400A')}">
              🟢 0x400A ${t('Abyss Matchup', 'Abyss Matchup')}: <strong style="color:#fff;margin-left:3px;">${esc(matchup400a.label || oppServer.name)}</strong>
            </span>` : oppServer.name ? `
            <span class="badge" style="background:rgba(245,158,11,0.16);color:#fbbf24;border:1px solid rgba(245,158,11,0.58);font-size:0.72rem;font-weight:700;" title="${t('Automatisch per 0x3645 Spieler-Paket erkannt', 'Auto-detected via live 0x3645 player sighting packet')}">
              ⚔ ${t('Erkannter Abyss-Gegner', 'Detected Abyss Opponent')}: <strong style="color:#fff;margin-left:3px;">${esc(oppServer.name)}</strong>
            </span>` : officialFallback.opponentName ? `
            <span class="badge" style="background:rgba(56,189,248,0.14);color:#7dd3fc;border:1px solid rgba(56,189,248,0.45);font-size:0.72rem;font-weight:700;" title="${t('Offizielle Season-2 Abyss-Paarung für deinen Server', 'Official Season 2 Abyss pairing for your active server')}">
              ⚔ ${t('Abyss-Gegner', 'Abyss Opponent')}: <strong style="color:#fff;margin-left:3px;">${esc(officialFallback.myServerName ? `${officialFallback.myServerName} vs ${officialFallback.opponentName}` : officialFallback.opponentName)}</strong>
            </span>` : ''}
          <span class="badge ${liveLootInfo.active ? 'badge-live' : (npcapActive && streamSynced ? 'badge-accent' : 'badge-idle')}" style="font-size:0.7rem;" title="${t('Automatische Live-Beute-Erkennung per Npcap Paket 0x561E', 'Automatic live loot drop detection via Npcap packet 0x561E')}">
            🎁 ${t('Live Loot (0x561E)', 'Live Loot (0x561E)')}${liveLootInfo.count > 0 ? `: <strong>${liveLootInfo.count}</strong>` : (npcapActive && streamSynced ? ` · ${t('Aktiv', 'Armed')}` : '')}
          </span>
          ${activeArena ? `
            <button type="button" class="badge badge-live live-pulse" data-jump-arena style="cursor:pointer;border:1px solid rgba(34,197,94,0.65);">
              ⚔ ${t('Live Arena vs', 'Live Arena vs')} ${esc(activeArena.opponentName || t('Gegner', 'Opponent'))} →
            </button>` : ''}
        </div>
        <div class="flex-wrap mono" style="gap:7px;font-size:0.74rem;align-items:center;">
          <span class="pill" title="${t(`Bekannte Spieler-Entities: ${knownPlayers}`, `Known Player Entities: ${knownPlayers}`)}">
            👥 ${t('Spieler erkannt', 'Players Spotted')}: <strong style="color:#38bdf8;">${playersSpotted}</strong>
          </span>
          <span class="pill">
            ⚔ ${t('PvP-Treffer', 'PvP Hits Detected')}: <strong style="color:#f59e0b;">${fmtNum(ctx, pvpHits)}</strong>
          </span>
          ${abyssMobs > 0 ? `<span class="pill">👹 ${t('Abyss-Mobs', 'Abyss Mobs')}: <strong style="color:#c084fc;">${abyssMobs}</strong></span>` : ''}
          <span class="pill" style="max-width:290px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;" title="${esc(lastReason || t('Noch kein Signal', 'Awaiting signal'))}">
            ⚡ ${t('Letztes Signal', 'Last Signal')}: <strong style="color:${lastReason ? '#4ade80' : '#94a3b8'};">${esc(lastReason || t('Warte auf PvP/Abyss…', 'Watching PvP/Abyss…'))}</strong>${lastRel ? ` <span class="muted">(${esc(lastRel)})</span>` : ''}
          </span>
          ${ctx.state?.combatStreamStatus === 'connected' ? `<span style="color:#4ade80;font-size:0.68rem;font-weight:700;" title="Live SSE Stream">● SSE</span>` : ''}
        </div>
      </div>
    </div>
  `;
}

// ==================== ABYSS SESSION PANEL ====================

function renderSpottedEnemiesCard(data, ctx) {
  const t = getT(ctx);
  const isEn = ctx.state?.settings?.language === 'en';
  const spotted = extractSpottedEnemyPlayers(data, ctx);
  const oppServer = getDetectedOpponentServer(data);
  const officialFallback = getOfficialAbyssOpponentFallback(ctx);
  const effectiveOppName = oppServer.name || officialFallback.opponentName;

  return `
    <div class="card" style="border-color:${spotted.length > 0 ? 'rgba(245,158,11,0.45)' : 'var(--border-subtle)'};">
      <div class="card-header">
        <div>
          <h3 class="card-title">👁 ${t('Live gesichtete feindliche Spieler (0x3645)', 'Live Spotted Enemy Players (0x3645)')} (${spotted.length})</h3>
          <p class="card-subtitle">${t('Echtzeit-Erkennung anderer Server & Fraktionen im Abyss — 1-Klick Armory-Inspektion.', 'Real-time cross-server & hostile faction sightings via Npcap — 1-click Armory inspect.')}</p>
        </div>
        ${effectiveOppName ? `
          <span class="badge" style="background:rgba(245,158,11,0.16);color:#fbbf24;border:1px solid rgba(245,158,11,0.52);font-size:0.72rem;">
            ⚔ ${t('Gegner-Server', 'Opponent Server')}: <strong>${esc(effectiveOppName)}</strong>
          </span>` : ''}
      </div>

      ${spotted.length === 0
        ? `<div class="empty-state" style="padding:16px 12px;">
            ${t('Noch keine feindlichen Spieler per Npcap (0x3645) gesichtet. Sobald Gegner in Reichweite erscheinen, werden sie hier mit Klasse, Server & Armory-Button gelistet.', 'No enemy players spotted via Npcap (0x3645) yet. As soon as hostile/cross-server players enter range, they appear here with Class icon, Server & 1-click Armory inspect.')}
          </div>`
        : `<div class="table-wrap">
            <table class="table">
              <thead>
                <tr>
                  <th>${t('Spieler', 'Player')}</th>
                  <th>${t('Klasse', 'Class')}</th>
                  <th>${t('Server', 'Server')}</th>
                  <th>${t('Zuletzt gesehen', 'Last Seen')}</th>
                  <th style="text-align:right;">Armory</th>
                </tr>
              </thead>
              <tbody>
                ${spotted.slice(0, 20).map((p) => {
                  const col = getClassColor(ctx, p.className);
                  const rel = fmtRelativeTime(p.lastSeenUtc, isEn) || t('gerade eben', 'just now');
                  const busy = ui.inspectingPlayer && ui.inspectingPlayer.toLowerCase() === p.name.toLowerCase();
                  return `
                    <tr>
                      <td>
                        <div class="flex gap-sm" style="align-items:center;">
                          <strong>${esc(p.name)}</strong>
                          ${p.isHostile ? `<span class="badge badge-danger" style="font-size:0.6rem;padding:1px 5px;">${t('FEIND', 'HOSTILE')}</span>` : `<span class="pill" style="font-size:0.6rem;padding:1px 5px;">${t('CROSS-SERVER', 'CROSS-SERVER')}</span>`}
                        </div>
                      </td>
                      <td>
                        <span style="display:inline-flex;align-items:center;gap:6px;">
                          ${renderClassImg(p.className, 19, ctx, p.classIconUrl)}
                          <span style="color:${col};font-weight:700;font-size:0.8rem;">${esc(p.className)}</span>
                        </span>
                      </td>
                      <td>
                        <span class="pill" style="font-size:0.74rem;border-color:rgba(245,158,11,0.45);color:#fde68a;">🌐 ${esc(p.serverName)}</span>
                      </td>
                      <td class="mono muted" style="font-size:0.76rem;">${esc(rel)}</td>
                      <td style="text-align:right;">
                        <button type="button" class="btn btn-primary btn-sm"
                          data-pvp-inspect="${esc(p.name)}"
                          data-pvp-server-id="${p.serverId || ''}"
                          data-pvp-region="${esc(p.region)}"
                          data-pvp-char-id="${esc(p.characterId || '')}"
                          ${busy ? 'disabled' : ''}>
                          🛡 ${busy ? t('Öffne…', 'Opening…') : t('Inspizieren', 'Inspect')}
                        </button>
                      </td>
                    </tr>`;
                }).join('')}
              </tbody>
            </table>
          </div>`}
    </div>
  `;
}

function renderAbyssArtifactsStrip(data, ctx) {
  const t = getT(ctx);
  const isEn = ctx.state?.settings?.language === 'en';
  const { items, hasLive, updatedUtc } = extractAbyssArtifacts(data);
  const rel = fmtRelativeTime(updatedUtc, isEn);

  const ownerBadge = (owner) => {
    if (owner === 'Elyos') {
      return `<span class="badge badge-elyos" style="font-size:0.7rem;padding:2px 8px;">☀ Elyos</span>`;
    }
    if (owner === 'Asmodian') {
      return `<span class="badge badge-asmodian" style="font-size:0.7rem;padding:2px 8px;">☽ Asmodian</span>`;
    }
    return `<span class="badge" style="background:rgba(148,163,184,0.14);color:#cbd5e1;border:1px solid rgba(148,163,184,0.34);font-size:0.7rem;padding:2px 8px;">◇ ${t('Neutral / Offen', 'Neutral / Unclaimed')}</span>`;
  };

  const ownerBorder = (owner) => {
    if (owner === 'Elyos') return 'rgba(251,191,36,0.48)';
    if (owner === 'Asmodian') return 'rgba(167,139,250,0.48)';
    return 'rgba(148,163,184,0.22)';
  };

  return `
    <div class="card" style="padding:11px 14px;border-color:${hasLive ? 'rgba(56,189,248,0.42)' : 'var(--border-subtle)'};">
      <div class="flex-between flex-wrap" style="gap:8px;margin-bottom:9px;align-items:center;">
        <div class="flex gap-sm flex-wrap" style="align-items:center;">
          <h3 class="card-title" style="font-size:0.9rem;margin:0;">🏛 ${t('Abyss Artefakt-Besitz', 'Abyss Artifact Holdings')}</h3>
          <span class="badge ${hasLive ? 'badge-live' : 'badge-idle'}" style="font-size:0.67rem;">
            ${hasLive
              ? `🟢 Live (0xE305 / 0xE307)${rel ? ` · ${esc(rel)}` : ''}`
              : `📡 ${t('Warte auf Abyss-Map (0xE305 / 0xE307)', 'Awaiting Abyss Map (0xE305 / 0xE307)')}`}
          </span>
        </div>
        <span class="muted" style="font-size:0.73rem;">
          ${t('Aktualisiert automatisch beim Betreten des Abyss oder Öffnen der Abyss-Karte', 'Updates automatically on Abyss entry or opening the Abyss Map')}
        </span>
      </div>
      <div class="grid-3" style="gap:8px;">
        ${items.map((art) => `
          <div class="panel flex-between" style="padding:8px 11px;gap:8px;border-color:${ownerBorder(art.owner)};">
            <div style="min-width:0;">
              <div style="font-weight:700;font-size:0.84rem;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">
                ${art.glyph} ${esc(isEn ? art.nameEn : art.nameDe)}
              </div>
              <div class="muted mono" style="font-size:0.68rem;">
                ${art.id ? `#${art.id} · ` : ''}${t('Ebene', 'Layer')} ${art.layer || 1}
              </div>
            </div>
            ${ownerBadge(art.owner)}
          </div>
        `).join('')}
      </div>
    </div>
  `;
}

function renderAbyssPanel(data, ctx) {
  const t = getT(ctx);
  const isEn = ctx.state?.settings?.language === 'en';
  const active = data?.activeAbyssSession || null;
  const allHistory = (Array.isArray(data?.abyssSessions) ? data.abyssSessions : []).filter((s) => s && !s.active);
  const emptyLegacyCount = allHistory.filter((s) => isEmptyOrLegacySession(s)).length;
  const history = ui.showEmptySessions ? allHistory : allHistory.filter((s) => !isEmptyOrLegacySession(s));

  const diag = data?.diagnostics || {};
  const combat = ctx.state?.combat || {};
  const npcapActive = Boolean(diag.npcapActive ?? (combat.mode === 'npcap' && Boolean(combat.active)));
  const streamSynced = Boolean(diag.streamSynced ?? Boolean(combat.streamSynchronized));
  const matchup400a = getAbyssMatchup0x400A(data);
  const oppServer = getDetectedOpponentServer(data);
  const officialFallback = getOfficialAbyssOpponentFallback(ctx);
  const matchupDisplay = matchup400a.label
    || (officialFallback.myServerName && (oppServer.name || officialFallback.opponentName)
        ? `${officialFallback.myServerName} vs ${oppServer.name || officialFallback.opponentName}`
        : (oppServer.name || officialFallback.opponentName || ''));

  const enemyKills = extractEnemyKills(active, data);
  const mobKills = extractMobKills(active, data);
  const lootItems = extractLootItems(active, data);
  const totalMobCount = active ? getSessionMobKillsCount(active) : mobKills.reduce((acc, m) => acc + Number(m.killCount || m.count || 1), 0);
  const totalBossCount = active ? getSessionBossKillsCount(active) : mobKills.filter((m) => Boolean(m?.isBoss)).reduce((acc, m) => acc + Number(m.killCount || m.count || 1), 0);
  const totalLootKinah = Math.max(Number(active?.totalLootKinah || 0), lootItems.reduce((acc, it) => acc + Number(it?.estimatedKinah || 0) * Math.max(1, Number(it?.quantity || 1)), 0));
  const activeDur = active ? sessionDurationSec(active) : 0;
  const apPerHour = active && activeDur >= 10
    ? Math.round((Number(active.abyssPointsGained || 0) / activeDur) * 3600)
    : 0;

  return `
    <div class="stack gap-md">
      ${active ? `
        <div class="card" style="border-color:rgba(239,68,68,0.55);background:linear-gradient(135deg, rgba(239,68,68,0.11), rgba(15,23,42,0.92));">
          <div class="flex-between flex-wrap" style="margin-bottom:10px;gap:8px;">
            <div class="flex-wrap" style="gap:8px;align-items:center;">
              <span class="badge badge-danger live-pulse">● ${t('AKTIVE ABYSS-SESSION', 'ACTIVE ABYSS SESSION')}</span>
              <strong style="font-size:1.02rem;">${esc(active.zone || 'Reshanta (Abyss)')}</strong>
              ${active.autoStarted
                ? `<span class="badge badge-live" style="font-size:0.68rem;">🤖 ${t('Auto-Gestartet', 'Auto-Started')}</span>`
                : `<span class="pill" style="font-size:0.68rem;">✋ ${t('Manuell', 'Manual')}</span>`}
              ${active.autoDetectReason ? `<span class="pill" style="font-size:0.68rem;color:#7dd3fc;border-color:rgba(56,189,248,0.4);" title="${t('Auto-Erkennungsgrund', 'Auto-detect reason')}">⚡ ${esc(active.autoDetectReason)}</span>` : ''}
              ${matchupDisplay ? `<span class="badge badge-accent" style="font-size:0.68rem;">⚔ ${esc(matchupDisplay)}</span>` : ''}
              ${active.characterName ? `<span class="pill">${esc(active.characterName)}</span>` : ''}
            </div>
            <div class="flex gap-sm">
              <span class="pill mono" data-abyss-live-timer style="color:#4ade80;font-weight:800;">⏱ ${fmtDur(ctx, activeDur)}</span>
              <button type="button" class="btn btn-danger btn-sm" data-abyss-stop>■ ${t('Session beenden', 'Stop Session')}</button>
            </div>
          </div>

          <div class="stat-grid" style="margin-bottom:12px;">
            <div class="stat-box">
              <div class="stat-label">${t('Feind-Kills', 'Enemy Kills')}</div>
              <div class="stat-value" style="color:#4ade80;">${active.kills || 0}</div>
              <div class="text-muted mono" style="font-size:0.7rem;">${t('Assists', 'Assists')}: ${active.assists || 0}</div>
            </div>
            <div class="stat-box">
              <div class="stat-label">${t('Tode', 'Deaths')}</div>
              <div class="stat-value" style="color:#ef4444;">${active.deaths || 0}</div>
              <div class="text-muted mono" style="font-size:0.7rem;">K/D: ${kdRatio(active.kills, active.deaths)}</div>
            </div>
            <div class="stat-box">
              <div class="stat-label">${t('Mob / Boss Kills', 'Mob / Boss Kills')}</div>
              <div class="stat-value" style="color:#38bdf8;">${totalMobCount}${totalBossCount > 0 ? ` <span style="font-size:0.76rem;color:#f87171;">(${totalBossCount} Boss)</span>` : ''}</div>
            </div>
            <div class="stat-box">
              <div class="stat-label">${t('Loot & Kinah', 'Loot & Kinah')}</div>
              <div class="stat-value" style="color:#fde047;">${lootItems.length}</div>
              <div class="text-muted mono" style="font-size:0.7rem;">${fmtNum(ctx, totalLootKinah)} Kinah</div>
            </div>
            <div class="stat-box">
              <div class="stat-label">${t('AP erhalten', 'AP Gained')}</div>
              <div class="stat-value" style="color:#f59e0b;">+${fmtNum(ctx, active.abyssPointsGained || 0)}</div>
              ${apPerHour > 0 ? `<div class="text-muted mono" style="font-size:0.7rem;">~${fmtNum(ctx, apPerHour)} AP/h</div>` : ''}
            </div>
          </div>

          <div class="panel" style="padding:10px 12px;">
            <div class="form-row" style="align-items:end;">
              <div class="form-group">
                <label class="form-label">${t('Gegner-Name (optional)', 'Enemy Name (optional)')}</label>
                <input class="input" data-abyss-target value="${esc(ui.quickTarget)}" placeholder="${t('z.B. ElyosRanger', 'e.g. ElyosRanger')}" />
              </div>
              <div class="form-group">
                <label class="form-label">${t('Klasse', 'Class')}</label>
                <select class="select" data-abyss-class>
                  ${AION2_CLASSES.map((c) => `<option value="${c}" ${ui.quickClass === c ? 'selected' : ''}>${c}</option>`).join('')}
                </select>
              </div>
              <div class="form-group">
                <label class="form-label">AP (+/-)</label>
                <input class="input mono" type="number" data-abyss-ap value="${Number(ui.quickAp || 0)}" />
              </div>
              <div class="flex gap-sm" style="flex-wrap:wrap;">
                <button type="button" class="btn btn-success btn-sm" data-abyss-ev="kill">+ Kill</button>
                <button type="button" class="btn btn-sm" data-abyss-ev="assist">+ Assist</button>
                <button type="button" class="btn btn-danger btn-sm" data-abyss-ev="death">+ ${t('Tod', 'Death')}</button>
              </div>
            </div>
          </div>
        </div>
      ` : `
        <div class="card" style="border-color:${npcapActive && streamSynced ? 'rgba(56,189,248,0.45)' : 'var(--border-subtle)'};">
          <div class="flex-between flex-wrap" style="gap:10px;">
            <div>
              <div class="flex gap-sm flex-wrap" style="align-items:center;margin-bottom:4px;">
                <h3 class="card-title" style="margin:0;">🌌 ${t('Live Abyss-Session', 'Live Abyss Session')}</h3>
                ${npcapActive && streamSynced
                  ? `<span class="badge badge-live">📡 ${t('Npcap aktiv · Warte auf Abyss-Eintritt', 'Npcap Active · Waiting for Abyss Entry')}</span>`
                  : npcapActive
                    ? `<span class="badge badge-accent">📡 ${t('Npcap aktiv · Warte auf Spielstream', 'Npcap Active · Listening for Game')}</span>`
                    : `<span class="badge badge-idle">⏸ ${t('Npcap Standby', 'Npcap Standby')}</span>`}
                ${matchupDisplay ? `<span class="pill" style="font-size:0.72rem;color:#7dd3fc;border-color:rgba(56,189,248,0.42);">⚔ ${esc(matchupDisplay)}</span>` : ''}
              </div>
              <p class="card-subtitle">
                ${npcapActive && streamSynced
                  ? t('Npcap überwacht AION2.exe live — betritt Reshanta / Abyss (0xE305) oder triff feindliche Spieler, um die Session automatisch zu starten, oder starte sie hier manuell.', 'Npcap is monitoring AION2.exe live — enter Reshanta / Abyss (0xE305) or encounter hostile players to auto-start, or start manually here.')
                  : t('Startet & stoppt automatisch beim Betreten/Verlassen von Abyss-Zonen (Reshanta / Sky Fortress / Core / Feind-Spieler) oder manuell hier.', 'Auto-starts & auto-stops on Abyss zone entry/exit (Reshanta / Sky Fortress / Core / Hostile Players), or start manually here.')}
              </p>
            </div>
            <div class="flex-wrap">
              <select class="select" data-abyss-zone style="width:auto;min-width:210px;">
                ${ABYSS_ZONES.map((z) => `<option value="${esc(z)}" ${ui.startZone === z ? 'selected' : ''}>${esc(z)}</option>`).join('')}
              </select>
              <button type="button" class="btn btn-primary btn-cta" data-abyss-start>▶ ${t('Abyss-Session starten', 'Start Abyss Session')}</button>
            </div>
          </div>
        </div>
      `}

      <!-- Live Abyss Artifact Holdings Strip (0xE305 / 0xE307) -->
      ${renderAbyssArtifactsStrip(data, ctx)}

      <!-- Live Spotted Enemy Players (0x3645) with 1-Click Armory Inspect -->
      ${renderSpottedEnemiesCard(data, ctx)}

      <!-- 2-Column Live Telemetry: Enemy Player Kills Table + Mob Kills Breakdown -->
      <div class="grid-2" style="align-items:start;">
        <div class="card">
          <div class="card-header">
            <h3 class="card-title">⚔ ${t('Besiegte Gegner (Enemy Kills)', 'Enemy Player Kills')} (${enemyKills.length})</h3>
          </div>
          ${enemyKills.length === 0
            ? `<div class="empty-state" style="padding:18px 12px;">${t('Noch keine feindlichen Spieler-Kills in dieser Session erfasst.', 'No enemy player kills logged yet in this session.')}</div>`
            : `<div class="table-wrap">
                <table class="table">
                  <thead>
                    <tr>
                      <th>${t('Spieler', 'Player')}</th>
                      <th>${t('Klasse', 'Class')}</th>
                      <th>${t('Zone / Quelle', 'Zone / Source')}</th>
                      <th style="text-align:right;">AP</th>
                    </tr>
                  </thead>
                  <tbody>
                    ${enemyKills.slice(0, 25).map((k) => {
                      const cls = k.targetClass || k.className || 'Unknown';
                      const col = getClassColor(ctx, cls);
                      const ap = Number(k.apGained ?? k.ap ?? 0);
                      return `
                        <tr>
                          <td>
                            <div class="flex gap-sm" style="align-items:center;">
                              <button type="button" class="btn btn-ghost btn-xs" data-pvp-inspect="${esc(k.targetName || k.name || '')}" data-pvp-server-id="${k.serverId || ''}" style="padding:1px 4px;font-weight:700;text-align:left;" title="${t('In Armory inspizieren', 'Inspect in Armory')}">
                                ${esc(k.targetName || k.name || t('Gegner', 'Enemy'))}
                              </button>
                              ${k.autoDetected ? `<span class="badge badge-live" style="font-size:0.6rem;padding:1px 5px;">AUTO</span>` : ''}
                            </div>
                          </td>
                          <td>
                            <span style="display:inline-flex;align-items:center;gap:5px;">
                              ${renderClassImg(cls, 17, ctx, k.classIconUrl)}
                              <span style="color:${col};font-weight:700;font-size:0.78rem;">${esc(cls)}</span>
                            </span>
                          </td>
                          <td class="muted" style="font-size:0.76rem;">${esc(k.server || k.zone || 'Abyss')}</td>
                          <td class="mono" style="text-align:right;color:#f59e0b;font-weight:700;">+${fmtNum(ctx, ap)}</td>
                        </tr>`;
                    }).join('')}
                  </tbody>
                </table>
              </div>`}
        </div>

        <div class="card">
          <div class="card-header">
            <h3 class="card-title">👹 ${t('Abyss Mob-Kills Aufschlüsselung', 'Abyss Mob Kills Breakdown')} (${totalMobCount})</h3>
          </div>
          ${mobKills.length === 0
            ? `<div class="empty-state" style="padding:18px 12px;">${t('Besiegte Abyss-Mobs, Wachen, Türme & Bosse werden automatisch per Npcap gezählt.', 'Defeated Abyss mobs, guards, turrets & bosses are automatically counted via Npcap.')}</div>`
            : `<div class="table-wrap">
                <table class="table">
                  <thead>
                    <tr>
                      <th>${t('Mob / Boss', 'Mob / Boss')}</th>
                      <th>${t('Typ', 'Type')}</th>
                      <th style="text-align:right;">${t('Anzahl', 'Kills')}</th>
                    </tr>
                  </thead>
                  <tbody>
                    ${mobKills.slice(0, 25).map((m) => {
                      const isBoss = Boolean(m.isBoss);
                      const isElite = Boolean(m.isElite);
                      return `
                        <tr>
                          <td><strong>${esc(m.mobName || m.name || 'Abyss Mob')}</strong></td>
                          <td>
                            ${isBoss
                              ? `<span class="badge" style="background:rgba(239,68,68,0.16);color:#f87171;border:1px solid rgba(239,68,68,0.5);font-size:0.66rem;">BOSS</span>`
                              : isElite
                                ? `<span class="badge" style="background:rgba(245,158,11,0.16);color:#fbbf24;border:1px solid rgba(245,158,11,0.5);font-size:0.66rem;">ELITE</span>`
                                : `<span class="pill" style="font-size:0.66rem;">Mob</span>`}
                          </td>
                          <td class="mono" style="text-align:right;font-weight:800;color:#38bdf8;">×${Number(m.killCount || m.count || 1)}</td>
                        </tr>`;
                    }).join('')}
                  </tbody>
                </table>
              </div>`}
        </div>
      </div>

      <!-- Abyss Looted Items Log + Manual Add & Delete -->
      <div class="card">
        <div class="card-header">
          <div>
            <div class="flex gap-sm flex-wrap" style="align-items:center;">
              <h3 class="card-title">🎁 ${t('Erbeutete Items (Abyss Loot Log)', 'Looted Items (Abyss Loot Log)')} (${lootItems.length})</h3>
              <span class="badge ${getLiveLoot0x561EStats(data, lootItems).active ? 'badge-live' : 'badge-accent'}" style="font-size:0.67rem;" title="${t('Live Beute-Erfassung aus Aion 2 Paket 0x561E / 0x561B', 'Live drop capture from Aion 2 packet 0x561E / 0x561B')}">
                ⚡ Live Loot (0x561E)
              </span>
            </div>
            <p class="card-subtitle">${t('Geschätzter Loot-Wert:', 'Estimated Loot Total:')} <strong class="mono" style="color:#f59e0b;">${fmtNum(ctx, totalLootKinah)} Kinah</strong></p>
          </div>
          <button type="button" class="btn btn-primary btn-sm btn-cta" data-toggle-loot-form>
            ${ui.showLootForm ? '✕' : '+'} ${t('Loot eintragen', 'Add Loot Item')}
          </button>
        </div>

        ${ui.showLootForm ? `
          <form data-loot-form class="panel" style="margin-bottom:12px;border-color:rgba(var(--accent-rgb),0.45);">
            <div class="pvp-loot-form-grid">
              <div class="form-group">
                <label class="form-label">${t('Item-Name', 'Item Name')} *</label>
                <input class="input" name="itemName" required placeholder="${t('z.B. Abyssal Heroic Manastone Box', 'e.g. Abyssal Heroic Manastone Box')}" />
              </div>
              <div class="form-group">
                <label class="form-label">${t('Seltenheit', 'Rarity')}</label>
                <select class="select" name="rarity">
                  ${RARITIES.map((r) => `<option value="${r}" ${r === 'Unique' ? 'selected' : ''}>${r}</option>`).join('')}
                </select>
              </div>
              <div class="form-group">
                <label class="form-label">${t('Menge', 'Qty')}</label>
                <input class="input mono" name="quantity" type="number" min="1" value="1" />
              </div>
              <div class="form-group">
                <label class="form-label">${t('Gesch. Kinah', 'Est. Kinah')}</label>
                <input class="input mono" name="estimatedKinah" type="number" min="0" value="250000" />
              </div>
              <button type="submit" class="btn btn-primary btn-sm btn-cta">💾 ${t('Speichern', 'Save')}</button>
            </div>
          </form>` : ''}

        ${lootItems.length === 0
          ? `<div class="empty-state" style="padding:18px 12px;">${t('Noch keine erbeuteten Items geloggt. Nutze „+ Loot eintragen“ oder sammle Drops im Abyss.', 'No looted items logged yet. Use "+ Add Loot Item" or collect drops in the Abyss.')}</div>`
          : `<div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>${t('Item', 'Item')}</th>
                    <th>${t('Seltenheit', 'Rarity')}</th>
                    <th style="text-align:right;">${t('Menge', 'Qty')}</th>
                    <th style="text-align:right;">${t('Gesch. Kinah', 'Est. Kinah')}</th>
                    <th>${t('Quelle', 'Source')}</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  ${lootItems.slice(0, 30).map((it) => {
                    const rar = getRarity(ctx, it.rarity);
                    const qty = Math.max(1, Number(it.quantity || 1));
                    const totalK = Number(it.estimatedKinah || 0) * qty;
                    const srcStr = String(it.source || '');
                    const isLivePacketDrop = /0x561|packet|npcap|live/i.test(srcStr);
                    const pktTag = /0x561B/i.test(srcStr) ? '0x561B' : '0x561E';
                    return `
                      <tr style="box-shadow:inset 3px 0 0 ${rar.color};">
                        <td>
                          <div style="display:flex;align-items:center;gap:9px;min-width:0;">
                            ${renderLootItemIcon(it, rar)}
                            <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;min-width:0;">
                              ${renderLootItemNameHtml(it, rar, t)}
                              ${isLivePacketDrop ? `<span class="badge badge-live" style="font-size:0.58rem;padding:1px 5px;">${pktTag}</span>` : ''}
                            </div>
                          </div>
                        </td>
                        <td><span class="badge" style="background:${rar.bg};color:${rar.color};border:1px solid ${rar.border};font-size:0.69rem;font-weight:700;">${esc(rar.label)}</span></td>
                        <td class="mono" style="text-align:right;font-weight:700;">
                          <span class="pill mono" style="font-size:0.75rem;padding:1px 7px;border-color:${rar.border};color:#f8fafc;">×${fmtNum(ctx, qty)}</span>
                        </td>
                        <td class="mono" style="text-align:right;color:${totalK > 0 ? '#f59e0b' : 'var(--text-muted)'};font-weight:${totalK > 0 ? '700' : '500'};">${totalK > 0 ? fmtNum(ctx, totalK) : '—'}</td>
                        <td class="muted" style="font-size:0.78rem;">${esc(it.source || 'Abyss')}</td>
                        <td style="text-align:right;">
                          ${it.id ? `<button type="button" class="btn btn-ghost btn-xs" data-loot-del="${esc(it.id)}" title="${t('Löschen', 'Delete')}" style="color:#fda4af;">✕</button>` : ''}
                        </td>
                      </tr>`;
                  }).join('')}
                </tbody>
              </table>
            </div>`}
      </div>

      <!-- Abyss Session History -->
      <div class="card">
        <div class="card-header">
          <div class="flex gap-sm flex-wrap" style="align-items:center;">
            <h3 class="card-title" style="margin:0;">📜 ${t('Abyss Session-Historie', 'Abyss Session History')} (${history.length})</h3>
            ${emptyLegacyCount > 0 ? `
              <button type="button" class="btn btn-ghost btn-xs" data-toggle-empty-sessions style="border:1px solid var(--border-subtle);">
                ${ui.showEmptySessions
                  ? `🙈 ${t(`Leere/Legacy ausblenden (${emptyLegacyCount})`, `Hide empty/legacy (${emptyLegacyCount})`)}`
                  : `👁 ${t(`${emptyLegacyCount} leere/ältere anzeigen`, `Show ${emptyLegacyCount} empty/legacy`)}`}
              </button>` : ''}
          </div>
        </div>
        ${history.length === 0
          ? `<div class="empty-state">
              ${emptyLegacyCount > 0
                ? t(`Keine aktiven Abyss-Sessions mit Kills, Mobs oder Loot (${emptyLegacyCount} leere/ältere Einträge ausgeblendet).`, `No Abyss sessions with kills, mobs, or loot yet (${emptyLegacyCount} empty/legacy entries hidden).`)
                : t('Noch keine abgeschlossenen Abyss-Sessions.', 'No completed Abyss sessions yet.')}
            </div>`
          : `<div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>${t('Datum', 'Date')}</th>
                    <th>${t('Charakter', 'Character')}</th>
                    <th>${t('Zone & Erkennung', 'Zone & Trigger')}</th>
                    <th style="text-align:right;">${t('Dauer', 'Duration')}</th>
                    <th style="text-align:right;">K / D / A</th>
                    <th style="text-align:right;">${t('Mobs / Bosse', 'Mobs / Bosses')}</th>
                    <th style="text-align:right;">${t('Loot / Kinah', 'Loot / Kinah')}</th>
                    <th style="text-align:right;">AP</th>
                  </tr>
                </thead>
                <tbody>
                  ${history.map((s) => {
                    const dt = s.startedUtc ? new Date(s.startedUtc).toLocaleString(isEn ? 'en-US' : 'de-DE', { dateStyle: 'short', timeStyle: 'short' }) : '';
                    const mobCnt = getSessionMobKillsCount(s);
                    const bossCnt = getSessionBossKillsCount(s);
                    const lootCnt = Array.isArray(s.lootItems) ? s.lootItems.length : 0;
                    const lootK = getSessionLootKinah(s);
                    const isEmpty = isEmptyOrLegacySession(s);
                    return `
                      <tr style="${isEmpty ? 'opacity:0.62;' : ''}">
                        <td class="text-muted" style="font-size:0.8rem;">${esc(dt)}</td>
                        <td>
                          <strong>${esc(s.characterName || '-')}</strong>
                          ${s.autoStarted ? `<span class="badge badge-live" style="font-size:0.58rem;padding:1px 4px;margin-left:4px;">AUTO</span>` : ''}
                          ${isEmpty ? `<span class="pill" style="font-size:0.58rem;padding:1px 5px;margin-left:4px;">${t('Leer / Legacy', 'Empty / Legacy')}</span>` : ''}
                        </td>
                        <td>
                          <div>${esc(s.zone || 'Reshanta')}</div>
                          ${s.autoDetectReason ? `<div class="text-muted" style="font-size:0.7rem;">⚡ ${esc(s.autoDetectReason)}</div>` : ''}
                        </td>
                        <td class="mono" style="text-align:right;">${fmtDur(ctx, sessionDurationSec(s))}</td>
                        <td class="mono" style="text-align:right;">
                          <span style="color:#4ade80;">${s.kills || 0}</span> /
                          <span style="color:#ef4444;">${s.deaths || 0}</span> /
                          <span style="color:#38bdf8;">${s.assists || 0}</span>
                          <div class="text-muted" style="font-size:0.68rem;">K/D ${kdRatio(s.kills, s.deaths)}</div>
                        </td>
                        <td class="mono" style="text-align:right;">
                          <span style="color:#38bdf8;">${mobCnt}</span>
                          ${bossCnt > 0 ? `<span style="color:#f87171;font-weight:700;"> · ${bossCnt}B</span>` : ''}
                        </td>
                        <td class="mono" style="text-align:right;">
                          <span>${lootCnt}</span>
                          ${lootK > 0 ? `<div style="font-size:0.7rem;color:#fde047;">${fmtNum(ctx, lootK)} K</div>` : ''}
                        </td>
                        <td class="mono" style="text-align:right;color:#f59e0b;font-weight:700;">+${fmtNum(ctx, s.abyssPointsGained || 0)}</td>
                      </tr>`;
                  }).join('')}
                </tbody>
              </table>
            </div>`}
      </div>
    </div>
  `;
}

// ==================== LIVE ARENA OF SOLITUDE PANEL ====================

function renderActiveArenaCard(arena, ctx) {
  const t = getT(ctx);
  if (!arena) {
    return `
      <div class="card" style="padding:12px 14px;border-color:rgba(56,189,248,0.32);background:linear-gradient(120deg,rgba(15,23,42,0.9),rgba(12,20,38,0.88));">
        <div class="flex-between flex-wrap" style="gap:10px;">
          <div class="flex gap-sm" style="align-items:center;">
            <span class="badge badge-accent">🏟 ${t('Auto-Arena Sensor aktiv', 'Auto-Arena Sensor Ready')}</span>
            <span class="text-muted" style="font-size:0.82rem;">
              ${t('Sobald du ein 1v1- oder 3v3-Match in der Arena of Solitude startest, erscheint hier sofort die Live-Match-Karte mit Schaden & automatischer Sieg/Niederlage-Wertung.', 'As soon as you engage an opponent in Arena of Solitude (1v1 / 3v3), the Live Match Card appears here automatically with Damage Dealt/Taken & auto Win/Loss logging.')}
            </span>
          </div>
        </div>
      </div>`;
  }

  const dealt = Math.max(0, Number(arena.damageDealt || 0));
  const taken = Math.max(0, Number(arena.damageTaken || 0));
  const sumDmg = Math.max(1, dealt + taken);
  const dealtPct = Math.round((dealt / sumDmg) * 100);
  const takenPct = 100 - dealtPct;
  const netDmg = dealt - taken;
  const durSec = elapsedSecSince(arena.startedAtUtc);
  const oppClass = arena.opponentClass || 'Unknown';
  const col = getClassColor(ctx, oppClass);

  return `
    <div class="card" style="border-color:rgba(34,197,94,0.62);background:linear-gradient(135deg,rgba(16,185,129,0.12),rgba(15,23,42,0.94));">
      <div class="flex-between flex-wrap" style="margin-bottom:12px;gap:10px;">
        <div class="flex-wrap" style="gap:9px;align-items:center;">
          <span class="badge badge-live live-pulse">⚔ ${t('LIVE ARENA MATCH', 'LIVE ARENA MATCH')} · ${esc(arena.mode || '1v1')}</span>
          ${renderClassImg(oppClass, 26, ctx, arena.opponentClassIconUrl)}
          <div>
            <div style="font-size:1.05rem;font-weight:800;color:#fff;display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
              <span>vs ${esc(arena.opponentName || t('Gegner', 'Opponent'))}</span>
              <span class="badge" style="background:${col}22;color:${col};border:1px solid ${col}66;font-size:0.72rem;">${esc(oppClass)}</span>
              ${arena.opponentName ? `<button type="button" class="btn btn-ghost btn-xs" data-pvp-inspect="${esc(arena.opponentName)}" style="border:1px solid var(--border-subtle);font-size:0.68rem;">🛡 Armory</button>` : ''}
            </div>
            ${Array.isArray(arena.opponents) && arena.opponents.length > 1
              ? `<div class="muted" style="font-size:0.74rem;">${t('Gegner:', 'Opponents:')} ${esc(arena.opponents.join(', '))}</div>` : ''}
          </div>
        </div>
        <div class="flex gap-sm" style="align-items:center;">
          <span class="pill mono" data-arena-live-timer style="color:#4ade80;font-weight:800;font-size:0.86rem;">⏱ ${fmtDur(ctx, durSec)}</span>
          <button type="button" class="btn btn-success btn-sm btn-cta" data-arena-quick="Win">✓ ${t('Sieg', 'Win')}</button>
          <button type="button" class="btn btn-danger btn-sm btn-cta" data-arena-quick="Loss">✕ ${t('Niederlage', 'Loss')}</button>
        </div>
      </div>

      <!-- Damage Dealt vs Damage Taken Live Duel Meter -->
      <div class="panel" style="padding:10px 12px;">
        <div class="flex-between" style="font-size:0.82rem;margin-bottom:6px;">
          <span>⚔ ${t('Ausgeteilter Schaden', 'Damage Dealt')}: <strong class="mono" style="color:#4ade80;font-size:0.95rem;">${fmtNum(ctx, dealt)}</strong> <span class="muted mono">(${dealtPct}%)</span></span>
          <span class="mono" style="font-weight:800;color:${netDmg >= 0 ? '#4ade80' : '#f87171'};">${netDmg >= 0 ? `+${fmtNum(ctx, netDmg)}` : fmtNum(ctx, netDmg)}</span>
          <span>🛡 ${t('Erlittener Schaden', 'Damage Taken')}: <strong class="mono" style="color:#f87171;font-size:0.95rem;">${fmtNum(ctx, taken)}</strong> <span class="muted mono">(${takenPct}%)</span></span>
        </div>
        <div style="display:flex;height:12px;border-radius:999px;overflow:hidden;background:rgba(255,255,255,0.08);border:1px solid rgba(148,163,184,0.22);">
          <div style="width:${dealtPct}%;background:linear-gradient(90deg,#16a34a,#4ade80);transition:width 0.25s ease;"></div>
          <div style="width:${takenPct}%;background:linear-gradient(90deg,#f87171,#dc2626);transition:width 0.25s ease;"></div>
        </div>
      </div>
    </div>
  `;
}

function renderArenaPanel(data, summary, ctx) {
  const t = getT(ctx);
  const isEn = ctx.state?.settings?.language === 'en';
  const matches = Array.isArray(data?.arenaMatches) ? data.arenaMatches : [];
  const activeArena = getActiveArenaMatch(data);

  return `
    <div class="stack gap-md">
      <!-- Live Arena Match Card (or Standby Sensor) -->
      ${renderActiveArenaCard(activeArena, ctx)}

      <div class="card">
        <div class="card-header">
          <div>
            <h3 class="card-title">🏟 ${t('Arena of Solitude — Match-Historie & Matchups', 'Arena of Solitude — Match History & Matchups')}</h3>
            <p class="card-subtitle">${t('Automatische Sieg/Niederlage-Aufzeichnung per Npcap + manueller Fallback inkl. Rating-Delta & Klassen-Winrate.', 'Automatic Win/Loss tracking via Npcap + manual fallback with rating deltas & class matchup winrates.')}</p>
          </div>
          <button type="button" class="btn btn-primary btn-sm btn-cta" data-toggle-arena-form>
            ${ui.showArenaForm ? '✕' : '+'} ${t('Manuell eintragen', 'Log Match Manually')}
          </button>
        </div>

        ${ui.showArenaForm ? `
          <form data-arena-form class="panel" style="margin-bottom:12px;">
            <div class="grid-3" style="margin-bottom:10px;">
              <div class="form-group">
                <label class="form-label">${t('Gegner-Name', 'Opponent Name')} *</label>
                <input class="input" name="opponentName" required placeholder="${t('z.B. Shadowblade', 'e.g. Shadowblade')}" />
              </div>
              <div class="form-group">
                <label class="form-label">${t('Gegner-Klasse', 'Opponent Class')}</label>
                <select class="select" name="opponentClass">
                  ${AION2_CLASSES.map((c) => `<option value="${c}">${c}</option>`).join('')}
                </select>
              </div>
              <div class="form-group">
                <label class="form-label">${t('Ergebnis', 'Result')}</label>
                <select class="select" name="result">
                  <option value="Win">${t('Sieg (Win)', 'Win')}</option>
                  <option value="Loss">${t('Niederlage (Loss)', 'Loss')}</option>
                  <option value="Draw">${t('Unentschieden (Draw)', 'Draw')}</option>
                </select>
              </div>
            </div>
            <div class="grid-3" style="align-items:end;">
              <div class="form-group">
                <label class="form-label">${t('Rating-Delta', 'Rating Delta')}</label>
                <input class="input mono" name="ratingDelta" type="number" value="24" />
              </div>
              <div class="form-group">
                <label class="form-label">${t('Dauer (Sekunden)', 'Duration (Seconds)')}</label>
                <input class="input mono" name="durationSeconds" type="number" min="1" value="95" />
              </div>
              <div class="form-group">
                <label class="form-label">${t('Notiz', 'Notes')}</label>
                <div class="flex gap-sm">
                  <input class="input" name="notes" placeholder="${t('Optional…', 'Optional…')}" />
                  <button type="submit" class="btn btn-primary btn-cta">💾 ${t('Speichern', 'Save')}</button>
                </div>
              </div>
            </div>
          </form>` : ''}

        ${summary.matchups.length > 0 ? `
          <div class="grid-2" style="margin-bottom:12px;">
            <div class="panel">
              <div class="stat-label" style="margin-bottom:6px;">${t('Klassen-Matchups (Winrate %)', 'Class Matchups (Winrate %)')}</div>
              <div class="stack" style="gap:6px;">
                ${summary.matchups.map((m) => {
                  const col = getClassColor(ctx, m.className);
                  return `
                    <div>
                      <div class="flex-between" style="font-size:0.8rem;margin-bottom:2px;">
                        <span class="flex gap-sm">${renderClassImg(m.className, 16, ctx)}<strong>${esc(m.className)}</strong></span>
                        <span class="mono">${m.winrate.toFixed(0)}% <span class="text-muted">(${m.wins}W-${m.losses}L${m.draws ? `-${m.draws}D` : ''})</span></span>
                      </div>
                      <div class="progress-bar" style="height:6px;">
                        <div class="progress-fill" style="width:${m.winrate.toFixed(1)}%;background:${col};"></div>
                      </div>
                    </div>`;
                }).join('')}
              </div>
            </div>
            <div class="panel stack" style="justify-content:center;">
              <div class="stat-box">
                <div class="stat-label">${t('Bestes Matchup', 'Best Matchup')}</div>
                <div style="margin-top:4px;font-weight:800;color:#4ade80;display:flex;align-items:center;gap:6px;">
                  ${summary.bestMatchup ? `${renderClassImg(summary.bestMatchup.className, 18, ctx)} ${esc(summary.bestMatchup.className)} (${summary.bestMatchup.winrate.toFixed(0)}% · ${summary.bestMatchup.wins}W-${summary.bestMatchup.losses}L)` : '-'}
                </div>
              </div>
              <div class="stat-box">
                <div class="stat-label">${t('Schwierigstes Matchup', 'Worst Matchup')}</div>
                <div style="margin-top:4px;font-weight:800;color:#ef4444;display:flex;align-items:center;gap:6px;">
                  ${summary.worstMatchup ? `${renderClassImg(summary.worstMatchup.className, 18, ctx)} ${esc(summary.worstMatchup.className)} (${summary.worstMatchup.winrate.toFixed(0)}% · ${summary.worstMatchup.wins}W-${summary.worstMatchup.losses}L)` : '-'}
                </div>
              </div>
            </div>
          </div>` : ''}

        ${matches.length === 0
          ? `<div class="empty-state">${t('Noch keine Arena of Solitude Matches aufgezeichnet.', 'No Arena of Solitude matches recorded yet.')}</div>`
          : `<div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>${t('Zeitpunkt', 'Time')}</th>
                    <th>${t('Gegner', 'Opponent')}</th>
                    <th>${t('Klasse', 'Class')}</th>
                    <th>${t('Ergebnis', 'Result')}</th>
                    <th style="text-align:right;">Rating</th>
                    <th style="text-align:right;">${t('Dauer', 'Duration')}</th>
                    <th>${t('Details / Notiz', 'Details / Notes')}</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  ${matches.map((m) => {
                    const col = getClassColor(ctx, m.opponentClass);
                    const res = (m.result || 'Win').toLowerCase();
                    const resBadge = res === 'win'
                      ? `<span class="badge badge-live">WIN</span>`
                      : res === 'loss'
                        ? `<span class="badge badge-danger">LOSS</span>`
                        : `<span class="badge badge-sim">DRAW</span>`;
                    const delta = Number(m.ratingDelta || 0);
                    const deltaColor = delta > 0 ? '#4ade80' : delta < 0 ? '#ef4444' : '#94a3b8';
                    const dt = m.timestampUtc ? new Date(m.timestampUtc).toLocaleString(isEn ? 'en-US' : 'de-DE', { dateStyle: 'short', timeStyle: 'short' }) : '';
                    const isAuto = /auto|npcap|arena/i.test(String(m.notes || ''));
                    return `
                      <tr>
                        <td class="text-muted" style="font-size:0.78rem;">${esc(dt)}</td>
                        <td>
                          <strong>${esc(m.opponentName)}</strong>
                          ${isAuto ? `<span class="badge badge-live" style="font-size:0.58rem;padding:1px 4px;margin-left:4px;">AUTO</span>` : ''}
                        </td>
                        <td>
                          <span style="display:inline-flex;align-items:center;gap:5px;">
                            ${renderClassImg(m.opponentClass, 17, ctx)}
                            <span class="badge" style="background:${col}1e;color:${col};border:1px solid ${col}55;">${esc(m.opponentClass || 'Unknown')}</span>
                          </span>
                        </td>
                        <td>${resBadge}</td>
                        <td class="mono" style="text-align:right;font-weight:700;color:${deltaColor};">${delta > 0 ? `+${delta}` : delta}</td>
                        <td class="mono" style="text-align:right;">${fmtDur(ctx, m.durationSeconds)}</td>
                        <td class="muted" style="font-size:0.78rem;">${esc(m.notes || '')}</td>
                        <td style="text-align:right;">
                          <button type="button" class="btn btn-ghost btn-xs" data-arena-del="${esc(m.id)}" style="color:#fda4af;">✕</button>
                        </td>
                      </tr>`;
                  }).join('')}
                </tbody>
              </table>
            </div>`}
      </div>
    </div>
  `;
}

// ==================== MAIN DRAW & LIVE SSE SYNC ====================

function draw(container, ctx) {
  const t = getT(ctx);
  const data = ui.data || ctx.state?.pvp || { activeAbyssSession: null, activeArenaMatch: null, abyssSessions: [], arenaMatches: [] };
  const summary = computeSummary(data);
  const activeArena = getActiveArenaMatch(data);

  container.innerHTML = `
    <div data-pvp-root>
      <div class="view-header">
        <div>
          <h1 class="view-title">⚔ ${t('PvP · Live Abyss, Loot & Arena of Solitude', 'PvP · Live Abyss, Loot & Arena of Solitude')}</h1>
          <p class="view-subtitle">${t('Echtzeit-Npcap-Erkennung für Abyss-Sessions, Feind-Kills, Mob-Kills, Loot-Log & 1v1/3v3 Arena of Solitude.', 'Real-time Npcap auto-detection for Abyss Sessions, Enemy Kills, Mob Kills, Loot Log & 1v1/3v3 Arena of Solitude.')}</p>
        </div>
        <div class="tabs">
          <button type="button" class="tab-btn ${ui.tab === 'abyss' ? 'active' : ''}" data-pvp-tab="abyss">
            🌌 ${t('Abyss & Loot', 'Abyss & Loot')} ${data.activeAbyssSession ? '●' : ''}
          </button>
          <button type="button" class="tab-btn ${ui.tab === 'arena' ? 'active' : ''}" data-pvp-tab="arena">
            🏟 ${t('Arena of Solitude', 'Arena of Solitude')} ${activeArena ? '● LIVE' : `(${(data.arenaMatches || []).length})`}
          </button>
        </div>
      </div>

      <!-- Live Auto-Detection Sensor Banner -->
      ${renderSensorBanner(data, ctx)}

      <div class="stat-grid" style="margin-bottom:14px;">
        <div class="stat-box">
          <div class="stat-label">${t('Abyss Gesamt K/D', 'Total Abyss K/D')}</div>
          <div class="stat-value">${kdRatio(summary.totalKills, summary.totalDeaths)}</div>
          <div class="text-muted" style="font-size:0.74rem;">${summary.totalKills}K / ${summary.totalDeaths}D / ${summary.totalAssists}A</div>
        </div>
        <div class="stat-box">
          <div class="stat-label">${t('Abyss Punkte (AP)', 'Abyss Points (AP)')}</div>
          <div class="stat-value" style="color:#f59e0b;">+${fmtNum(ctx, summary.totalAp)}</div>
        </div>
        <div class="stat-box">
          <div class="stat-label">${t('Arena Winrate', 'Arena Winrate')}</div>
          <div class="stat-value" style="color:${summary.winrate >= 50 ? '#4ade80' : '#f59e0b'};">${summary.winrate.toFixed(1)}%</div>
          <div class="text-muted" style="font-size:0.74rem;">${summary.wins}W · ${summary.losses}L${summary.draws ? ` · ${summary.draws}D` : ''}</div>
        </div>
        <div class="stat-box">
          <div class="stat-label">${t('Arena Rating Delta', 'Arena Net Rating')}</div>
          <div class="stat-value" style="color:${summary.netRating >= 0 ? '#4ade80' : '#ef4444'};">${summary.netRating >= 0 ? `+${summary.netRating}` : summary.netRating}</div>
        </div>
      </div>

      ${ui.loading && !ui.data
        ? `<div class="card muted" style="padding:24px;text-align:center;">${t('Lade PvP-Daten…', 'Loading PvP data…')}</div>`
        : ui.tab === 'abyss'
          ? renderAbyssPanel(data, ctx)
          : renderArenaPanel(data, summary, ctx)}
    </div>
  `;

  wireEvents(container, ctx);

  // Live 1-second session & active arena match timers
  if (ui.timerInterval) clearInterval(ui.timerInterval);
  if (data.activeAbyssSession || activeArena) {
    ui.timerInterval = setInterval(() => {
      if (!container.querySelector('[data-pvp-root]')) {
        cleanupLiveSubscriptions();
        return;
      }
      if (data.activeAbyssSession) {
        const txt = `⏱ ${fmtDur(ctx, sessionDurationSec(data.activeAbyssSession))}`;
        container.querySelectorAll('[data-abyss-live-timer]').forEach((el) => { el.textContent = txt; });
      }
      if (activeArena) {
        const atxt = `⏱ ${fmtDur(ctx, elapsedSecSince(activeArena.startedAtUtc))}`;
        container.querySelectorAll('[data-arena-live-timer]').forEach((el) => { el.textContent = atxt; });
      }
    }, 1000);
  }
}

function wireEvents(container, ctx) {
  const t = getT(ctx);

  container.querySelectorAll('[data-pvp-inspect]').forEach((btn) => {
    btn.onclick = async () => {
      const name = btn.getAttribute('data-pvp-inspect');
      const serverId = Number(btn.getAttribute('data-pvp-server-id') || 0);
      const region = btn.getAttribute('data-pvp-region') || '';
      const characterId = btn.getAttribute('data-pvp-char-id') || '';
      if (!name) return;
      btn.disabled = true;
      await inspectPlayerInArmory(ctx, { name, serverId, region, characterId });
      if (container.querySelector('[data-pvp-root]')) btn.disabled = false;
    };
  });

  container.querySelectorAll('[data-pvp-tab]').forEach((btn) => {
    btn.onclick = () => { ui.tab = btn.getAttribute('data-pvp-tab') || 'abyss'; draw(container, ctx); };
  });

  container.querySelector('[data-jump-arena]')?.addEventListener('click', () => {
    ui.tab = 'arena';
    draw(container, ctx);
  });

  container.querySelector('[data-abyss-zone]')?.addEventListener('change', (e) => { ui.startZone = e.target.value; });

  container.querySelector('[data-toggle-empty-sessions]')?.addEventListener('click', () => {
    ui.showEmptySessions = !ui.showEmptySessions;
    draw(container, ctx);
  });

  container.querySelector('[data-abyss-start]')?.addEventListener('click', async () => {
    try {
      const updated = await apiStartAbyss(ctx, ui.startZone);
      ui.data = updated?.abyssSessions ? updated : await fetchPvp(ctx);
      if (ctx.state) ctx.state.pvp = ui.data;
      ctx.notify?.(t(`Abyss-Session gestartet: ${ui.startZone}`, `Abyss session started: ${ui.startZone}`), 'success');
      draw(container, ctx);
    } catch (err) {
      ctx.notify?.(err?.message || t('Session konnte nicht gestartet werden', 'Failed to start session'), 'error');
    }
  });

  container.querySelector('[data-abyss-stop]')?.addEventListener('click', async () => {
    try {
      const updated = await apiStopAbyss(ctx);
      ui.data = updated?.abyssSessions ? updated : await fetchPvp(ctx);
      if (ctx.state) ctx.state.pvp = ui.data;
      ctx.notify?.(t('Abyss-Session beendet & gespeichert.', 'Abyss session ended & archived.'), 'info');
      draw(container, ctx);
    } catch (err) {
      ctx.notify?.(err?.message || t('Session konnte nicht beendet werden', 'Failed to stop session'), 'error');
    }
  });

  container.querySelector('[data-abyss-target]')?.addEventListener('input', (e) => { ui.quickTarget = e.target.value; });
  container.querySelector('[data-abyss-class]')?.addEventListener('change', (e) => { ui.quickClass = e.target.value; });
  container.querySelector('[data-abyss-ap]')?.addEventListener('input', (e) => { ui.quickAp = parseInt(e.target.value, 10) || 0; });

  container.querySelectorAll('[data-abyss-ev]').forEach((btn) => {
    btn.onclick = async () => {
      const type = btn.getAttribute('data-abyss-ev');
      const ap = type === 'death' ? 0 : Math.max(0, Number(ui.quickAp || 0));
      try {
        const updated = await apiAbyssEvent(ctx, {
          type,
          targetName: ui.quickTarget.trim() || undefined,
          targetClass: ui.quickClass,
          ap
        });
        ui.data = updated?.abyssSessions ? updated : await fetchPvp(ctx);
        if (ctx.state) ctx.state.pvp = ui.data;
        ui.quickTarget = '';
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Event konnte nicht gespeichert werden', 'Event log failed'), 'error');
      }
    };
  });

  container.querySelector('[data-toggle-loot-form]')?.addEventListener('click', () => {
    ui.showLootForm = !ui.showLootForm;
    draw(container, ctx);
  });

  const lootForm = container.querySelector('[data-loot-form]');
  if (lootForm) {
    lootForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(lootForm);
      const payload = {
        itemName: String(fd.get('itemName') || '').trim(),
        rarity: String(fd.get('rarity') || 'Unique'),
        quantity: Math.max(1, parseInt(String(fd.get('quantity') || '1'), 10) || 1),
        estimatedKinah: Math.max(0, parseInt(String(fd.get('estimatedKinah') || '0'), 10) || 0),
        source: ui.data?.activeAbyssSession?.zone || 'Abyss'
      };
      if (!payload.itemName) return;
      try {
        await apiAddAbyssLoot(ctx, payload);
        const [freshPvp, freshLoot] = await Promise.all([fetchPvp(ctx), fetchAbyssLoot(ctx)]);
        if (freshPvp) {
          ui.data = freshPvp;
          if (ctx.state) ctx.state.pvp = ui.data;
        }
        if (Array.isArray(freshLoot)) ui.lootData = freshLoot;
        ui.showLootForm = false;
        ctx.notify?.(t('Abyss-Loot gespeichert!', 'Abyss loot logged!'), 'success');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Loot konnte nicht gespeichert werden', 'Failed to save loot'), 'error');
      }
    };
  }

  container.querySelectorAll('[data-loot-del]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-loot-del');
      try {
        await apiDeleteAbyssLoot(ctx, id);
        const [freshPvp, freshLoot] = await Promise.all([fetchPvp(ctx), fetchAbyssLoot(ctx)]);
        if (freshPvp) {
          ui.data = freshPvp;
          if (ctx.state) ctx.state.pvp = ui.data;
        }
        if (Array.isArray(freshLoot)) ui.lootData = freshLoot;
        ctx.notify?.(t('Loot-Eintrag gelöscht.', 'Loot item deleted.'), 'info');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Loot-Löschung fehlgeschlagen', 'Delete loot failed'), 'error');
      }
    };
  });

  // Quick manual finish for Active Arena Match card
  container.querySelectorAll('[data-arena-quick]').forEach((btn) => {
    btn.onclick = async () => {
      const result = btn.getAttribute('data-arena-quick') || 'Win';
      const activeArena = getActiveArenaMatch(ui.data);
      if (!activeArena) return;
      try {
        const dur = Math.max(5, elapsedSecSince(activeArena.startedAtUtc));
        const updated = await apiAddArena(ctx, {
          characterName: ctx.state?.myCharacter?.name || '',
          opponentName: activeArena.opponentName || 'Opponent',
          opponentClass: activeArena.opponentClass || 'Unknown',
          result,
          ratingDelta: result === 'Win' ? 24 : -18,
          durationSeconds: dur,
          notes: `Arena ${activeArena.mode || '1v1'} · Dealt ${fmtNum(ctx, activeArena.damageDealt || 0)} / Taken ${fmtNum(ctx, activeArena.damageTaken || 0)}`
        });
        ui.data = updated?.arenaMatches ? updated : await fetchPvp(ctx);
        if (ctx.state) ctx.state.pvp = ui.data;
        const resLabelDe = result === 'Win' ? 'Sieg' : result === 'Loss' ? 'Niederlage' : 'Unentschieden';
        ctx.notify?.(t(`Arena-Match als ${resLabelDe} gespeichert!`, `Arena match recorded as ${result}!`), 'success');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Arena-Ergebnis konnte nicht gespeichert werden', 'Failed to save arena result'), 'error');
      }
    };
  });

  container.querySelector('[data-toggle-arena-form]')?.addEventListener('click', () => {
    ui.showArenaForm = !ui.showArenaForm;
    draw(container, ctx);
  });

  const arenaForm = container.querySelector('[data-arena-form]');
  if (arenaForm) {
    arenaForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(arenaForm);
      const payload = {
        characterName: ctx.state?.myCharacter?.name || '',
        opponentName: String(fd.get('opponentName') || '').trim(),
        opponentClass: String(fd.get('opponentClass') || 'Sorcerer'),
        result: String(fd.get('result') || 'Win'),
        ratingDelta: parseInt(String(fd.get('ratingDelta') || '0'), 10) || 0,
        durationSeconds: Math.max(1, parseInt(String(fd.get('durationSeconds') || '60'), 10) || 60),
        notes: String(fd.get('notes') || '').trim()
      };
      if (!payload.opponentName) return;
      try {
        const updated = await apiAddArena(ctx, payload);
        ui.data = updated?.arenaMatches ? updated : await fetchPvp(ctx);
        if (ctx.state) ctx.state.pvp = ui.data;
        ui.showArenaForm = false;
        ctx.notify?.(t('Arena-Match gespeichert!', 'Arena match logged!'), 'success');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Match konnte nicht gespeichert werden', 'Save match failed'), 'error');
      }
    };
  }

  container.querySelectorAll('[data-arena-del]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-arena-del');
      try {
        await apiDeleteArena(ctx, id);
        const fresh = await fetchPvp(ctx);
        if (fresh) {
          ui.data = fresh;
          if (ctx.state) ctx.state.pvp = ui.data;
        }
        ctx.notify?.(t('Match gelöscht.', 'Match deleted.'), 'info');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Löschen fehlgeschlagen', 'Delete failed'), 'error');
      }
    };
  });
}

export function cleanupPvp() {
  cleanupLiveSubscriptions();
}

function cleanupLiveSubscriptions() {
  if (ui.timerInterval) {
    clearInterval(ui.timerInterval);
    ui.timerInterval = null;
  }
  if (ui.pollInterval) {
    clearInterval(ui.pollInterval);
    ui.pollInterval = null;
  }
}

function isUserEditingForm(container) {
  const activeEl = document.activeElement;
  if (!activeEl) return false;
  return Boolean(activeEl.closest('[data-loot-form], [data-arena-form], [data-abyss-target], [data-abyss-ap], [data-abyss-zone], [data-abyss-class]'));
}

async function silentRefreshPvp(container, ctx) {
  if (!container.querySelector('[data-pvp-root]')) {
    cleanupLiveSubscriptions();
    return;
  }
  try {
    const [pvpVal, lootVal] = await Promise.all([fetchPvp(ctx), fetchAbyssLoot(ctx)]);
    if (!container.querySelector('[data-pvp-root]')) {
      cleanupLiveSubscriptions();
      return;
    }
    if (pvpVal) {
      ui.data = pvpVal;
      if (ctx.state) ctx.state.pvp = pvpVal;
    }
    if (Array.isArray(lootVal)) ui.lootData = lootVal;
    if (!isUserEditingForm(container)) {
      draw(container, ctx);
    }
  } catch {
    // non-fatal background refresh
  }
}

export function updatePvpLive(container, parsed, ctx) {
  if (!container || !container.querySelector('[data-pvp-root]')) return;
  if (parsed && (parsed.abyssSessions || parsed.arenaMatches || parsed.diagnostics || parsed.activeAbyssSession !== undefined)) {
    ui.data = parsed;
    if (ctx.state) ctx.state.pvp = parsed;
    if (!isUserEditingForm(container)) draw(container, ctx);
  }
}

export function onPvpAbyssLootEvent(container, ctx) {
  if (!container || !container.querySelector('[data-pvp-root]')) return;
  silentRefreshPvp(container, ctx);
}

function attachPvpLivePolling(container, ctx) {
  if (ui.pollInterval) {
    clearInterval(ui.pollInterval);
    ui.pollInterval = null;
  }
  // Light fallback poll while PvP view is mounted; primary push comes from app.js shared SSE stream
  ui.pollInterval = setInterval(() => {
    silentRefreshPvp(container, ctx);
  }, 4000);
}

export function renderPvp(container, ctx) {
  draw(container, ctx);
  ui.loading = true;
  Promise.allSettled([fetchPvp(ctx), fetchAbyssLoot(ctx)])
    .then(([pvpRes, lootRes]) => {
      if (pvpRes.status === 'fulfilled' && pvpRes.value) {
        ui.data = pvpRes.value;
        if (ctx.state) ctx.state.pvp = ui.data;
      }
      if (lootRes.status === 'fulfilled' && Array.isArray(lootRes.value)) {
        ui.lootData = lootRes.value;
      }
    })
    .finally(() => {
      ui.loading = false;
      if (container.querySelector('[data-pvp-root]')) {
        draw(container, ctx);
        attachPvpLivePolling(container, ctx);
      }
    });
}
