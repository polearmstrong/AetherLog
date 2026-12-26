// AetherLog v7.19 — Live DPS/HPS Meter (Real Class Icons, Base vs Multi-Hit, Crit/Back/Front/Double%, Official PlayNC Skill Icons),
// Inline Visual Combat History (Class Icon Banners + Encounter Telemetry KPI Strip), kisk.app Live Meta & Skill Specialty Meta & Protocol Editor

const ENCOUNTERS = [
  'Abyssal Forge: Ludra (10-Player Sanctuary)',
  'Training Dummy (Sanctuary DPS Check)',
  'Watcher Kaira (World Boss)',
  'Submerged Life Temple (Transcendence)',
  'Guardian Lord Nahma (Field Boss)'
];

const AION2_META_CLASSES = [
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

const KISK_REGIONS = [
  { id: 'eu', label: 'EU' },
  { id: 'nae', label: 'NAE' },
  { id: 'naw', label: 'NAW' },
  { id: 'kr', label: 'KR' },
  { id: 'tw', label: 'TW' },
  { id: 'as', label: 'AS' },
  { id: 'la', label: 'LA' }
];

const DEFAULT_KISK_GEAR_TIERS = [
  { grade: 'BiS', range: '≥ 90%', color: '#ef4444', descDe: 'Best-in-Slot Endgame (Heroic +15 / Max Soul Bind)', descEn: 'Best-in-Slot Endgame (Heroic +15 / Max Soul Bind)' },
  { grade: 'S+', range: '55–90%', color: '#f59e0b', descDe: 'Top-Raider & High-Abyss Core', descEn: 'Top-Raider & High-Abyss Core' },
  { grade: 'S', range: '35–55%', color: '#a855f7', descDe: 'Endgame Sanctuary & Siege Ready', descEn: 'Endgame Sanctuary & Siege Ready' },
  { grade: 'A', range: '22–35%', color: '#38bdf8', descDe: 'Solides Transcendence / Rift Gear', descEn: 'Solid Transcendence / Rift Gear' },
  { grade: 'B', range: '12–22%', color: '#22c55e', descDe: 'Aufbau-Phase / Mid-Tier Unique', descEn: 'Progression / Mid-Tier Unique' },
  { grade: 'C', range: '5–12%', color: '#94a3b8', descDe: 'Frühes Max-Level / Special Gear', descEn: 'Early Max-Level / Special Gear' },
  { grade: 'D', range: '< 5%', color: '#64748b', descDe: 'Einstieg / Frischer Charakter', descEn: 'Starter / Fresh Character' }
];

const AION2_CLASS_STAT_FOCUS = {
  Gladiator: 'Attack · Crit Strike · Multi-Hit · Accuracy',
  Templar: 'Block / Defense · Max HP · Enmity · Crit Resist',
  Assassin: 'Crit Strike · Back Attack · Attack Speed · Double Hit',
  Ranger: 'Crit Strike · Attack · Multi-Hit · Accuracy',
  Sorcerer: 'Magic Boost · Magic Crit · Cast Speed · Magic Acc',
  Spiritmaster: 'Magic Boost · Magic Accuracy · DoT / Cooldown · Cast Speed',
  Cleric: 'Healing Boost · Cast Speed · Max HP · Magic Resist',
  Chanter: 'Attack · Crit Strike · Cooldown · Support Buffs',
  Brawler: 'Attack · Crit Strike · Attack Speed · Double Hit'
};

const ui = {
  subTab: 'live', // live | history | meta | protocol
  metric: 'dps', // dps | hps | damage
  logFilter: 'all', // all | damage | heal
  selectedCombatantId: null,
  selectedEncounter: ENCOUNTERS[0],
  npcapExpanded: false,
  devicesLoaded: false,
  devicesLoading: false,
  devicesInfo: { npcapInstalled: false, npcapPath: '', devices: [], error: null },
  selectedDevice: 'auto',
  bpfFilter: 'tcp',
  elevating: false,
  history: [],
  historyLoading: false,
  selectedHistoryId: null,
  selectedHistoryPlayerId: null,
  metaBoss: 'all',
  metaData: null,
  metaLoading: false,
  metaRegion: '',
  metaServer: '',
  metaSpecialtyClass: '',
  kiskMeta: null,
  kiskBattles: [],
  kiskError: null,
  specialtyMeta: null,
  specialtyLoading: false,
  showImportModal: false,
  importText: '',
  importing: false,
  protocol: null,
  protocolLoading: false,
  protocolSaving: false,
  lastSnapshot: null
};

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function fmtNum(ctx, n) {
  if (ctx?.formatNumber) return ctx.formatNumber(n);
  const v = Number(n || 0);
  if (Math.abs(v) >= 1_000_000) return `${(v / 1_000_000).toFixed(2)}M`;
  if (Math.abs(v) >= 1_000) return `${(v / 1_000).toFixed(1)}K`;
  return Math.round(v).toLocaleString();
}

function fmtDur(ctx, sec) {
  if (ctx?.formatDuration) return ctx.formatDuration(sec);
  const s = Math.max(0, Math.floor(Number(sec || 0)));
  const m = Math.floor(s / 60);
  const r = s % 60;
  return `${String(m).padStart(2, '0')}:${String(r).padStart(2, '0')}`;
}

function getClassColor(ctx, className) {
  const lower = String(className || '').trim().toLowerCase();
  if (lower === 'npc' || lower === 'dummy' || lower === 'mob' || lower === 'boss') return '#94a3b8';
  if (ctx?.classColor) return ctx.classColor(className);
  return ctx?.state?.settings?.classColors?.[className] || '#818cf8';
}

function getT(ctx) {
  if (typeof ctx?.t === 'function') return ctx.t;
  return (de, en) => (ctx?.state?.settings?.language === 'en' ? (en ?? de) : de);
}

const DUMMY_NAME_RX = /scarecrow|dummy|puppe|vogelscheuche|target\s*dummy|training\s*(dummy|scarecrow|target)/i;
const NPC_NAME_RX = /\b(boss|mob|npc|guard|turret|minion|summon|totem|construct|warder|sentinel)\b/i;
const UNRESOLVED_ENTITY_RX = /^(entity|player|target|unknown|templar|gladiator|assassin|ranger|sorcerer|spiritmaster|cleric|chanter|brawler)\s*#(\d+)$/i;
const GHOST_PLACEHOLDER_RX = /^(Cleric|Templar|Gladiator|Assassin|Ranger|Sorcerer|Spiritmaster|Chanter|Brawler|Player|Enemy)\s*#\d+$/i;

function filterGhostCombatants(list) {
  const arr = Array.isArray(list) ? list : [];
  if (arr.length === 0) return [];
  const hasRealNamedPlayer = arr.some((c) => {
    const n = String(c?.name || '').trim();
    if (!n || GHOST_PLACEHOLDER_RX.test(n)) return false;
    return !getNpcDummyInfo(c?.className, n).isNonPlayer;
  });
  if (!hasRealNamedPlayer) return arr;
  return arr.filter((c) => {
    const n = String(c?.name || '').trim();
    if (!GHOST_PLACEHOLDER_RX.test(n)) return true;
    const dmg = Number(c?.totalDamage || 0);
    const skills = Array.isArray(c?.topSkills) ? c.topSkills : (Array.isArray(c?.skills) ? c.skills : []);
    return !(dmg === 0 && skills.length === 0);
  });
}

function getHistoryGridColumns() {
  if (typeof window === 'undefined') return 3;
  const w = window.innerWidth || 1280;
  if (w <= 780) return 1;
  if (w <= 1080) return 2;
  return 3;
}

function getNpcDummyInfo(cls, name = '') {
  const c = String(cls || '').trim().toLowerCase();
  const n = String(name || '').trim();
  if (c === 'dummy' || DUMMY_NAME_RX.test(n)) {
    return { isNonPlayer: true, kind: 'Dummy', label: 'Dummy', color: '#94a3b8' };
  }
  if (c === 'npc' || c === 'mob' || c === 'boss' || c === 'monster' || c === 'enemy' || NPC_NAME_RX.test(n)) {
    return { isNonPlayer: true, kind: 'NPC', label: 'NPC', color: '#94a3b8' };
  }
  return { isNonPlayer: false, kind: '', label: cls || 'Unknown', color: null };
}

function renderNpcEmblem(size = 20, label = 'NPC') {
  const px = Math.max(12, Math.min(48, Number(size) || 20));
  const fs = Math.max(10, Math.round(px * 0.58));
  return `<span class="dps-npc-emblem" style="width:${px}px;height:${px}px;font-size:${fs}px;" title="🎯 ${esc(label)}">🎯</span>`;
}

function renderCombatantAvatar(cls, name = '', size = 20, explicitPath = '', ctx = null) {
  const npc = getNpcDummyInfo(cls, name);
  if (npc.isNonPlayer) return renderNpcEmblem(size, npc.label);
  return renderClassIconImg(cls, size, explicitPath, ctx);
}

function renderCombatantClassBadge(cls, name = '', ctx = null, compact = false) {
  const npc = getNpcDummyInfo(cls, name);
  const fs = compact ? '0.68rem' : '0.72rem';
  if (npc.isNonPlayer) {
    return `<span class="badge badge-npc" style="font-size:${fs};">🎯 ${esc(npc.label)}</span>`;
  }
  const color = getClassColor(ctx, cls);
  return `<span class="badge" style="background:${color}22;color:${color};border:1px solid ${color}55;font-size:${fs};">${esc(cls || 'Unknown')}</span>`;
}

function formatCombatantNameHtml(c, t, accentColor = '') {
  const rawName = String(c?.name || '').trim() || 'Unknown';
  const npc = getNpcDummyInfo(c?.className, rawName);
  if (npc.isNonPlayer) {
    return `<strong style="font-size:0.9rem;color:#cbd5e1;">${esc(rawName)}</strong>`;
  }
  const unresolvedMatch = rawName.match(UNRESOLVED_ENTITY_RX);
  const rawHashMatch = !unresolvedMatch ? rawName.match(/^#(\d+)$/) : null;
  if (unresolvedMatch || rawHashMatch || c?.isUnresolvedName) {
    const prefix = unresolvedMatch ? unresolvedMatch[1] : 'Entity';
    const idPart = unresolvedMatch ? `#${unresolvedMatch[2]}` : (rawHashMatch ? `#${rawHashMatch[1]}` : '');
    const tip = t(
      'Warte auf Spielername-Synchronisation (0x3645) — Entity-ID vorläufig angezeigt',
      'Awaiting player name sync (0x3645) — showing temporary entity ID'
    );
    return `<span class="dps-unresolved-name" title="${esc(tip)}"><span>${esc(prefix)}</span>${idPart ? ` <span class="dps-entity-tag mono">${esc(idPart)}</span>` : ''}</span>`;
  }
  const nameColor = c?.isSelf && accentColor ? accentColor : '#f8fafc';
  return `<strong style="font-size:0.9rem;color:${nameColor};">${esc(rawName)}</strong>`;
}

function formatLogActorHtml(rawName, isTarget = false) {
  const name = String(rawName || '').trim() || '-';
  const npc = getNpcDummyInfo('', name);
  if (npc.isNonPlayer) {
    return `<span class="muted" style="display:inline-flex;align-items:center;gap:4px;"><span style="font-size:0.78em;">🎯</span><span>${esc(name)}</span></span>`;
  }
  const m = name.match(UNRESOLVED_ENTITY_RX);
  if (m) {
    return `<span class="dps-unresolved-name" style="font-size:0.82rem;"><span>${esc(m[1])}</span> <span class="dps-entity-tag mono">#${esc(m[2])}</span></span>`;
  }
  return isTarget
    ? `<span class="muted">${esc(name)}</span>`
    : `<strong style="color:#f8fafc;">${esc(name)}</strong>`;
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

function getClassIcon(cls, explicitPath, ctx = null) {
  if (explicitPath && String(explicitPath).includes('/assets/classes/')) return explicitPath;
  if (typeof ctx?.getClassIconUrl === 'function') return ctx.getClassIconUrl(cls);
  if (typeof window !== 'undefined' && typeof window.getClassIconUrl === 'function') {
    return window.getClassIconUrl(cls);
  }
  return `/assets/classes/${getClassSlug(cls)}.png`;
}

function renderClassIconImg(cls, size = 20, explicitPath = '', ctx = null) {
  const url = getClassIcon(cls, explicitPath, ctx);
  const abbr = esc(String(cls || 'CL').slice(0, 2).toUpperCase());
  const px = Math.max(12, Math.min(48, Number(size) || 20));
  return `<span class="dps-icon-wrap" style="width:${px}px;height:${px}px;"><img src="${esc(url)}" alt="${esc(cls || 'Class')}" width="${px}" height="${px}" style="width:${px}px;height:${px}px;border-radius:6px;object-fit:contain;background:rgba(9,13,22,0.75);border:1px solid rgba(255,255,255,0.16);padding:1px;display:block;" onerror="if(!this.dataset.fb){this.dataset.fb='1';this.src='/assets/classes/gladiator.png';}else{this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline-flex';}" /><span class="skill-icon-sm skill-icon-fallback" style="display:none;width:${px}px;height:${px}px;font-size:${Math.max(8, Math.round(px * 0.45))}px;">${abbr}</span></span>`;
}

function renderSkillIcon(iconUrl, skillName, size = 20) {
  const url = String(iconUrl || '').trim();
  const initial = esc((skillName || 'S').slice(0, 1).toUpperCase());
  const px = Math.max(14, Math.min(40, Number(size) || 20));
  const fallbackSpan = `<span class="skill-icon-sm skill-icon-fallback" style="display:inline-flex;width:${px}px;height:${px}px;font-size:${Math.max(9, Math.round(px * 0.48))}px;">${initial}</span>`;
  if (!url) {
    return fallbackSpan;
  }
  return `<span class="dps-icon-wrap" style="width:${px}px;height:${px}px;"><img class="skill-icon-sm" src="${esc(url)}" alt="" loading="lazy" referrerpolicy="no-referrer" width="${px}" height="${px}" style="width:${px}px;height:${px}px;border-radius:5px;object-fit:cover;border:1px solid rgba(255,255,255,0.16);background:rgba(15,23,42,0.8);display:block;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='inline-flex';" /><span class="skill-icon-sm skill-icon-fallback" style="display:none;width:${px}px;height:${px}px;font-size:${Math.max(9, Math.round(px * 0.48))}px;">${initial}</span></span>`;
}

function getModeMeta(snapshot, t) {
  const mode = (snapshot?.mode || 'idle').toLowerCase();
  const active = Boolean(snapshot?.active);
  if (snapshot?.bossKilledHold && !snapshot?.inCombat) {
    return { label: `✓ ${t('BOSS GEHALTEN', 'BOSS HELD')}`, color: '#34d399', bg: 'rgba(16,185,129,0.18)', border: 'rgba(52,211,153,0.52)' };
  }
  if (mode === 'npcap' && active) {
    return { label: 'LIVE NPCAP', color: '#22c55e', bg: 'rgba(34,197,94,0.14)', border: 'rgba(34,197,94,0.42)' };
  }
  if (mode === 'simulator' && active) {
    return { label: t('LIVE-SIM (VORSCHAU)', 'LIVE-SIM (PREVIEW)'), color: '#38bdf8', bg: 'rgba(56,189,248,0.14)', border: 'rgba(56,189,248,0.42)' };
  }
  return { label: t('BEREIT', 'READY'), color: '#94a3b8', bg: 'rgba(148,163,184,0.12)', border: 'rgba(148,163,184,0.28)' };
}

function getOverlayCols(ctx) {
  const ov = ctx?.state?.settings?.overlay || {};
  return {
    showClassBadge: ov.showClassBadge !== false,
    showHpsColumn: ov.showHpsColumn !== false,
    showCritColumn: ov.showCritColumn !== false,
    showTotalColumn: ov.showTotalColumn !== false,
    showSkillIcons: ov.showSkillIcons !== false,
    barStyle: ov.barStyle || 'gradient'
  };
}

function buildBarBackground(color, pct, barStyle) {
  const w = Math.max(0, Math.min(100, Number(pct || 0)));
  if (barStyle === 'minimal') return `linear-gradient(90deg, ${color}28 0%, ${color}10 ${w}%, transparent ${w}%)`;
  if (barStyle === 'solid') return `linear-gradient(90deg, ${color}3b 0%, ${color}3b ${w}%, transparent ${w}%)`;
  return `linear-gradient(90deg, ${color}4d 0%, ${color}1c ${w}%, transparent ${w}%)`;
}

function sortCombatants(list, metric) {
  const arr = Array.isArray(list) ? [...list] : [];
  if (metric === 'hps') {
    arr.sort((a, b) => (b.hps || 0) - (a.hps || 0) || (b.totalHealing || 0) - (a.totalHealing || 0));
  } else if (metric === 'damage') {
    arr.sort((a, b) => (b.totalDamage || 0) - (a.totalDamage || 0));
  } else {
    arr.sort((a, b) => (b.dps || 0) - (a.dps || 0) || (b.totalDamage || 0) - (a.totalDamage || 0));
  }
  return arr;
}

function resolveSelfClass(snapshot, ctx) {
  const isValidPlayerClass = (v) => {
    const s = String(v || '').trim();
    if (!s) return false;
    const low = s.toLowerCase();
    return low !== 'unknown' && low !== 'npc' && low !== 'dummy' && low !== 'mob' && low !== 'boss';
  };
  const mode = String(snapshot?.mode || '').toLowerCase();
  const selfRow = (snapshot?.combatants || []).find((c) => c.isSelf && !getNpcDummyInfo(c.className, c.name).isNonPlayer);
  if (mode === 'simulator' && isValidPlayerClass(selfRow?.className)) {
    return selfRow.className;
  }
  const profileCls = ctx.state?.myCharacter?.profile?.className;
  if (isValidPlayerClass(profileCls)) return profileCls;
  if (isValidPlayerClass(selfRow?.className)) return selfRow.className;
  if (isValidPlayerClass(snapshot?.detectedSelfClass)) return snapshot.detectedSelfClass;
  if (isValidPlayerClass(ctx.state?.myCharacter?.className)) return ctx.state.myCharacter.className;
  return 'Gladiator';
}

function computeAdvancedCombatStats(c) {
  const total = Number(c?.totalDamage || 0);
  const hits = Number(c?.hits || 0);
  const multiDmg = Number(c?.multihitDamage ?? c?.multiHitDamage ?? 0);
  const baseDmg = Number(c?.baseDamage ?? (multiDmg > 0 ? Math.max(0, total - multiDmg) : total));
  const multiPct = total > 0 && multiDmg > 0 ? (multiDmg / total) * 100 : Number(c?.multiHitPercent ?? c?.multihitPercent ?? 0);
  const backAttacks = Number(c?.backAttacks ?? 0);
  const backPct = Number(c?.backAttackPercent ?? (hits > 0 && backAttacks > 0 ? (backAttacks / hits) * 100 : 0));
  const frontAttacks = Number(c?.frontAttacks ?? 0);
  const frontDmg = Number(c?.frontAttackDamage ?? c?.frontDamage ?? 0);
  const frontPctRaw = c?.frontAttackPercent ?? c?.frontPercent;
  const frontPct = (frontPctRaw !== undefined && frontPctRaw !== null && Number(frontPctRaw) > 0)
    ? Number(frontPctRaw)
    : (hits > 0 && frontAttacks > 0 ? (frontAttacks / hits) * 100 : Number(frontPctRaw || 0));
  const doublePct = Number(c?.doubleHitPercent ?? c?.doubleDamagePercent ?? (hits > 0 && c?.doubleHits ? (c.doubleHits / hits) * 100 : 0));
  return { baseDmg, multiDmg, multiPct, backAttacks, backPct, frontAttacks, frontDmg, frontPct, doublePct };
}

function renderRankMedallion(idx) {
  const rank = idx + 1;
  const cls = rank === 1 ? 'rank-1' : rank === 2 ? 'rank-2' : rank === 3 ? 'rank-3' : '';
  const prefix = rank === 1 ? '🥇 ' : rank === 2 ? '🥈 ' : rank === 3 ? '🥉 ' : '#';
  return `<span class="dps-rank-badge ${cls}">${prefix}${rank}</span>`;
}

function renderSkillDrawerHtml(combatant, ctx, isHistory = false) {
  const t = getT(ctx);
  if (!combatant) return '';
  const npc = getNpcDummyInfo(combatant.className, combatant.name);
  const color = npc.isNonPlayer ? npc.color : getClassColor(ctx, combatant.className);
  const skills = Array.isArray(combatant.topSkills) ? [...combatant.topSkills] : [];
  skills.sort((a, b) => (b.totalDamage || 0) - (a.totalDamage || 0));
  const maxSkillDmg = Math.max(1, ...skills.map((s) => Number(s.totalDamage || 0)));
  const adv = computeAdvancedCombatStats(combatant);
  const hitsTotal = Number(combatant.hits || 0);
  const backTip = [
    t('Rücken-Angriff (Back Attack)', 'Back Attack'),
    adv.backAttacks > 0 ? `${adv.backAttacks}${hitsTotal > 0 ? ` / ${hitsTotal}` : ''} ${t('Treffer', 'hits')}` : ''
  ].filter(Boolean).join(' · ');
  const frontTip = [
    t('Front-Angriff (Front-Schaden)', 'Front Attack (Front Damage)'),
    adv.frontAttacks > 0 ? `${adv.frontAttacks}${hitsTotal > 0 ? ` / ${hitsTotal}` : ''} ${t('Treffer', 'hits')}` : '',
    adv.frontDmg > 0 ? `${t('Front-Schaden', 'Front Dmg')}: ${fmtNum(ctx, adv.frontDmg)}` : ''
  ].filter(Boolean).join(' · ');

  return `
    <div class="drawer dps-skill-drawer" style="margin-top:12px;border-left:3px solid ${color};border-top:1px solid ${color}44;padding:14px 16px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:12px;">
        <div style="display:flex;align-items:center;gap:9px;flex-wrap:wrap;">
          ${renderCombatantAvatar(combatant.className, combatant.name, 30, combatant.classIconUrl, ctx)}
          <div>
            <div style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;">
              ${formatCombatantNameHtml(combatant, t, '#ffffff')}
              ${renderCombatantClassBadge(combatant.className, combatant.name, ctx, false)}
              ${!npc.isNonPlayer ? `<span class="pill">${esc(combatant.role || 'DPS')}</span>` : ''}
              ${combatant.isSelf && !npc.isNonPlayer ? `<span class="badge badge-accent">${t('Du', 'You')}</span>` : ''}
            </div>
          </div>
        </div>
        <div class="mono" style="display:flex;align-items:center;gap:7px;flex-wrap:wrap;font-size:0.78rem;">
          <span class="dps-metric-chip">DPS <strong style="color:${color};">${fmtNum(ctx, combatant.dps)}</strong></span>
          <span class="dps-metric-chip">${t('Basis', 'Base')} <strong>${fmtNum(ctx, adv.baseDmg)}</strong></span>
          <span class="dps-metric-chip">Multi-Hit <strong style="color:#38bdf8;">${fmtNum(ctx, adv.multiDmg)}</strong>${adv.multiPct > 0 ? ` (${adv.multiPct.toFixed(1)}%)` : ''}</span>
          <span class="dps-metric-chip">Crit <strong style="color:#f59e0b;">${Number(combatant.critPercent || 0).toFixed(1)}%</strong></span>
          <span class="dps-metric-chip" title="${esc(backTip)}">Back <strong style="color:#c084fc;">${adv.backPct.toFixed(1)}%</strong></span>
          <span class="dps-metric-chip dps-chip-front" title="${esc(frontTip)}">Front <strong style="color:#2dd4bf;">${adv.frontPct.toFixed(1)}%</strong></span>
          <span class="dps-metric-chip">Double <strong style="color:#4ade80;">${adv.doublePct.toFixed(1)}%</strong></span>
          <button type="button" class="btn btn-ghost btn-sm" data-close-drawer="${isHistory ? 'history' : 'live'}" title="${t('Schließen', 'Close')}">✕</button>
        </div>
      </div>

      ${adv.multiDmg > 0 ? `
        <div style="margin-bottom:12px;padding:8px 10px;border-radius:8px;background:rgba(7,11,20,0.62);border:1px solid rgba(148,163,184,0.12);">
          <div class="flex-between" style="font-size:0.74rem;margin-bottom:5px;">
            <span class="muted">${t('Basis-Schaden vs. Multi-Hit Verteilung', 'Base Damage vs. Multi-Hit Breakdown')}</span>
            <span class="mono">${t('Basis', 'Base')} <strong>${(100 - adv.multiPct).toFixed(1)}%</strong> · Multi-Hit <strong style="color:#38bdf8;">${adv.multiPct.toFixed(1)}%</strong></span>
          </div>
          <div style="display:flex;height:8px;border-radius:99px;overflow:hidden;background:rgba(148,163,184,0.14);">
            <div style="width:${Math.max(0, 100 - adv.multiPct).toFixed(1)}%;background:${color};"></div>
            <div style="width:${Math.min(100, adv.multiPct).toFixed(1)}%;background:linear-gradient(90deg,#38bdf8,#22d3ee);"></div>
          </div>
        </div>` : ''}

      ${skills.length === 0
        ? `<div class="muted" style="font-size:0.84rem;padding:8px 0;">${t('Noch keine Skill-Daten erfasst.', 'No skill breakdown captured yet.')}</div>`
        : `<div class="table-wrap">
            <table class="table">
              <thead>
                <tr>
                  <th>${t('Fertigkeit', 'Skill')}</th>
                  <th style="text-align:right;">${t('Schaden', 'Damage')}</th>
                  <th style="min-width:135px;">${t('Anteil', 'Share')}</th>
                  <th style="text-align:right;">${t('Treffer', 'Hits')}</th>
                  <th style="text-align:right;">Crit%</th>
                  <th style="text-align:right;">Multi-Hit</th>
                  <th style="text-align:right;">Max Hit</th>
                </tr>
              </thead>
              <tbody>
                ${skills.map((s) => {
                  const hits = Number(s.hits || 0);
                  const crits = Number(s.crits || 0);
                  const critPct = hits > 0 ? ((crits / hits) * 100).toFixed(1) : '0.0';
                  const share = Number(s.sharePercent || 0);
                  const barPct = Math.min(100, (Number(s.totalDamage || 0) / maxSkillDmg) * 100);
                  const sMulti = Number(s.multihitDamage ?? s.multiHitDamage ?? 0);
                  const sFrontHits = Number(s.frontAttacks || 0);
                  const sFrontDmg = Number(s.frontAttackDamage ?? s.frontDamage ?? 0);
                  const sBackHits = Number(s.backAttacks || 0);
                  const sFrontPct = Number(s.frontAttackPercent ?? (hits > 0 && sFrontHits > 0 ? (sFrontHits / hits) * 100 : 0));
                  const sFrontTip = sFrontHits > 0
                    ? `${t('Front-Angriffe', 'Front Attacks')}: ${sFrontHits}${hits > 0 ? `/${hits}` : ''} (${sFrontPct.toFixed(1)}%)${sFrontDmg > 0 ? ` · ${t('Front-Schaden', 'Front Dmg')}: ${fmtNum(ctx, sFrontDmg)}` : ''}`
                    : '';
                  const sPosTip = [
                    sFrontTip,
                    sBackHits > 0 ? `${t('Rücken-Angriffe', 'Back Attacks')}: ${sBackHits}${hits > 0 ? `/${hits}` : ''} (${hits > 0 ? ((sBackHits / hits) * 100).toFixed(1) : '0.0'}%)` : ''
                  ].filter(Boolean).join(' · ');
                  return `
                    <tr>
                      <td>
                        <div style="display:flex;align-items:center;gap:9px;">
                          ${renderSkillIcon(s.iconUrl, s.skillName, 24)}
                          <div style="min-width:0;display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                            <strong style="font-size:0.87rem;color:#f8fafc;">${esc(s.skillName)}</strong>
                            ${s.skillCode ? `<span class="mono text-muted" style="font-size:0.7rem;">#${s.skillCode}</span>` : ''}
                            ${sFrontHits > 0
                              ? `<span class="badge dps-chip-front mono" style="font-size:0.64rem;padding:1px 6px;background:rgba(45,212,191,0.14);color:#2dd4bf;border:1px solid rgba(45,212,191,0.42);" title="${esc(sFrontTip)}">Front ${sFrontPct.toFixed(0)}% (${sFrontHits})</span>`
                              : ''}
                          </div>
                        </div>
                      </td>
                      <td class="mono" style="text-align:right;font-weight:700;">${fmtNum(ctx, s.totalDamage)}</td>
                      <td>
                        <div style="display:flex;align-items:center;gap:8px;">
                          <div class="progress-bar" style="flex:1;height:6px;">
                            <div class="progress-fill" style="width:${barPct.toFixed(1)}%;background:linear-gradient(90deg, ${color}, ${color}aa);"></div>
                          </div>
                          <span class="mono" style="min-width:42px;text-align:right;font-size:0.8rem;font-weight:700;">${share.toFixed(1)}%</span>
                        </div>
                      </td>
                      <td class="mono" style="text-align:right;" title="${esc(sPosTip)}">${hits}</td>
                      <td class="mono" style="text-align:right;color:#f59e0b;font-weight:700;">${critPct}%</td>
                      <td class="mono" style="text-align:right;color:#38bdf8;">${sMulti > 0 ? fmtNum(ctx, sMulti) : '—'}</td>
                      <td class="mono" style="text-align:right;font-weight:700;">${fmtNum(ctx, s.maxHit)}</td>
                    </tr>`;
                }).join('')}
              </tbody>
            </table>
          </div>`
      }
    </div>
  `;
}

function renderMeterTableHtml(snapshot, ctx) {
  const t = ctx.t || ((de) => de);
  const cols = getOverlayCols(ctx);
  const list = sortCombatants(filterGhostCombatants(snapshot?.combatants), ui.metric);

  if (list.length === 0) {
    return `
      <div class="empty-state" style="padding:28px 16px;">
        <div style="font-size:1.3rem;margin-bottom:6px;">⚔</div>
        <div style="font-weight:700;font-size:0.95rem;color:var(--text-primary);margin-bottom:4px;">${t('Warte auf Kampfdaten', 'Waiting for combat data')}</div>
        <div class="muted" style="font-size:0.83rem;">${t('Npcap erkennt AION2.exe automatisch — oder starte die Live-Simulation zum Testen.', 'Npcap auto-detects AION2.exe — or toggle Live Simulation (Preview) to test settings.')}</div>
      </div>`;
  }

  const maxPrimary = Math.max(1, ...list.map((c) => {
    if (ui.metric === 'hps') return Number(c.hps || 0);
    if (ui.metric === 'damage') return Number(c.totalDamage || 0);
    return Number(c.dps || 0);
  }));

  const metricLabel = ui.metric === 'hps' ? 'HPS' : ui.metric === 'damage' ? t('Schaden', 'Damage') : 'DPS';

  return `
    <div style="overflow-x:auto;">
      <table class="dps-meter-table">
        <thead>
          <tr>
            <th style="width:54px;">#</th>
            <th>${t('Spieler & Klasse', 'Player & Class')}</th>
            <th style="text-align:right;">${metricLabel}</th>
            <th style="text-align:right;">${t('Anteil', 'Share')}</th>
            ${cols.showTotalColumn ? `<th style="text-align:right;">${t('Gesamt (Basis/Multi)', 'Total (Base/Multi)')}</th>` : ''}
            ${cols.showCritColumn ? `<th style="text-align:right;">Crit%</th>` : ''}
            <th style="text-align:right;">Back%</th>
            <th style="text-align:right;">Front%</th>
            <th style="text-align:right;">Double%</th>
            <th style="text-align:right;">Max Hit</th>
          </tr>
        </thead>
        <tbody>
          ${list.map((c, idx) => {
            const npc = getNpcDummyInfo(c.className, c.name);
            const color = npc.isNonPlayer ? '#64748b' : getClassColor(ctx, c.className);
            const primaryVal = ui.metric === 'hps' ? Number(c.hps || 0) : ui.metric === 'damage' ? Number(c.totalDamage || 0) : Number(c.dps || 0);
            const pct = (primaryVal / maxPrimary) * 100;
            const isSelected = ui.selectedCombatantId === c.id;
            const rowBg = buildBarBackground(color, pct, cols.barStyle);
            const highlightStyle = c.isSelf && !npc.isNonPlayer
              ? `box-shadow:inset 4px 0 0 ${color}, 0 0 0 1px ${color}88, 0 4px 16px ${color}1f;`
              : isSelected
                ? `box-shadow:inset 4px 0 0 var(--accent, #818cf8), 0 0 0 1px var(--accent, #818cf8);`
                : `box-shadow:inset 3px 0 0 ${color}cc;`;
            const shareVal = ui.metric === 'hps'
              ? (() => {
                  const sumH = list.reduce((acc, x) => acc + Number(x.totalHealing || 0), 0);
                  return sumH > 0 ? ((Number(c.totalHealing || 0) / sumH) * 100) : 0;
                })()
              : Number(c.damageSharePercent || 0);
            const adv = computeAdvancedCombatStats(c);

            return `
              <tr data-combatant-id="${esc(c.id)}" style="cursor:pointer;background:${rowBg}, rgba(11,16,29,0.88);${highlightStyle}">
                <td>${renderRankMedallion(idx)}</td>
                <td>
                  <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
                    ${renderCombatantAvatar(c.className, c.name, 24, c.classIconUrl, ctx)}
                    ${formatCombatantNameHtml(c, t, color)}
                    ${cols.showClassBadge
                      ? renderCombatantClassBadge(c.className, c.name, ctx, true)
                      : ''}
                    ${c.isSelf && !npc.isNonPlayer ? `<span class="badge" style="font-size:0.66rem;background:${color}22;border-color:${color}80;color:${color};">★ ${t('Du', 'You')}</span>` : ''}
                  </div>
                </td>
                <td class="mono" style="text-align:right;font-weight:800;font-size:0.94rem;color:${ui.metric === 'hps' ? '#4ade80' : '#ffffff'};">${fmtNum(ctx, primaryVal)}</td>
                <td class="mono" style="text-align:right;font-weight:700;color:var(--text-secondary);">${shareVal.toFixed(1)}%</td>
                ${cols.showTotalColumn ? `
                  <td class="mono" style="text-align:right;">
                    <div style="font-weight:700;">${fmtNum(ctx, ui.metric === 'hps' ? c.totalHealing : c.totalDamage)}</div>
                    ${ui.metric !== 'hps' && adv.multiDmg > 0
                      ? `<div style="font-size:0.69rem;color:#38bdf8;">${fmtNum(ctx, adv.baseDmg)} + ${fmtNum(ctx, adv.multiDmg)}M</div>`
                      : ''}
                  </td>` : ''}
                ${cols.showCritColumn ? `<td class="mono" style="text-align:right;color:#fbbf24;font-weight:700;">${Number(c.critPercent || 0).toFixed(1)}%</td>` : ''}
                <td class="mono" style="text-align:right;color:#c084fc;font-weight:600;">${adv.backPct.toFixed(1)}%</td>
                <td class="mono" style="text-align:right;color:#2dd4bf;font-weight:600;" title="${esc(adv.frontDmg > 0 ? `${t('Front-Schaden', 'Front Dmg')}: ${fmtNum(ctx, adv.frontDmg)}` : `${adv.frontAttacks} ${t('Front-Treffer', 'front hits')}`)}">${adv.frontPct.toFixed(1)}%</td>
                <td class="mono" style="text-align:right;color:#4ade80;font-weight:600;">${adv.doublePct.toFixed(1)}%</td>
                <td class="mono" style="text-align:right;font-weight:700;">${fmtNum(ctx, c.maxHit)}</td>
              </tr>`;
          }).join('')}
        </tbody>
      </table>
    </div>
    <div class="text-muted" style="font-size:0.76rem;margin-top:8px;display:flex;align-items:center;gap:6px;">
      <span>💡</span>
      <span>${t('Klicke auf einen Spieler für die detaillierte Skill-Aufschlüsselung inkl. PlayNC Skill-Icons & Base/Multi-Hit.', 'Click any player row for detailed Skill Breakdown with official PlayNC skill icons & Base/Multi-Hit split.')}</span>
    </div>
  `;
}

function renderLogEventsHtml(snapshot, ctx) {
  const t = ctx.t || ((de) => de);
  const events = Array.isArray(snapshot?.recentEvents) ? snapshot.recentEvents : [];
  const filtered = events.filter((ev) => {
    const tp = (ev.type || 'damage').toLowerCase();
    if (ui.logFilter === 'damage') return tp === 'damage';
    if (ui.logFilter === 'heal') return tp === 'heal';
    return true;
  });

  if (filtered.length === 0) {
    return `<div class="muted" style="padding:22px;text-align:center;font-size:0.84rem;">${t('Keine passenden Kampf-Events.', 'No matching combat events.')}</div>`;
  }

  return filtered.slice(0, 45).map((ev) => {
    const tp = (ev.type || 'damage').toLowerCase();
    const isHeal = tp === 'heal';
    const isBuff = tp === 'buff';
    const amountColor = isHeal ? '#4ade80' : isBuff ? '#38bdf8' : ev.isCrit ? '#fbbf24' : '#f87171';
    const badgeBorder = isHeal ? 'rgba(34,197,94,0.4)' : isBuff ? 'rgba(56,189,248,0.4)' : ev.isCrit ? 'rgba(245,158,11,0.52)' : 'rgba(239,68,68,0.34)';
    const critBadge = ev.isCrit
      ? `<span class="badge" style="background:rgba(245,158,11,0.18);color:#fbbf24;border:1px solid rgba(245,158,11,0.5);font-size:0.66rem;">CRIT ★</span>`
      : '';
    const backBadge = ev.isBackAttack
      ? `<span class="badge" style="background:rgba(192,132,252,0.16);color:#d8b4fe;border:1px solid rgba(192,132,252,0.48);font-size:0.65rem;">BACK</span>`
      : '';
    const frontBadge = (ev.isFrontAttack || String(ev.attackAngle || '').toLowerCase() === 'front')
      ? `<span class="badge dps-chip-front" style="background:rgba(45,212,191,0.16);color:#2dd4bf;border:1px solid rgba(45,212,191,0.48);font-size:0.65rem;">FRONT</span>`
      : '';
    const doubleBadge = ev.isDoubleDamage
      ? `<span class="badge" style="background:rgba(74,222,128,0.16);color:#4ade80;border:1px solid rgba(74,222,128,0.48);font-size:0.65rem;">DOUBLE</span>`
      : '';
    const multiBadge = Number(ev.multihitCount || ev.multiHitCount || 0) > 0
      ? `<span class="badge" style="background:rgba(56,189,248,0.16);color:#7dd3fc;border:1px solid rgba(56,189,248,0.48);font-size:0.65rem;">×${ev.multihitCount || ev.multiHitCount} MULTI</span>`
      : '';

    return `
      <div class="dps-log-row ${ev.isCrit ? 'is-crit' : ''} ${isHeal ? 'is-heal' : ''}">
        <div style="display:flex;align-items:center;gap:8px;min-width:0;flex-wrap:wrap;">
          <span class="mono text-muted" style="font-size:0.74rem;min-width:54px;">${esc(ev.timestamp || '')}</span>
          ${formatLogActorHtml(ev.source, false)}
          <span class="text-muted">→</span>
          ${formatLogActorHtml(ev.target, true)}
          <span class="pill" style="display:inline-flex;align-items:center;gap:6px;padding:3px 9px;font-size:0.76rem;border-color:rgba(148,163,184,0.24);">
            ${renderSkillIcon(ev.skillIconUrl, ev.skill, 20)}
            <span style="color:#e2e8f0;">${esc(ev.skill)}</span>
          </span>
          ${critBadge}${doubleBadge}${backBadge}${frontBadge}${multiBadge}
        </div>
        <span class="dps-dmg-badge" style="color:${amountColor};border-color:${badgeBorder};">
          ${isHeal ? '+' : ''}${fmtNum(ctx, ev.amount)}
        </span>
      </div>`;
  }).join('');
}

function renderNpcapTelemetryStrip(snapshot, ctx) {
  const t = getT(ctx);
  const isCap = (snapshot?.mode || '').toLowerCase() === 'npcap' && Boolean(snapshot?.active);
  const isAdmin = ctx.state?.health?.isAdmin;
  const gameFound = Boolean(snapshot?.gameProcessDetected);
  const synced = Boolean(snapshot?.streamSynchronized);
  const pingMs = Number(snapshot?.pingMs || ctx.state?.livePing?.pingMs || 0);
  const pingCol = pingMs <= 0 ? '#94a3b8' : pingMs <= 55 ? '#4ade80' : pingMs <= 115 ? '#fbbf24' : '#f87171';

  return `
    <div class="dps-telemetry-bar">
      <div class="dps-telemetry-metrics">
        <span class="badge ${gameFound ? 'badge-live' : 'badge-idle'}" data-live="gameProcBadge">
          <span class="dot ${gameFound ? 'dot-online live-pulse' : 'dot-maintenance'}"></span>
          AION2.exe: ${gameFound ? t('Erkannt', 'Detected') : t('Nicht aktiv', 'Not running')}
        </span>
        <span class="badge ${synced ? 'badge-live' : isCap ? 'badge-sim' : 'badge-idle'}" data-live="npcapSyncPill">
          ${synced ? `● Sync · Port :${snapshot?.lockedPort || '?'}` : isCap ? t('◌ Suche Port/Heartbeat…', '◌ Scanning Port/Heartbeat…') : t('Npcap Standby', 'Npcap Standby')}
        </span>
        <span class="dps-metric-chip">Frames <strong data-live="framesDecoded">${fmtNum(ctx, snapshot?.framesDecoded || 0)}</strong></span>
        <span class="dps-metric-chip">LZ4 <strong data-live="lz4Decoded">${fmtNum(ctx, snapshot?.lz4BundlesDecoded || 0)}</strong></span>
        <span class="dps-metric-chip">${t('Pakete', 'Packets')} <strong data-live="packets">${fmtNum(ctx, snapshot?.packetsCaptured || 0)} / ${fmtNum(ctx, snapshot?.combatPacketsMatched || 0)}</strong></span>
        <span class="dps-metric-chip">Ping <strong data-live="dpsPing" style="color:${pingCol};">${pingMs > 0 ? `${Math.round(pingMs)} ms` : '-- ms'}</strong></span>
      </div>
      <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
        ${isAdmin === false ? `
          <button type="button" class="btn btn-warning btn-sm btn-cta" data-dps-elevate ${ui.elevating ? 'disabled' : ''}>
            🛡 ${ui.elevating ? t('Starte neu…', 'Restarting…') : t('Admin-Neustart (Npcap)', 'Admin Restart (Npcap)')}
          </button>` : ''}
        <button type="button" class="btn btn-sm" data-dps-toggle-npcap>
          📡 ${t('Adapter & Npcap', 'Adapter & Npcap')} ${ui.npcapExpanded ? '▲' : '▼'}
        </button>
      </div>
    </div>
  `;
}

function renderNpcapPanelHtml(snapshot, ctx) {
  const t = ctx.t || ((de) => de);
  const isCap = (snapshot?.mode || '').toLowerCase() === 'npcap' && Boolean(snapshot?.active);
  const info = ui.devicesInfo;
  const statusColor = info.npcapInstalled ? '#22c55e' : '#f59e0b';
  const statusText = ui.devicesLoading
    ? t('Prüfe Npcap…', 'Checking Npcap…')
    : info.npcapInstalled
      ? t('Npcap bereit', 'Npcap Ready')
      : t('Npcap fehlt', 'Npcap Missing');
  const devices = Array.isArray(info.devices) ? info.devices : [];

  return `
    <div class="panel" style="margin-top:12px;padding:14px;border-color:rgba(var(--accent-rgb),0.28);">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          <strong style="font-size:0.9rem;">${t('Npcap Passive Paket-Aufzeichnung', 'Npcap Passive Packet Capture')}</strong>
          <span class="badge" style="background:${statusColor}1c;color:${statusColor};border:1px solid ${statusColor}4d;" title="${esc(info.npcapPath || '')}">${statusText}</span>
          ${info.npcapPath ? `<span class="mono text-muted" style="font-size:0.74rem;">${esc(info.npcapPath)}</span>` : ''}
        </div>
        <button type="button" class="btn btn-sm" data-dps-refresh-devices>↻ ${t('Adapter laden', 'Refresh Devices')}</button>
      </div>
      ${info.error ? `<div class="alert-banner" style="margin-bottom:10px;">⚠ ${esc(info.error)}</div>` : ''}
      <div class="dps-npcap-grid">
        <div class="form-group">
          <label class="form-label">${t('Netzwerk-Adapter', 'Network Interface')}</label>
          <select class="select" data-dps-device>
            <option value="auto" ${!ui.selectedDevice || ui.selectedDevice === 'auto' ? 'selected' : ''}>⚡ ${t('Auto-Detect Aion 2 (Alle Adapter + ExitLag/VPN)', 'Auto-Detect Aion 2 (All Adapters + ExitLag/VPN)')}</option>
            ${devices.map((d) => {
              const label = `${d.description || d.name}${d.ipAddress ? ` (${d.ipAddress})` : ''}`;
              return `<option value="${esc(d.name)}" ${ui.selectedDevice === d.name ? 'selected' : ''}>${esc(label)}</option>`;
            }).join('')}
          </select>
        </div>
        ${ctx.state?.health?.isAdminClient ? `
        <div class="form-group">
          <label class="form-label">BPF Filter</label>
          <input class="input mono" data-dps-bpf type="text" value="${esc(ui.bpfFilter)}" placeholder="tcp" />
        </div>` : ''}
        <button type="button" class="btn btn-cta ${isCap ? 'btn-danger' : 'btn-primary'}" data-dps-cap-btn>
          ${isCap ? `⏹ ${t('Capture stoppen', 'Stop Capture')}` : `⚡ ${t('Live Capture starten', 'Start Capture')}`}
        </button>
      </div>
    </div>
  `;
}

function computeEncounterTelemetry(enc, list) {
  const safeList = Array.isArray(list) ? list : [];
  const partyDps = Number(enc?.partyDps || safeList.reduce((acc, c) => acc + Number(c.dps || 0), 0));
  const partyTotalDamage = Number(enc?.partyTotalDamage || safeList.reduce((acc, c) => acc + Number(c.totalDamage || 0), 0));
  const partyHps = safeList.reduce((acc, c) => acc + Number(c.hps || 0), 0);

  const dmgDealers = safeList.filter((c) => Number(c.totalDamage || 0) > 0 || Number(c.hits || 0) > 0);
  const sample = dmgDealers.length > 0 ? dmgDealers : safeList;
  const totalHits = sample.reduce((acc, c) => acc + Number(c.hits || 0), 0);
  const sumCrits = sample.reduce((acc, c) => acc + Number(c.crits || 0), 0);
  const sumBackHits = sample.reduce((acc, c) => acc + Number(c.backAttacks || 0), 0);
  const sumFrontHits = sample.reduce((acc, c) => acc + Number(c.frontAttacks || 0), 0);
  const sumTotalDmg = sample.reduce((acc, c) => acc + Number(c.totalDamage || 0), 0);
  const sumMultiDmg = sample.reduce((acc, c) => acc + computeAdvancedCombatStats(c).multiDmg, 0);

  const avgOf = (fn) => (sample.length > 0 ? sample.reduce((acc, c) => acc + fn(c), 0) / sample.length : 0);

  const avgCritPct = totalHits > 0 && sumCrits > 0
    ? (sumCrits / totalHits) * 100
    : avgOf((c) => Number(c.critPercent || 0));
  const avgMultiPct = sumTotalDmg > 0 && sumMultiDmg > 0
    ? (sumMultiDmg / sumTotalDmg) * 100
    : avgOf((c) => computeAdvancedCombatStats(c).multiPct);
  const avgBackPct = totalHits > 0 && sumBackHits > 0
    ? (sumBackHits / totalHits) * 100
    : avgOf((c) => computeAdvancedCombatStats(c).backPct);
  const avgFrontPct = totalHits > 0 && sumFrontHits > 0
    ? (sumFrontHits / totalHits) * 100
    : avgOf((c) => computeAdvancedCombatStats(c).frontPct);

  let topMaxHit = 0;
  let topMaxHitPlayer = '';
  for (const c of safeList) {
    const mh = Number(c.maxHit || 0);
    if (mh > topMaxHit) {
      topMaxHit = mh;
      topMaxHitPlayer = String(c.name || '').trim();
    }
  }

  return {
    partyDps,
    partyTotalDamage,
    partyHps,
    combatantCount: safeList.length,
    avgCritPct,
    avgMultiPct,
    avgBackPct,
    avgFrontPct,
    topMaxHit,
    topMaxHitPlayer
  };
}

function renderHistoryTabHtml(ctx) {
  const t = ctx.t || ((de) => de);
  if (ui.historyLoading) {
    return `<div class="card muted" style="padding:28px;text-align:center;">${t('Lade Kampf-Historie…', 'Loading combat history…')}</div>`;
  }
  const items = Array.isArray(ui.history) ? ui.history : [];
  const selectedIdx = items.findIndex((h) => h.id === ui.selectedHistoryId);
  const selected = selectedIdx >= 0 ? items[selectedIdx] : null;
  const gridCols = getHistoryGridColumns();
  ui.historyGridCols = gridCols;
  const insertAfterIdx = selectedIdx >= 0
    ? Math.min(items.length - 1, Math.floor(selectedIdx / gridCols) * gridCols + (gridCols - 1))
    : -1;
  const fallbackCls = ctx.state?.myCharacter?.profile?.className || ctx.state?.myCharacter?.className || 'Gladiator';
  const locale = ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE';

  return `
    <div class="stack gap-md">
      <div class="card">
        <div class="card-header">
          <div>
            <h3 class="card-title">🏆 ${t('Visuelle Kampf-Historie', 'Visual Combat History')} <span class="pill mono">${items.length}</span></h3>
            <p class="card-subtitle">${t('Jeder gespeicherte Kampf zeigt das echte Aion-2-Boss-Porträt. Klicke eine Karte an, um die Details direkt darunter aufzuklappen.', 'Every saved encounter displays its authentic Aion 2 Boss Portrait. Click any card to expand details directly beneath it.')}</p>
          </div>
          <div class="flex gap-sm flex-wrap">
            ${items.length > 0 ? `<button type="button" class="btn btn-sm btn-cta" data-export-logs>⬇ ${t('Logs exportieren (JSON)', 'Export Logs (JSON)')}</button>` : ''}
            <button type="button" class="btn btn-sm" data-history-refresh>↻ ${t('Aktualisieren', 'Refresh')}</button>
          </div>
        </div>

        ${items.length === 0
          ? `<div class="empty-state" style="padding:30px 16px;">
              <div style="font-size:1.35rem;margin-bottom:6px;">🏆</div>
              <div style="font-weight:700;color:var(--text-primary);margin-bottom:4px;">${t('Noch keine archivierten Kämpfe', 'No archived encounters yet')}</div>
              <div class="muted" style="font-size:0.83rem;">${t('Kämpfe über 3 Sekunden werden beim Kampfende oder über „Reset & Speichern“ automatisch archiviert.', 'Encounters longer than 3 seconds are automatically archived when combat ends or on Reset & Save.')}</div>
            </div>`
          : `<div class="grid-3" data-history-grid style="gap:12px;">
              ${items.map((h, idx) => {
                const cleanCombatants = filterGhostCombatants(h.combatants);
                const selfPlayer = cleanCombatants.find((c) => c.isSelf && !getNpcDummyInfo(c.className, c.name).isNonPlayer);
                const firstPlayer = cleanCombatants.find((c) => !getNpcDummyInfo(c.className, c.name).isNonPlayer);
                const topNpc = getNpcDummyInfo(h.topPlayerClass, h.topPlayerName);
                const bannerClass = selfPlayer?.className
                  || (!topNpc.isNonPlayer && h.topPlayerClass ? h.topPlayerClass : '')
                  || firstPlayer?.className
                  || fallbackCls;
                const topColor = getClassColor(ctx, bannerClass);
                const banner = h.bannerColor || topColor || '#6366f1';
                const isDummy = Boolean(h.isDummy || DUMMY_NAME_RX.test(`${h.encounterName || ''} ${h.bossName || ''}`));
                const isBossKill = !isDummy && Boolean(h.bossKilled || h.bossKilledHold || (h.bossName && !/^(aion\s*2\s*live|live|bereit|ready)$/i.test(String(h.bossName).trim())));
                const isOpen = ui.selectedHistoryId === h.id;
                const dt = h.timestampUtc ? new Date(h.timestampUtc).toLocaleString(locale, { dateStyle: 'short', timeStyle: 'short' }) : '';
                const bossTitle = h.bossName || h.encounterName || 'Aion 2 Live';
                const instTitle = h.instanceName || (isDummy ? t('Trainings-Arena', 'Training Arena') : t('Live Begegnung', 'Live Encounter'));
                const topClsCol = topNpc.isNonPlayer ? '#94a3b8' : getClassColor(ctx, h.topPlayerClass || bannerClass);

                const cardHtml = `
                  <div class="dps-history-card" data-history-inspect="${esc(h.id)}" style="border-color:${isOpen ? banner : 'rgba(148,163,184,0.2)'};box-shadow:${isOpen ? `0 0 0 1px ${banner}, 0 14px 34px ${banner}30` : ''};">
                    <div style="position:relative;padding:13px 14px;background:linear-gradient(135deg, ${banner}42 0%, rgba(15,23,42,0.94) 72%);border-bottom:1px solid rgba(255,255,255,0.08);">
                      <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-bottom:9px;flex-wrap:wrap;">
                        <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;min-width:0;">
                          <span class="pill" style="font-size:0.68rem;border-color:${banner}77;background:rgba(9,13,22,0.72);color:#e2e8f0;max-width:165px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;" title="${esc(instTitle)}">${esc(instTitle)}</span>
                          ${isBossKill
                            ? `<span class="badge" style="font-size:0.64rem;background:rgba(34,197,94,0.18);color:#86efac;border:1px solid rgba(34,197,94,0.48);">☠ ${t('Boss-Kill', 'Boss Kill')}</span>`
                            : isDummy
                              ? `<span class="badge" style="font-size:0.64rem;background:rgba(56,189,248,0.18);color:#7dd3fc;border:1px solid rgba(56,189,248,0.48);">🎯 Dummy</span>`
                              : `<span class="pill mono" style="font-size:0.64rem;text-transform:uppercase;background:rgba(9,13,22,0.72);">${esc(h.mode || 'live')}</span>`}
                        </div>
                        <span class="pill mono" style="font-size:0.71rem;font-weight:700;background:rgba(9,13,22,0.82);border-color:rgba(148,163,184,0.34);color:#f8fafc;">⏱ ${fmtDur(ctx, h.durationSeconds)}</span>
                      </div>
                      <div style="display:flex;align-items:center;gap:11px;">
                        <div style="width:48px;height:48px;border-radius:11px;display:grid;place-items:center;background:rgba(9,13,22,0.92);border:1.5px solid ${isBossKill ? 'rgba(251,191,36,0.68)' : topColor};box-shadow:0 0 16px ${isBossKill ? 'rgba(251,191,36,0.28)' : `${topColor}36`};flex-shrink:0;overflow:hidden;">
                          <img src="${esc(h.bossIconUrl && !String(h.bossIconUrl).startsWith('/assets/classes/') ? h.bossIconUrl : getClassIcon(bannerClass, h.playerClassIconUrl, ctx))}" alt="${esc(bossTitle)}" width="46" height="46" referrerpolicy="no-referrer" style="width:100%;height:100%;object-fit:cover;" onerror="if(!this.dataset.fb){this.dataset.fb='1';this.src='${esc(getClassIcon(bannerClass, h.playerClassIconUrl, ctx))}';this.style.objectFit='contain';this.style.padding='4px';}else{this.style.display='none';}" />
                        </div>
                        <div style="min-width:0;flex:1;">
                          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                            <div style="font-weight:800;font-size:0.95rem;color:#ffffff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${esc(bossTitle)}">${esc(bossTitle)}</div>
                            <span class="badge" style="background:${topColor}26;color:${topColor};border:1px solid ${topColor}66;font-size:0.64rem;">${esc(bannerClass)}</span>
                          </div>
                          <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;margin-top:4px;font-size:0.72rem;" class="text-muted mono">
                            <span>${esc(dt)}</span>
                            <span title="${esc(t('Spieler im Kampf', 'Combatants in encounter'))}">👥 ${cleanCombatants.length}</span>
                          </div>
                        </div>
                      </div>
                    </div>

                    <div style="padding:11px 14px;display:flex;flex-direction:column;gap:9px;flex:1;">
                      <div style="display:grid;grid-template-columns:1fr 1fr;gap:8px;">
                        <div class="dps-kpi-tile" style="padding:7px 10px;">
                          <div class="dps-kpi-label">${t('Party DPS', 'Party DPS')}</div>
                          <div class="mono" style="font-weight:800;font-size:0.98rem;color:var(--accent);margin-top:2px;">${fmtNum(ctx, h.partyDps)}</div>
                        </div>
                        <div class="dps-kpi-tile" style="padding:7px 10px;">
                          <div class="dps-kpi-label">${t('Gesamtschaden', 'Total Damage')}</div>
                          <div class="mono" style="font-weight:700;font-size:0.93rem;color:#f8fafc;margin-top:2px;">${fmtNum(ctx, h.partyTotalDamage)}</div>
                        </div>
                      </div>

                      <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;font-size:0.78rem;">
                        <span class="text-muted">${t('Top DPS', 'Top DPS')}:</span>
                        <span class="badge ${topNpc.isNonPlayer ? 'badge-npc' : ''}" style="${topNpc.isNonPlayer ? 'font-size:0.72rem;' : `background:${topClsCol}1e;color:${topClsCol};border:1px solid ${topClsCol}55;font-size:0.72rem;`}display:inline-flex;align-items:center;gap:5px;max-width:75%;overflow:hidden;">
                          ${renderCombatantAvatar(h.topPlayerClass || bannerClass, h.topPlayerName || '', 15, '', ctx)}
                          <span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">${esc(h.topPlayerName || '-')} · ${fmtNum(ctx, h.topPlayerDps)}</span>
                        </span>
                      </div>

                      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;padding-top:8px;margin-top:auto;border-top:1px solid rgba(148,163,184,0.12);">
                        <button type="button" class="btn btn-sm ${isOpen ? 'btn-primary' : ''}" data-history-inspect="${esc(h.id)}" style="flex:1;">
                          ${isOpen ? `▲ ${t('Details geöffnet', 'Viewing Details')}` : `🔎 ${t('Analysieren', 'Inspect')}`}
                        </button>
                        <button type="button" class="btn btn-danger btn-sm" data-history-delete="${esc(h.id)}" title="${t('Kampf löschen', 'Delete encounter')}">
                          🗑
                        </button>
                      </div>
                    </div>
                  </div>`;

                if (selected && idx === insertAfterIdx) {
                  return `${cardHtml}
                    <div class="dps-inline-detail-slot" data-history-inline-detail="${esc(selected.id)}" style="grid-column: 1 / -1;">
                      ${renderHistoryDetailHtml(selected, ctx)}
                    </div>`;
                }
                return cardHtml;
              }).join('')}
            </div>`
        }
      </div>
    </div>
  `;
}

function renderHistoryDetailHtml(enc, ctx) {
  const t = ctx.t || ((de) => de);
  const locale = ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE';
  const cleanCombatants = filterGhostCombatants(enc.combatants);
  const list = sortCombatants(cleanCombatants, 'dps');
  const maxDps = Math.max(1, ...list.map((c) => Number(c.dps || 0)));
  const activePlayer = list.find((c) => c.id === ui.selectedHistoryPlayerId) || list[0] || null;
  const isDummy = Boolean(enc.isDummy || DUMMY_NAME_RX.test(`${enc.encounterName || ''} ${enc.bossName || ''}`));
  const isBossKill = !isDummy && Boolean(enc.bossKilled || enc.bossKilledHold || (enc.bossName && !/^(aion\s*2\s*live|live|bereit|ready)$/i.test(String(enc.bossName).trim())));
  const selfP = list.find((c) => c.isSelf && !getNpcDummyInfo(c.className, c.name).isNonPlayer);
  const firstP = list.find((c) => !getNpcDummyInfo(c.className, c.name).isNonPlayer);
  const topNpcEnc = getNpcDummyInfo(enc.topPlayerClass, enc.topPlayerName);
  const bannerClass = selfP?.className
    || (!topNpcEnc.isNonPlayer && enc.topPlayerClass ? enc.topPlayerClass : '')
    || firstP?.className
    || ctx.state?.myCharacter?.profile?.className
    || 'Gladiator';
  const accentCol = getClassColor(ctx, bannerClass);
  const exactDt = enc.timestampUtc
    ? new Date(enc.timestampUtc).toLocaleString(locale, { dateStyle: 'medium', timeStyle: 'medium' })
    : '—';
  const stats = computeEncounterTelemetry(enc, list);

  return `
    <div class="card" style="margin:0;border-color:${accentCol}70;box-shadow:0 12px 32px rgba(0,0,0,0.36);background:rgba(10,15,28,0.96);">
      <div class="card-header" style="margin-bottom:12px;">
        <div class="flex-wrap" style="gap:10px;align-items:center;">
          ${enc.bossIconUrl && !String(enc.bossIconUrl).startsWith('/assets/classes/')
            ? `<div style="width:40px;height:40px;border-radius:10px;overflow:hidden;border:1.5px solid rgba(251,191,36,0.62);background:rgba(9,13,22,0.92);box-shadow:0 0 14px rgba(251,191,36,0.22);flex-shrink:0;"><img src="${esc(enc.bossIconUrl)}" alt="${esc(enc.bossName || enc.encounterName || 'Boss')}" width="40" height="40" referrerpolicy="no-referrer" style="width:100%;height:100%;object-fit:cover;" onerror="this.style.display='none';" /></div>`
            : renderClassIconImg(bannerClass, 30, '', ctx)}
          <div>
            <div class="flex-wrap" style="gap:7px;align-items:center;">
              <h3 class="card-title" style="margin:0;">${esc(enc.bossName || enc.encounterName || 'Aion 2 Live')}</h3>
              ${enc.instanceName ? `<span class="pill">${esc(enc.instanceName)}</span>` : ''}
              ${isBossKill ? `<span class="badge" style="background:rgba(34,197,94,0.18);color:#86efac;border:1px solid rgba(34,197,94,0.48);">☠ ${t('Boss-Kill', 'Boss Kill')}</span>` : ''}
              ${isDummy ? `<span class="badge badge-accent">✓ ${t('Puppen-Referenz-Abgleich', 'Dummy Reference Check')}</span>` : ''}
            </div>
            <div class="text-muted mono" style="font-size:0.74rem;margin-top:3px;">
              🗓 ${esc(exactDt)} · ⏱ ${t('Dauer', 'Duration')} <strong style="color:#f8fafc;">${fmtDur(ctx, enc.durationSeconds)}</strong> · ${esc(String(enc.mode || 'live').toUpperCase())}
            </div>
          </div>
        </div>
        <button type="button" class="btn btn-sm" data-history-close>✕ ${t('Schließen', 'Close')}</button>
      </div>

      <!-- Scannable Encounter Summary KPI Strip -->
      <div style="display:grid;grid-template-columns:repeat(auto-fit,minmax(122px,1fr));gap:8px;margin-bottom:14px;">
        <div class="dps-kpi-tile" style="padding:8px 10px;">
          <span class="dps-kpi-label">⏱ ${t('Dauer', 'Duration')}</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#f8fafc;">${fmtDur(ctx, enc.durationSeconds)}</span>
        </div>
        <div class="dps-kpi-tile is-accent" style="padding:8px 10px;">
          <span class="dps-kpi-label">⚡ Party DPS</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:var(--accent);">${fmtNum(ctx, stats.partyDps)}</span>
        </div>
        <div class="dps-kpi-tile" style="padding:8px 10px;">
          <span class="dps-kpi-label">💥 ${t('Gesamtschaden', 'Total Damage')}</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#f8fafc;">${fmtNum(ctx, stats.partyTotalDamage)}</span>
        </div>
        <div class="dps-kpi-tile" style="padding:8px 10px;" title="${esc(t('Gruppen-Heilung pro Sekunde', 'Party Healing per Second'))}">
          <span class="dps-kpi-label">💚 ${t('Heilung/s', 'Party HPS')}</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#4ade80;">${fmtNum(ctx, stats.partyHps)}</span>
        </div>
        <div class="dps-kpi-tile" style="padding:8px 10px;">
          <span class="dps-kpi-label">👥 ${t('Spieler', 'Combatants')}</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#e2e8f0;">${stats.combatantCount}</span>
        </div>
        <div class="dps-kpi-tile" style="padding:8px 10px;">
          <span class="dps-kpi-label">★ ${t('Ø Crit', 'Avg Crit')}</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#fbbf24;">${stats.avgCritPct.toFixed(1)}%</span>
        </div>
        <div class="dps-kpi-tile" style="padding:8px 10px;">
          <span class="dps-kpi-label">✦ ${t('Ø Multi-Hit', 'Avg Multi-Hit')}</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#38bdf8;">${stats.avgMultiPct.toFixed(1)}%</span>
        </div>
        <div class="dps-kpi-tile" style="padding:8px 10px;">
          <span class="dps-kpi-label">🗡 ${t('Ø Back', 'Avg Back')}</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#c084fc;">${stats.avgBackPct.toFixed(1)}%</span>
        </div>
        <div class="dps-kpi-tile" style="padding:8px 10px;">
          <span class="dps-kpi-label">🛡 ${t('Ø Front', 'Avg Front')}</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#2dd4bf;">${stats.avgFrontPct.toFixed(1)}%</span>
        </div>
        <div class="dps-kpi-tile" style="padding:8px 10px;" title="${esc(stats.topMaxHitPlayer ? `${t('Höchster Treffer von', 'Top hit by')} ${stats.topMaxHitPlayer}` : 'Top Max Hit')}">
          <span class="dps-kpi-label">🔥 Top Max Hit</span>
          <span class="dps-kpi-val mono" style="font-size:0.96rem;color:#fb923c;">${fmtNum(ctx, stats.topMaxHit)}</span>
          ${stats.topMaxHitPlayer ? `<span class="text-muted" style="font-size:0.66rem;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(stats.topMaxHitPlayer)}</span>` : ''}
        </div>
      </div>

      <div style="overflow-x:auto;">
        <table class="dps-meter-table">
          <thead>
            <tr>
              <th style="width:54px;">#</th>
              <th>${t('Spieler', 'Player')}</th>
              <th style="text-align:right;">DPS</th>
              <th style="text-align:right;">HPS</th>
              <th style="text-align:right;">${t('Gesamt', 'Total')}</th>
              <th style="text-align:right;">Crit%</th>
              <th style="text-align:right;">Back%</th>
              <th style="text-align:right;">Front%</th>
              <th style="text-align:right;">Max Hit</th>
            </tr>
          </thead>
          <tbody>
            ${list.map((c, i) => {
              const npc = getNpcDummyInfo(c.className, c.name);
              const color = npc.isNonPlayer ? '#64748b' : getClassColor(ctx, c.className);
              const pct = (Number(c.dps || 0) / maxDps) * 100;
              const isSel = activePlayer?.id === c.id;
              const adv = computeAdvancedCombatStats(c);
              return `
                <tr data-history-player="${esc(c.id)}" style="cursor:pointer;background:${buildBarBackground(color, pct, 'gradient')}, rgba(11,16,29,0.88);box-shadow:${isSel ? `inset 4px 0 0 ${color}, 0 0 0 1px ${color}` : `inset 3px 0 0 ${color}aa`};">
                  <td>${renderRankMedallion(i)}</td>
                  <td>
                    <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
                      ${renderCombatantAvatar(c.className, c.name, 22, c.classIconUrl, ctx)}
                      ${formatCombatantNameHtml(c, t, color)}
                      ${renderCombatantClassBadge(c.className, c.name, ctx, true)}
                    </div>
                  </td>
                  <td class="mono" style="text-align:right;font-weight:800;color:#ffffff;">${fmtNum(ctx, c.dps)}</td>
                  <td class="mono" style="text-align:right;color:#4ade80;font-weight:700;">${fmtNum(ctx, c.hps)}</td>
                  <td class="mono" style="text-align:right;">${fmtNum(ctx, c.totalDamage)}</td>
                  <td class="mono" style="text-align:right;color:#fbbf24;font-weight:700;">${Number(c.critPercent || 0).toFixed(1)}%</td>
                  <td class="mono" style="text-align:right;color:#c084fc;font-weight:600;">${adv.backPct.toFixed(1)}%</td>
                  <td class="mono" style="text-align:right;color:#2dd4bf;font-weight:600;" title="${esc(adv.frontDmg > 0 ? `${t('Front-Schaden', 'Front Dmg')}: ${fmtNum(ctx, adv.frontDmg)}` : `${adv.frontAttacks} ${t('Front-Treffer', 'front hits')}`)}">${adv.frontPct.toFixed(1)}%</td>
                  <td class="mono" style="text-align:right;font-weight:700;">${fmtNum(ctx, c.maxHit)}</td>
                </tr>`;
            }).join('')}
          </tbody>
        </table>
      </div>
      ${activePlayer ? renderSkillDrawerHtml(activePlayer, ctx, true) : ''}
    </div>
  `;
}

function resolveMetaRegion(ctx) {
  if (ui.metaRegion) return ui.metaRegion;
  const fromChar = String(ctx.state?.myCharacter?.region || '').trim().toLowerCase();
  const fromSettings = String(ctx.state?.settings?.defaultRegion || '').trim().toLowerCase();
  ui.metaRegion = fromChar || fromSettings || 'eu';
  return ui.metaRegion;
}

function getKiskStatusMeta(kisk, ctx) {
  const t = getT(ctx);
  const hasToken = Boolean(ctx.state?.settings?.kiskApiToken);
  const modeStr = String(
    kisk?.authMode || kisk?.apiMode || kisk?.fetchMode || kisk?.dataMode || kisk?.mode || ''
  ).toLowerCase();
  const isApiV1 = Boolean(
    kisk?.usedApiV1 || kisk?.isAuthenticated || kisk?.usingToken || modeStr.includes('v1') || modeStr.includes('auth') || modeStr.includes('token')
  );
  const isFallback = Boolean(
    !kisk || kisk?.isFallback || modeStr.includes('fallback') || modeStr.includes('offline')
  );

  if (isApiV1) {
    return {
      label: 'API v1',
      title: t('kisk.app API v1 mit Bearer Token aktiv', 'kisk.app API v1 with Bearer Token active'),
      bg: 'rgba(34,197,94,0.18)',
      color: '#86efac',
      border: 'rgba(34,197,94,0.48)',
      icon: '🔑'
    };
  }
  if (!isFallback) {
    return {
      label: 'Public Live',
      title: hasToken
        ? t('Öffentlicher kisk.app Live-Feed aktiv', 'Public kisk.app live feed active')
        : t('Öffentlicher kisk.app Live-Feed (ohne API-Key)', 'Public kisk.app live feed (no API key required)'),
      bg: 'rgba(56,189,248,0.16)',
      color: '#7dd3fc',
      border: 'rgba(56,189,248,0.46)',
      icon: '🌐'
    };
  }
  return {
    label: t('Public Live (Cache)', 'Public Live (Cache)'),
    title: t('kisk.app Basis-/Cache-Daten aktiv', 'kisk.app cached/baseline data active'),
    bg: 'rgba(245,158,11,0.16)',
    color: '#fcd34d',
    border: 'rgba(245,158,11,0.42)',
    icon: '⚡'
  };
}

function normalizeKiskCensus(kisk) {
  const raw = Array.isArray(kisk?.classCensus)
    ? kisk.classCensus
    : Array.isArray(kisk?.classes)
      ? kisk.classes
      : Array.isArray(kisk?.classDistribution)
        ? kisk.classDistribution
        : [];

  return raw
    .map((item) => {
      const className = String(item?.className || item?.name || item?.class || '').trim();
      const share = Number(item?.sharePercent ?? item?.percentage ?? item?.percent ?? item?.playRatePercent ?? item?.pickRatePercent ?? 0);
      const count = Number(item?.characterCount ?? item?.playerCount ?? item?.count ?? item?.characters ?? 0);
      const avgIlvl = Number(item?.avgItemLevel ?? item?.averageItemLevel ?? item?.avgIlvl ?? 0);
      const avgPower = Number(item?.avgCombatPower ?? item?.avgGearScore ?? item?.avgPower ?? 0);
      const statFocus = Array.isArray(item?.statFocus)
        ? item.statFocus.join(' · ')
        : String(item?.statFocus || item?.primaryStats || item?.statPriority || AION2_CLASS_STAT_FOCUS[className] || '');
      const arcanaFocus = String(item?.topArcana || item?.arcanaFocus || item?.metaNote || '');
      return { className, share, count, avgIlvl, avgPower, statFocus, arcanaFocus };
    })
    .filter((x) => x.className)
    .sort((a, b) => b.share - a.share || b.count - a.count);
}

function normalizeGearTiers(kisk, ctx) {
  const t = getT(ctx);
  const raw = Array.isArray(kisk?.gearScoreTiers)
    ? kisk.gearScoreTiers
    : Array.isArray(kisk?.gearGradingScale)
      ? kisk.gearGradingScale
      : Array.isArray(kisk?.gearTiers)
        ? kisk.gearTiers
        : [];

  if (raw.length === 0) {
    return DEFAULT_KISK_GEAR_TIERS.map((d) => ({
      grade: d.grade,
      range: d.range,
      color: d.color,
      description: t(d.descDe, d.descEn)
    }));
  }

  const fallbackColor = (g) => {
    const key = String(g || '').toUpperCase();
    return DEFAULT_KISK_GEAR_TIERS.find((x) => x.grade.toUpperCase() === key)?.color || '#818cf8';
  };

  return raw.map((tier) => {
    const grade = String(tier?.grade || tier?.tier || tier?.label || '').trim();
    const minP = tier?.minPercent ?? tier?.minPercentile;
    const maxP = tier?.maxPercent ?? tier?.maxPercentile;
    const range = String(
      tier?.range || tier?.percentileRange || tier?.threshold ||
      (minP !== undefined && maxP !== undefined
        ? (Number(maxP) >= 100 ? `≥ ${minP}%` : Number(minP) <= 0 ? `< ${maxP}%` : `${minP}–${maxP}%`)
        : '')
    );
    const def = DEFAULT_KISK_GEAR_TIERS.find((x) => x.grade.toUpperCase() === grade.toUpperCase());
    return {
      grade: grade || '?',
      range: range || def?.range || '',
      color: tier?.color || fallbackColor(grade),
      description: String(tier?.description || tier?.summary || tier?.meaning || (def ? t(def.descDe, def.descEn) : ''))
    };
  });
}

function normalizeKiskBattles(battlesRaw, kiskMeta, region) {
  const list = Array.isArray(battlesRaw)
    ? battlesRaw
    : Array.isArray(battlesRaw?.battles)
      ? battlesRaw.battles
      : Array.isArray(battlesRaw?.items)
        ? battlesRaw.items
        : Array.isArray(kiskMeta?.recentBattles)
          ? kiskMeta.recentBattles
          : Array.isArray(kiskMeta?.battles)
            ? kiskMeta.battles
            : [];

  return list.map((b) => {
    const title = String(b?.title || b?.name || b?.eventName || b?.zone || b?.location || 'Abyss Battle').trim();
    const battleType = String(b?.battleType || b?.category || b?.type || 'Abyss').trim();
    const serverA = String(b?.serverA || b?.elyosServer || b?.factionA || (Array.isArray(b?.servers) ? b.servers[0] : '') || b?.server || '').trim();
    const serverB = String(b?.serverB || b?.asmodianServer || b?.factionB || (Array.isArray(b?.servers) ? b.servers[1] : '') || '').trim();
    const killsA = Number(b?.serverAKills ?? b?.elyosKills ?? b?.killsA ?? 0);
    const killsB = Number(b?.serverBKills ?? b?.asmodianKills ?? b?.killsB ?? 0);
    const totalKills = Number(b?.totalKills ?? b?.kills ?? (killsA + killsB));
    const totalPlayers = Number(b?.totalPlayers ?? b?.playerCount ?? b?.players ?? b?.participants ?? 0);
    const legionsRaw = Array.isArray(b?.topLegions) ? b.topLegions : Array.isArray(b?.legions) ? b.legions : [];
    const topLegions = legionsRaw
      .map((l) => (typeof l === 'string' ? l : (l?.name || l?.legionName || '')))
      .filter(Boolean)
      .slice(0, 4);
    const rawUrl = String(b?.battleUrl || b?.url || b?.sourceUrl || '').trim();
    const url = rawUrl.startsWith('http')
      ? rawUrl
      : rawUrl.startsWith('/')
        ? `https://kisk.app${rawUrl}`
        : `https://kisk.app/battles/${encodeURIComponent(region || 'eu')}`;
    const timestamp = String(b?.startedAtUtc || b?.timestampUtc || b?.dateUtc || b?.occurredAtUtc || '');
    const timeAgo = String(b?.timeAgo || '');
    const duration = b?.durationMinutes
      ? `${b.durationMinutes}m`
      : b?.durationSeconds
        ? `${Math.max(1, Math.round(Number(b.durationSeconds) / 60))}m`
        : String(b?.duration || '');

    return {
      id: b?.id || b?.battleId || title,
      title,
      battleType,
      serverA,
      serverB,
      killsA,
      killsB,
      totalKills,
      totalPlayers,
      topLegions,
      url,
      timestamp,
      timeAgo,
      duration
    };
  });
}

function normalizeSpecialtyMeta(specRaw) {
  const picksRaw = Array.isArray(specRaw?.picks)
    ? specRaw.picks
    : Array.isArray(specRaw?.specialties)
      ? specRaw.specialties
      : Array.isArray(specRaw?.skills)
        ? specRaw.skills
        : Array.isArray(specRaw?.entries)
          ? specRaw.entries
          : Array.isArray(specRaw?.topSpecialties)
            ? specRaw.topSpecialties
            : Array.isArray(specRaw)
              ? specRaw
              : [];

  const picks = picksRaw
    .map((p) => ({
      className: String(p?.className || specRaw?.className || '').trim(),
      skillId: Number(p?.skillId ?? p?.skillCode ?? 0),
      skillName: String(p?.skillName || p?.skill || 'Skill').trim(),
      iconUrl: String(p?.iconUrl || p?.skillIconUrl || '').trim(),
      slotIndex: Number(p?.specialtySlot ?? p?.slotIndex ?? p?.slot ?? 1),
      specialtyName: String(p?.specialtyName || p?.name || p?.label || p?.trait || '').trim(),
      description: String(p?.description || p?.effect || p?.evidence || '').trim(),
      pickRate: Number(p?.pickRatePercent ?? p?.pickRate ?? p?.ratePercent ?? p?.sharePercent ?? 0),
      sampleCount: Number(p?.observedCount ?? p?.sampleCount ?? p?.playerCount ?? p?.casts ?? p?.hits ?? 0),
      source: String(p?.source || 'observed-live').trim()
    }))
    .sort((a, b) => b.pickRate - a.pickRate || b.sampleCount - a.sampleCount);

  return {
    totalPlayers: Number(specRaw?.totalPlayersObserved ?? specRaw?.playersTracked ?? specRaw?.totalPlayers ?? specRaw?.samplePlayers ?? 0),
    totalSamples: Number(specRaw?.totalCastsObserved ?? specRaw?.totalSamples ?? specRaw?.totalObservations ?? specRaw?.totalHits ?? 0),
    picks
  };
}

function formatBattleTime(b, ctx) {
  if (b.timeAgo) return b.timeAgo;
  if (!b.timestamp) return '';
  try {
    const dt = new Date(b.timestamp);
    if (Number.isNaN(dt.getTime())) return b.timestamp;
    return dt.toLocaleString(ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE', { dateStyle: 'short', timeStyle: 'short' });
  } catch {
    return b.timestamp;
  }
}

function renderMetaTabHtml(ctx) {
  const t = getT(ctx);
  const region = resolveMetaRegion(ctx);
  if (ui.metaLoading && !ui.metaData && !ui.kiskMeta) {
    return `<div class="card muted" style="padding:28px;text-align:center;">${t('Lade Live kisk.app Meta, Skill Specialties & Community-Stats…', 'Loading Live kisk.app Meta, Skill Specialties & Community Stats…')}</div>`;
  }

  const kisk = ui.kiskMeta || {};
  const kiskStatus = getKiskStatusMeta(kisk, ctx);
  const kiskSourceUrl = String(kisk?.sourceUrl || 'https://kisk.app').trim() || 'https://kisk.app';
  const census = normalizeKiskCensus(kisk);
  const maxCensusShare = Math.max(1, ...census.map((c) => c.share));
  const totalTrackedChars = Number(
    kisk?.totalCharacters ?? kisk?.totalPlayers ?? kisk?.totalTracked ?? kisk?.sampleSize ?? census.reduce((a, c) => a + c.count, 0)
  );
  const gearTiers = normalizeGearTiers(kisk, ctx);
  const battles = normalizeKiskBattles(ui.kiskBattles, kisk, region);
  const specMeta = normalizeSpecialtyMeta(ui.specialtyMeta);

  // Build deduplicated server list from kiskMeta + ctx.state.servers
  const serverSet = new Set();
  const addServerName = (val) => {
    const n = String(typeof val === 'string' ? val : (val?.name || val?.slug || '')).trim();
    if (n) serverSet.add(n);
  };
  (Array.isArray(kisk?.availableServers) ? kisk.availableServers : Array.isArray(kisk?.servers) ? kisk.servers : []).forEach(addServerName);
  (Array.isArray(ctx.state?.servers) ? ctx.state.servers : [])
    .filter((s) => !s?.region || String(s.region).toLowerCase() === region)
    .forEach(addServerName);
  if (ui.metaServer) addServerName(ui.metaServer);
  const serverOptions = [...serverSet].sort((a, b) => a.localeCompare(b));

  // Local / Imported Community Combat Logs
  const meta = ui.metaData || { bossFilter: 'all', totalLogsAnalyzed: 0, availableBosses: [], classStats: [] };
  const bosses = Array.isArray(meta.availableBosses) ? meta.availableBosses : [];
  const stats = Array.isArray(meta.classStats) ? [...meta.classStats] : [];
  const byDmg = [...stats].sort((a, b) => (b.relativeDpsPercent || 0) - (a.relativeDpsPercent || 0));
  const byPop = [...stats].sort((a, b) => (b.playRatePercent || 0) - (a.playRatePercent || 0));
  const maxPop = Math.max(1, ...byPop.map((s) => Number(s.playRatePercent || 0)));

  return `
    <div class="stack gap-md">
      <!-- 1. kisk.app Live Meta Attribution & Filter Header -->
      <div class="card" style="border-left:3px solid #38bdf8;">
        <div class="card-header" style="margin-bottom:0;align-items:center;">
          <div>
            <div class="flex-wrap" style="gap:8px;align-items:center;">
              <h3 class="card-title" style="margin:0;">
                🌐 ${t('Live Meta · Daten von', 'Live Meta · Data from')}
                <a href="${esc(kiskSourceUrl)}" target="_blank" rel="noopener" style="color:#38bdf8;text-decoration:underline;text-underline-offset:3px;">kisk.app</a>
              </h3>
              <span class="badge" title="${esc(kiskStatus.title)}" style="background:${kiskStatus.bg};color:${kiskStatus.color};border:1px solid ${kiskStatus.border};font-size:0.7rem;">
                ${kiskStatus.icon} ${esc(kiskStatus.label)}
              </span>
              ${totalTrackedChars > 0
                ? `<span class="badge badge-accent mono" style="font-size:0.7rem;">${fmtNum(ctx, totalTrackedChars)} ${t('Charaktere', 'Characters')}</span>`
                : ''}
            </div>
            <p class="card-subtitle" style="margin-top:4px;">
              ${t(
                'Echtzeit Aion 2 Klassen-Census, Gear-Grading-Skala, Abyss-Schlachten (Sieges, Nahma, Kaira) & Live beobachtete Skill Specialties.',
                'Live Aion 2 Class Census, Gear Grading Scale, Abyss Battles (Sieges, Nahma, Kaira) & Observed Skill Specialty Meta.'
              )}
            </p>
          </div>
          <div class="flex-wrap" style="gap:8px;align-items:center;">
            <select class="select" data-kisk-region style="width:auto;min-width:86px;" title="${t('Region', 'Region')}">
              ${KISK_REGIONS.map((r) => `<option value="${r.id}" ${region === r.id ? 'selected' : ''}>${r.label}</option>`).join('')}
            </select>
            <select class="select" data-kisk-server style="width:auto;min-width:150px;" title="${t('Server', 'Server')}">
              <option value="" ${!ui.metaServer ? 'selected' : ''}>🌐 ${t('Alle Server', 'All Servers')}</option>
              ${serverOptions.map((srv) => `<option value="${esc(srv)}" ${ui.metaServer === srv ? 'selected' : ''}>${esc(srv)}</option>`).join('')}
            </select>
            <button type="button" class="btn btn-sm btn-primary" data-meta-refresh ${ui.metaLoading ? 'disabled' : ''}>
              ↻ ${ui.metaLoading ? t('Lädt…', 'Loading…') : t('Aktualisieren', 'Refresh')}
            </button>
          </div>
        </div>
        ${ui.kiskError ? `<div class="muted" style="margin-top:8px;font-size:0.76rem;color:#fcd34d;">⚠ ${esc(ui.kiskError)}</div>` : ''}
      </div>

      <!-- 2. Class Census & kisk.app Gear Grading Scale + Class Stat Focus -->
      <div class="grid-2" style="gap:14px;align-items:start;">
        <!-- Class Census & Meta Popularity -->
        <div class="card">
          <div class="card-header">
            <div>
              <h4 class="card-title">📊 ${t('Klassen-Census & Meta-Popularität', 'Class Census & Meta Popularity')}</h4>
              <p class="card-subtitle">${t('Echte Aion 2 Klassen-Verteilung (kisk.app) — klicke eine Klasse für Skill Specialties', 'Real Aion 2 class distribution (kisk.app) — click a class to filter Skill Specialties')}</p>
            </div>
            <a class="pill" href="https://kisk.app/census" target="_blank" rel="noopener" style="font-size:0.7rem;color:#7dd3fc;">kisk.app/census ↗</a>
          </div>
          ${census.length === 0
            ? `<div class="empty-state" style="padding:20px;">${t('Keine kisk.app Census-Daten für diese Region/Server geladen.', 'No kisk.app census data loaded for this region/server.')}</div>`
            : `<div class="stack" style="gap:8px;">
                ${census.map((c, idx) => {
                  const col = getClassColor(ctx, c.className);
                  const barW = Math.max(4, Math.min(100, (c.share / maxCensusShare) * 100));
                  const isFocused = ui.metaSpecialtyClass === c.className;
                  return `
                    <div
                      class="dps-meta-row"
                      data-pick-specialty-class="${esc(c.className)}"
                      style="cursor:pointer;border-left:3px solid ${col};${isFocused ? `box-shadow:0 0 0 1px ${col}99;background:rgba(15,23,42,0.92);` : ''}"
                      title="${esc(t(`Skill Specialties für ${c.className} anzeigen`, `Filter Skill Specialties for ${c.className}`))}"
                    >
                      <div class="flex-between" style="font-size:0.84rem;margin-bottom:5px;gap:8px;">
                        <div class="flex gap-sm" style="gap:8px;min-width:0;">
                          ${renderRankMedallion(idx)}
                          ${renderClassIconImg(c.className, 22, '', ctx)}
                          <strong style="color:#f8fafc;">${esc(c.className)}</strong>
                          ${c.avgIlvl > 0 ? `<span class="pill mono" style="font-size:0.67rem;">iLv ${Math.round(c.avgIlvl)}</span>` : ''}
                        </div>
                        <div class="mono" style="font-size:0.8rem;flex-shrink:0;">
                          <strong style="color:${col};font-size:0.88rem;">${c.share.toFixed(1)}%</strong>
                          ${c.count > 0 ? `<span class="text-muted"> · ${fmtNum(ctx, c.count)}</span>` : ''}
                        </div>
                      </div>
                      <div class="progress-bar" style="height:8px;">
                        <div class="progress-fill" style="width:${barW.toFixed(1)}%;background:linear-gradient(90deg, ${col}, ${col}99);box-shadow:0 0 10px ${col}3d;"></div>
                      </div>
                      ${c.statFocus ? `<div class="text-muted" style="font-size:0.7rem;margin-top:4px;">✦ ${esc(c.statFocus)}</div>` : ''}
                    </div>`;
                }).join('')}
              </div>`}
        </div>

        <!-- kisk.app Gear Grading Scale + Class Stat Focus -->
        <div class="stack gap-md">
          <div class="card">
            <div class="card-header">
              <div>
                <h4 class="card-title">🏅 ${t('kisk.app Gear-Grading-Skala', 'kisk.app Gear Grading Scale')}</h4>
                <p class="card-subtitle">${t('Offizielle kisk.app Aion 2 Perzentil-Bewertung (BiS bis D)', 'Official kisk.app Aion 2 percentile grading (BiS through D)')}</p>
              </div>
              <a class="pill" href="https://kisk.app" target="_blank" rel="noopener" style="font-size:0.7rem;color:#7dd3fc;">kisk.app ↗</a>
            </div>
            <div class="stack" style="gap:6px;">
              ${gearTiers.map((tier) => `
                <div class="panel flex-between" style="padding:7px 10px;gap:10px;border-left:3px solid ${esc(tier.color)};">
                  <div class="flex gap-sm" style="align-items:center;min-width:0;">
                    <span class="badge mono" style="min-width:42px;justify-content:center;font-weight:800;background:${esc(tier.color)}24;color:${esc(tier.color)};border:1px solid ${esc(tier.color)}66;">${esc(tier.grade)}</span>
                    <span style="font-size:0.78rem;color:var(--text-secondary);">${esc(tier.description)}</span>
                  </div>
                  <span class="mono" style="font-size:0.76rem;font-weight:700;color:#f8fafc;flex-shrink:0;">${esc(tier.range)}</span>
                </div>`).join('')}
            </div>
          </div>

          <div class="card">
            <div class="card-header" style="margin-bottom:8px;">
              <div>
                <h4 class="card-title">🎯 ${t('Klassen Stat-Fokus (Aion 2 Meta)', 'Class Stat Focus (Aion 2 Meta)')}</h4>
                <p class="card-subtitle">${t('Primäre Soul-Binding-, Manastone- & Arcana-Prioritäten', 'Primary Soul Binding, Manastone & Arcana stat priorities')}</p>
              </div>
            </div>
            <div class="stack" style="gap:6px;">
              ${AION2_META_CLASSES.map((cls) => {
                const col = getClassColor(ctx, cls);
                const censusMatch = census.find((x) => x.className.toLowerCase() === cls.toLowerCase());
                const focusText = censusMatch?.statFocus || AION2_CLASS_STAT_FOCUS[cls];
                return `
                  <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;padding:5px 8px;border-radius:7px;background:rgba(10,15,28,0.58);border:1px solid rgba(148,163,184,0.12);">
                    <div class="flex gap-sm" style="align-items:center;min-width:118px;">
                      ${renderClassIconImg(cls, 18, '', ctx)}
                      <strong style="font-size:0.78rem;color:${col};">${esc(cls)}</strong>
                    </div>
                    <span style="font-size:0.74rem;color:var(--text-secondary);text-align:right;">${esc(focusText)}</span>
                  </div>`;
              }).join('')}
            </div>
          </div>
        </div>
      </div>

      <!-- 3. Recent Abyss Battles (kisk.app) -->
      <div class="card">
        <div class="card-header">
          <div>
            <h4 class="card-title">⚔ ${t('Aktuelle Abyss-Schlachten (kisk.app)', 'Recent Abyss Battles (kisk.app)')} <span class="pill mono">${battles.length}</span></h4>
            <p class="card-subtitle">${t('Sieges, Guardian Lord Nahma & Watcher Kaira — Server-vs-Server Kills, Spieler & Top-Legionen der letzten 7 Tage.', 'Sieges, Guardian Lord Nahma & Watcher Kaira — server vs server kills, players & top legions from the last 7 days.')}</p>
          </div>
          <a class="btn btn-sm" href="https://kisk.app/battles/${esc(region)}" target="_blank" rel="noopener">
            🌐 ${t('Alle Schlachten auf kisk.app', 'All Battles on kisk.app')} ↗
          </a>
        </div>
        ${battles.length === 0
          ? `<div class="empty-state" style="padding:20px;">${t('Keine aktuellen Abyss-Schlachten für diesen Filter gefunden.', 'No recent Abyss battles found for this filter.')}</div>`
          : `<div class="grid-3" style="gap:10px;">
              ${battles.slice(0, 9).map((b) => {
                const when = formatBattleTime(b, ctx);
                const hasSplit = b.serverA && b.serverB;
                const totalSplit = Math.max(1, b.killsA + b.killsB);
                const pctA = hasSplit && (b.killsA + b.killsB) > 0 ? Math.round((b.killsA / totalSplit) * 100) : 50;
                return `
                  <a
                    href="${esc(b.url)}"
                    target="_blank"
                    rel="noopener"
                    class="panel stack"
                    style="padding:11px 13px;gap:8px;text-decoration:none;color:inherit;border-color:rgba(148,163,184,0.2);transition:border-color 0.15s, transform 0.15s;"
                  >
                    <div class="flex-between" style="gap:6px;">
                      <span class="badge" style="font-size:0.67rem;background:rgba(139,92,246,0.18);color:#c4b5fd;border:1px solid rgba(139,92,246,0.42);">${esc(b.battleType)}</span>
                      <span class="mono muted" style="font-size:0.7rem;">${esc(when)}${b.duration ? ` · ${esc(b.duration)}` : ''}</span>
                    </div>
                    <div style="font-weight:800;font-size:0.9rem;color:#f8fafc;line-height:1.25;">${esc(b.title)}</div>

                    ${hasSplit ? `
                      <div>
                        <div class="flex-between mono" style="font-size:0.74rem;margin-bottom:4px;">
                          <span style="color:#60a5fa;font-weight:700;">${esc(b.serverA)}${b.killsA > 0 ? ` (${fmtNum(ctx, b.killsA)})` : ''}</span>
                          <span class="muted">vs</span>
                          <span style="color:#f43f5e;font-weight:700;">${esc(b.serverB)}${b.killsB > 0 ? ` (${fmtNum(ctx, b.killsB)})` : ''}</span>
                        </div>
                        <div style="display:flex;height:6px;border-radius:99px;overflow:hidden;background:rgba(148,163,184,0.16);">
                          <div style="width:${pctA}%;background:linear-gradient(90deg,#3b82f6,#38bdf8);"></div>
                          <div style="width:${100 - pctA}%;background:linear-gradient(90deg,#f43f5e,#fb7185);"></div>
                        </div>
                      </div>` : (b.serverA ? `<div class="muted" style="font-size:0.75rem;">🌐 ${esc(b.serverA)}</div>` : '')}

                    <div class="flex-between mono" style="font-size:0.75rem;padding-top:2px;">
                      <span>💀 <strong>${fmtNum(ctx, b.totalKills)}</strong> ${t('Kills', 'Kills')}</span>
                      <span>👥 <strong>${fmtNum(ctx, b.totalPlayers)}</strong> ${t('Spieler', 'Players')}</span>
                    </div>

                    ${b.topLegions.length > 0 ? `
                      <div class="flex-wrap" style="gap:4px;">
                        ${b.topLegions.map((leg) => `<span class="pill" style="font-size:0.67rem;padding:2px 7px;">🛡 ${esc(leg)}</span>`).join('')}
                      </div>` : ''}

                    <div class="flex-between" style="font-size:0.71rem;color:#7dd3fc;margin-top:auto;padding-top:4px;border-top:1px solid rgba(148,163,184,0.12);">
                      <span>Data from kisk.app</span>
                      <span>${t('Schlacht öffnen', 'Open Battle')} ↗</span>
                    </div>
                  </a>`;
              }).join('')}
            </div>`}
      </div>

      <!-- 4. Observed Skill Specialty Meta (Filterable by Class) -->
      <div class="card">
        <div class="card-header">
          <div>
            <h4 class="card-title">
              ✨ ${t('Beobachtete Skill Specialty Meta', 'Observed Skill Specialty Meta')}
              ${specMeta.totalSamples > 0 ? `<span class="badge badge-accent mono">${fmtNum(ctx, specMeta.totalSamples)} ${t('Beobachtungen', 'Observations')}</span>` : ''}
            </h4>
            <p class="card-subtitle">
              ${t(
                'Echte im Live-Kampf (Npcap) beobachtete Skill Specialties aller Spieler & Community-Pick-Rates — filterbar nach Klasse.',
                'Real Skill Specialties observed from live Npcap combat across players & community pick rates — filterable by class.'
              )}
            </p>
          </div>
          ${specMeta.totalPlayers > 0
            ? `<span class="pill mono" style="font-size:0.72rem;">👥 ${fmtNum(ctx, specMeta.totalPlayers)} ${t('Spieler erfasst', 'Players Tracked')}</span>`
            : ''}
        </div>

        <div class="flex-wrap" style="gap:6px;margin-bottom:12px;">
          <button
            type="button"
            class="btn btn-xs ${!ui.metaSpecialtyClass ? 'btn-primary' : ''}"
            data-specialty-class=""
          >
            🌐 ${t('Alle Klassen', 'All Classes')}
          </button>
          ${AION2_META_CLASSES.map((cls) => {
            const active = ui.metaSpecialtyClass === cls;
            const col = getClassColor(ctx, cls);
            return `
              <button
                type="button"
                class="btn btn-xs ${active ? 'btn-primary' : ''}"
                data-specialty-class="${esc(cls)}"
                style="${active ? `border-color:${col};box-shadow:0 0 10px ${col}44;` : ''}display:inline-flex;align-items:center;gap:5px;"
              >
                ${renderClassIconImg(cls, 15, '', ctx)}
                <span>${esc(cls)}</span>
              </button>`;
          }).join('')}
        </div>

        ${ui.specialtyLoading
          ? `<div class="muted" style="padding:18px;text-align:center;">${t('Lade Skill Specialty Meta…', 'Loading Skill Specialty Meta…')}</div>`
          : specMeta.picks.length === 0
            ? `<div class="empty-state" style="padding:20px;">
                <div style="font-weight:700;margin-bottom:4px;">📡 ${t('Noch keine beobachteten Specialties für diesen Filter', 'No observed specialties for this filter yet')}</div>
                <div class="muted" style="font-size:0.8rem;">${t('Sobald Npcap aktive Kämpfe in Aion 2 aufzeichnet, werden Skill-Varianten & Specialty-Procs automatisch für alle Spieler erfasst.', 'As soon as Npcap captures active combat in Aion 2, skill variants & specialty procs are automatically tracked for all players.')}</div>
              </div>`
            : `<div class="grid-2" style="gap:10px;">
                ${specMeta.picks.slice(0, 16).map((p) => {
                  const col = getClassColor(ctx, p.className || ui.metaSpecialtyClass || 'Gladiator');
                  const pct = Math.max(0, Math.min(100, Number(p.pickRate || 0)));
                  const srcLower = p.source.toLowerCase();
                  const srcBadge = srcLower.includes('kisk')
                    ? `<span class="badge" style="font-size:0.65rem;background:rgba(56,189,248,0.16);color:#7dd3fc;">🌐 kisk.app</span>`
                    : srcLower.includes('live') || srcLower.includes('npcap') || srcLower.includes('observed')
                      ? `<span class="badge" style="font-size:0.65rem;background:rgba(34,197,94,0.16);color:#86efac;">📡 Live Npcap</span>`
                      : `<span class="badge" style="font-size:0.65rem;background:rgba(139,92,246,0.16);color:#c4b5fd;">✦ Community</span>`;
                  return `
                    <div class="dps-meta-row" style="border-left:3px solid ${col};">
                      <div class="flex-between" style="gap:8px;margin-bottom:5px;">
                        <div class="flex gap-sm" style="align-items:center;min-width:0;">
                          ${renderSkillIcon(p.iconUrl, p.skillName, 24)}
                          <div style="min-width:0;">
                            <div class="flex gap-sm" style="align-items:center;flex-wrap:wrap;">
                              <strong style="font-size:0.84rem;color:#f8fafc;">${esc(p.skillName)}</strong>
                              <span class="pill mono" style="font-size:0.66rem;border-color:${col}66;color:${col};">Spec #${p.slotIndex}</span>
                              ${p.className && !ui.metaSpecialtyClass ? `<span class="badge" style="font-size:0.64rem;background:${col}1f;color:${col};">${esc(p.className)}</span>` : ''}
                            </div>
                            ${p.specialtyName ? `<div style="font-size:0.75rem;color:#e2e8f0;margin-top:2px;">${esc(p.specialtyName)}</div>` : ''}
                          </div>
                        </div>
                        <div class="mono" style="text-align:right;flex-shrink:0;">
                          <div style="font-weight:800;font-size:0.86rem;color:${col};">${pct.toFixed(1)}%</div>
                          ${p.sampleCount > 0 ? `<div class="muted" style="font-size:0.68rem;">${fmtNum(ctx, p.sampleCount)}×</div>` : ''}
                        </div>
                      </div>
                      <div class="progress-bar" style="height:6px;margin-bottom:5px;">
                        <div class="progress-fill" style="width:${pct.toFixed(1)}%;background:linear-gradient(90deg, ${col}, ${col}99);"></div>
                      </div>
                      <div class="flex-between" style="gap:6px;font-size:0.72rem;">
                        <span class="muted" style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">${esc(p.description || '')}</span>
                        ${srcBadge}
                      </div>
                    </div>`;
                }).join('')}
              </div>`}
      </div>

      <!-- 5. Local & Imported Community Combat Logs -->
      <div class="card">
        <div class="card-header" style="margin-bottom:0;">
          <div>
            <h3 class="card-title">📈 ${t('Lokale & Community Kampf-Logs', 'Local & Community Combat Logs')} <span class="badge badge-accent mono">${fmtNum(ctx, meta.totalLogsAnalyzed || 0)} Logs</span></h3>
            <p class="card-subtitle">
              ${t(`Aggregiert aus ${fmtNum(ctx, meta.totalLogsAnalyzed || 0)} analysierten Kampf-Logs (lokal + importiert).`, `Aggregated from ${fmtNum(ctx, meta.totalLogsAnalyzed || 0)} analyzed combat logs (local + imported).`)}
            </p>
          </div>
          <div class="flex-wrap" style="gap:8px;">
            <select class="select" data-meta-boss style="width:auto;min-width:220px;">
              <option value="all" ${ui.metaBoss === 'all' ? 'selected' : ''}>🌐 ${t('Alle Bosse & Instanzen', 'All Bosses & Instances')}</option>
              ${bosses.map((b) => `<option value="${esc(b)}" ${ui.metaBoss === b ? 'selected' : ''}>${esc(b)}</option>`).join('')}
            </select>
            <button type="button" class="btn btn-sm" data-export-logs>⬇ ${t('Logs exportieren', 'Export Logs')}</button>
            <button type="button" class="btn btn-primary btn-sm btn-cta" data-toggle-import>⬆ ${t('JSON Logs importieren', 'Import JSON Logs')}</button>
          </div>
        </div>

        ${ui.showImportModal ? `
          <div class="panel" style="margin-top:14px;border-color:rgba(var(--accent-rgb),0.48);">
            <div class="flex-between" style="margin-bottom:10px;">
              <strong>📥 ${t('Teilbare Combat-Log JSON importieren', 'Import Shareable Combat Log JSON')}</strong>
              <button type="button" class="btn btn-ghost btn-sm" data-toggle-import>✕</button>
            </div>
            <div class="form-row" style="margin-bottom:10px;">
              <input type="file" accept=".json,application/json" class="input" data-import-file />
            </div>
            <textarea class="textarea mono" data-import-textarea placeholder='[ { "encounterName": "Abyssal Forge: Ludra", "combatants": [...] } ]' style="font-size:0.79rem;min-height:116px;">${esc(ui.importText)}</textarea>
            <div class="flex-between flex-wrap" style="margin-top:10px;gap:8px;">
              <span class="text-muted" style="font-size:0.76rem;">${t('Unterstützt einzelne Encounter-Objekte oder Arrays von Combat-Logs.', 'Supports single encounter objects or arrays of combat logs.')}</span>
              <button type="button" class="btn btn-primary btn-cta" data-do-import ${ui.importing ? 'disabled' : ''}>
                ${ui.importing ? t('Importiere…', 'Importing…') : `⬆ ${t('In Community-Meta importieren', 'Import into Community Meta')}`}
              </button>
            </div>
          </div>` : ''}
      </div>

      ${stats.length === 0
        ? `<div class="empty-state">${t('Keine lokalen Meta-Daten für diesen Boss-Filter vorhanden.', 'No local meta data available for this boss filter.')}</div>`
        : `<div class="grid-2" style="gap:14px;">
            <div class="card">
              <div class="card-header">
                <div>
                  <h4 class="card-title">📊 ${t('Klassen-Schaden (%)', 'Class Damage Share (%)')}</h4>
                  <p class="card-subtitle">${t('Relativer DPS-Vergleich aus Kampf-Logs (Top-Klasse = 100%)', 'Relative DPS benchmark from combat logs (Top class = 100%)')}</p>
                </div>
              </div>
              <div class="stack" style="gap:8px;">
                ${byDmg.map((st, idx) => {
                  const col = getClassColor(ctx, st.className);
                  const pct = Math.max(0, Math.min(100, Number(st.relativeDpsPercent || 0)));
                  return `
                    <div class="dps-meta-row" style="border-left:3px solid ${col};">
                      <div class="flex-between" style="font-size:0.84rem;margin-bottom:6px;gap:8px;">
                        <div class="flex gap-sm" style="gap:8px;">
                          ${renderRankMedallion(idx)}
                          ${renderClassIconImg(st.className, 22, '', ctx)}
                          <strong style="color:#f8fafc;">${esc(st.className)}</strong>
                        </div>
                        <div class="mono" style="font-size:0.8rem;">
                          <strong style="color:${col};font-size:0.88rem;">${pct.toFixed(1)}%</strong>
                          <span class="text-muted"> · ${t('Ø', 'Avg')} ${fmtNum(ctx, st.avgDps)} DPS</span>
                        </div>
                      </div>
                      <div class="progress-bar" style="height:9px;">
                        <div class="progress-fill" style="width:${pct.toFixed(1)}%;background:linear-gradient(90deg, ${col}, ${col}99);box-shadow:0 0 10px ${col}44;"></div>
                      </div>
                    </div>`;
                }).join('')}
              </div>
            </div>

            <div class="card">
              <div class="card-header">
                <div>
                  <h4 class="card-title">👥 ${t('Meistgespielte Klassen in Logs (%)', 'Most Played Classes in Logs (%)')}</h4>
                  <p class="card-subtitle">${t('Klassen-Verteilung & Stichproben pro Boss', 'Class pick rate & sample counts')}</p>
                </div>
              </div>
              <div class="stack" style="gap:8px;">
                ${byPop.map((st, idx) => {
                  const col = getClassColor(ctx, st.className);
                  const rate = Math.max(0, Number(st.playRatePercent || 0));
                  const barW = Math.min(100, (rate / maxPop) * 100);
                  return `
                    <div class="dps-meta-row" style="border-left:3px solid ${col};">
                      <div class="flex-between" style="font-size:0.84rem;margin-bottom:6px;gap:8px;">
                        <div class="flex gap-sm" style="gap:8px;">
                          ${renderRankMedallion(idx)}
                          ${renderClassIconImg(st.className, 22, '', ctx)}
                          <strong style="color:#f8fafc;">${esc(st.className)}</strong>
                        </div>
                        <div class="mono" style="font-size:0.8rem;">
                          <strong style="color:#ffffff;">${rate.toFixed(1)}%</strong>
                          <span class="pill" style="margin-left:5px;font-size:0.69rem;">${fmtNum(ctx, st.sampleCount || 0)} Logs</span>
                        </div>
                      </div>
                      <div class="progress-bar" style="height:9px;">
                        <div class="progress-fill" style="width:${barW.toFixed(1)}%;background:linear-gradient(90deg, ${col}, ${col}aa);opacity:0.9;"></div>
                      </div>
                    </div>`;
                }).join('')}
              </div>
            </div>
          </div>`
      }
    </div>
  `;
}

const DEFAULT_PROTOCOL_VALUES = {
  gameVersion: 'Aion 2 Global',
  heartbeatHex: '0E 00 36',
  gamePorts: '7777, 10241, 17700, 2106',
  captureFilter: 'tcp',
  damageOpcodeHex: '0x3804',
  dotDamageOpcodeHex: '0x3805',
  healOpcodeHex: '0x3804',
  remainHpOpcodeHex: '0x8D00',
  mobSummonOpcodeHex: '0x3641',
  playerInfoOpcodeHex: '0x3633',
  otherPlayersOpcodeHex: '0x3645',
  entityDeathOpcodeHex: '0x8D04',
  buffOpcodeHex: '0x382A'
};

function renderProtocolTabHtml(ctx) {
  const t = ctx.t || ((de) => de);
  if (ui.protocolLoading || !ui.protocol) {
    return `<div class="card muted" style="padding:28px;text-align:center;">${t('Lade protocol.json…', 'Loading protocol.json…')}</div>`;
  }
  const p = ui.protocol;
  const portsStr = Array.isArray(p.gamePorts) ? p.gamePorts.join(', ') : '';

  return `
    <div class="card">
      <div class="card-header">
        <div>
          <h3 class="card-title">🧩 ${t('Aion 2 Wire-Protokoll & Opcodes', 'Aion 2 Wire Protocol & Opcodes')} <code class="pill mono" style="font-size:0.74rem;">protocol.json</code></h3>
          <p class="card-subtitle">${t('Echte Aion 2 S2C Varint-Opcodes, Heartbeat-Signatur & Auto-Port-Erkennung.', 'Live Aion 2 S2C varint opcodes, heartbeat signature & auto-port detection.')}</p>
        </div>
        <button type="button" class="btn btn-sm" data-proto-reload>↻ ${t('Neu laden', 'Reload')}</button>
      </div>
      <form data-proto-form class="stack gap-md">
        <div class="panel" style="padding:14px;">
          <div class="stat-label" style="margin-bottom:10px;color:var(--accent);">📡 ${t('Verbindung, Framing & Ports', 'Connection, Framing & Ports')}</div>
          <div class="grid-2">
            <div class="form-group">
              <label class="form-label">${t('Spielversion', 'Game Version')}</label>
              <input class="input" name="gameVersion" value="${esc(p.gameVersion)}" />
            </div>
            <div class="form-group">
              <label class="form-label">${t('Heartbeat-Signatur (Hex)', 'Heartbeat Signature (Hex)')}</label>
              <input class="input mono" name="heartbeatHex" value="${esc(p.heartbeatHex || '0E 00 36')}" placeholder="0E 00 36" />
            </div>
            <div class="form-group">
              <label class="form-label">${t('Fallback Spiel-Ports', 'Fallback Game Ports')}</label>
              <input class="input mono" name="gamePorts" value="${esc(portsStr)}" placeholder="7777, 10241, 17700, 2106" />
            </div>
            <div class="form-group">
              <label class="form-label">${t('Capture-Filter (BPF)', 'Capture Filter (BPF)')}</label>
              <input class="input mono" name="captureFilter" value="${esc(p.captureFilter || 'tcp')}" placeholder="tcp" />
            </div>
          </div>
        </div>

        <div>
          <div class="stat-label" style="margin-bottom:9px;color:#38bdf8;">🔬 ${t('S2C Varint Kampf- & Entity-Opcodes', 'S2C Varint Combat & Entity Opcodes')}</div>
          <div class="grid-3">
            ${[
              ['damageOpcodeHex', 'Damage Opcode', '0x3804', p.damageOpcodeHex || '0x3804'],
              ['dotDamageOpcodeHex', 'DoT Damage Opcode', '0x3805', p.dotDamageOpcodeHex || '0x3805'],
              ['healOpcodeHex', 'Heal Opcode', '0x3804', p.healOpcodeHex || '0x3804'],
              ['remainHpOpcodeHex', 'Remain HP Opcode', '0x8D00', p.remainHpOpcodeHex || '0x8D00'],
              ['mobSummonOpcodeHex', 'Mob Summon Opcode', '0x3641', p.mobSummonOpcodeHex || '0x3641'],
              ['playerInfoOpcodeHex', 'Player Info Opcode', '0x3633', p.playerInfoOpcodeHex || '0x3633'],
              ['otherPlayersOpcodeHex', 'Other Players Opcode', '0x3645', p.otherPlayersOpcodeHex || '0x3645'],
              ['entityDeathOpcodeHex', 'Entity Death Opcode', '0x8D04', p.entityDeathOpcodeHex || '0x8D04'],
              ['buffOpcodeHex', 'Buff Opcode', '0x382A', p.buffOpcodeHex || '0x382A']
            ].map(([name, lbl, defHex, val]) => `
              <div class="dps-opcode-tile form-group">
                <label class="form-label">
                  <span>${lbl}</span>
                  <span class="mono text-muted" style="font-size:0.68rem;">${t('Std.', 'Def')}: ${defHex}</span>
                </label>
                <input class="input mono" name="${name}" value="${esc(val)}" />
              </div>`).join('')}
          </div>
        </div>

        <div class="flex-between flex-wrap" style="padding-top:10px;border-top:1px solid var(--border-subtle);gap:10px;">
          <button type="button" class="btn btn-danger btn-cta" data-proto-reset>
            ↺ ${t('Auf Standard-Opcodes zurücksetzen', 'Reset to Default Opcodes')}
          </button>
          <button type="submit" class="btn btn-primary btn-cta" ${ui.protocolSaving ? 'disabled' : ''}>
            💾 ${ui.protocolSaving ? t('Speichere…', 'Saving…') : t('Protokoll speichern', 'Save Protocol')}
          </button>
        </div>
      </form>
    </div>
  `;
}

async function ensureDevices(container, ctx, force = false) {
  if ((ui.devicesLoaded && !force) || ui.devicesLoading) return;
  ui.devicesLoading = true;
  try {
    const res = ctx.api?.getDevices ? await ctx.api.getDevices() : await fetch('/api/combat/devices').then((r) => r.json());
    ui.devicesInfo = {
      npcapInstalled: Boolean(res?.npcapInstalled),
      npcapPath: res?.npcapPath || '',
      devices: Array.isArray(res?.devices) ? res.devices : [],
      error: res?.error || null
    };
    ui.devicesLoaded = true;
  } catch (err) {
    const t = getT(ctx);
    ui.devicesInfo.error = err?.message || t('Npcap-Adapter konnten nicht geladen werden', 'Failed to load Npcap devices');
  } finally {
    ui.devicesLoading = false;
    const panelSlot = container.querySelector('[data-npcap-slot]');
    if (panelSlot) {
      panelSlot.innerHTML = renderNpcapPanelHtml(ui.lastSnapshot || ctx.state?.combat, ctx);
      wireNpcapEvents(container, ctx);
    }
  }
}

async function loadHistory(container, ctx) {
  ui.historyLoading = true;
  if (ui.subTab === 'history') renderSubTabContent(container, ctx);
  try {
    const data = ctx.api?.getCombatHistory ? await ctx.api.getCombatHistory() : await fetch('/api/combat/history').then((r) => r.json());
    ui.history = Array.isArray(data) ? data : [];
  } catch (err) {
    const t = getT(ctx);
    ctx.notify?.(err?.message || t('Kampf-Historie konnte nicht geladen werden', 'Failed to load history'), 'error');
  } finally {
    ui.historyLoading = false;
    if (ui.subTab === 'history') renderSubTabContent(container, ctx);
  }
}

async function loadSpecialtyMetaOnly(container, ctx) {
  ui.specialtyLoading = true;
  if (ui.subTab === 'meta') renderSubTabContent(container, ctx);
  try {
    const cls = ui.metaSpecialtyClass || '';
    const data = ctx.api?.getSpecialtyMeta
      ? await ctx.api.getSpecialtyMeta(cls)
      : await fetch(`/api/specialties/meta${cls ? `?className=${encodeURIComponent(cls)}` : ''}`).then((r) => (r.ok ? r.json() : null));
    ui.specialtyMeta = data || null;
  } catch {
    // Keep previous specialty data if transient error
  } finally {
    ui.specialtyLoading = false;
    if (ui.subTab === 'meta') renderSubTabContent(container, ctx);
  }
}

async function loadMeta(container, ctx) {
  const region = resolveMetaRegion(ctx);
  const server = ui.metaServer || '';
  const cls = ui.metaSpecialtyClass || '';

  ui.metaLoading = true;
  ui.kiskError = null;
  if (ui.subTab === 'meta') renderSubTabContent(container, ctx);

  const fetchJson = (url) => fetch(url).then((r) => {
    if (!r.ok) throw new Error(`HTTP ${r.status}`);
    return r.json();
  });

  const qRegionServer = `region=${encodeURIComponent(region)}${server ? `&server=${encodeURIComponent(server)}` : ''}`;

  try {
    const [localRes, kiskRes, battlesRes, specRes] = await Promise.allSettled([
      ctx.api?.getCommunityMeta
        ? ctx.api.getCommunityMeta(ui.metaBoss)
        : fetchJson(`/api/community/meta?boss=${encodeURIComponent(ui.metaBoss)}`),
      ctx.api?.getKiskMeta
        ? ctx.api.getKiskMeta(region, server)
        : fetchJson(`/api/kisk/meta?${qRegionServer}`),
      ctx.api?.getKiskBattles
        ? ctx.api.getKiskBattles(region, server, 7)
        : fetchJson(`/api/kisk/battles?${qRegionServer}&days=7`),
      ctx.api?.getSpecialtyMeta
        ? ctx.api.getSpecialtyMeta(cls)
        : fetchJson(`/api/specialties/meta${cls ? `?className=${encodeURIComponent(cls)}` : ''}`)
    ]);

    if (localRes.status === 'fulfilled' && localRes.value) {
      ui.metaData = localRes.value;
    }
    if (kiskRes.status === 'fulfilled' && kiskRes.value) {
      ui.kiskMeta = kiskRes.value;
    } else if (kiskRes.status === 'rejected') {
      const t = getT(ctx);
      ui.kiskError = t(
        'kisk.app Live-Feed momentan nicht erreichbar — zeige Basis-/Archivdaten.',
        'kisk.app live feed temporarily unavailable — showing baseline/archived data.'
      );
    }
    if (battlesRes.status === 'fulfilled' && battlesRes.value) {
      ui.kiskBattles = battlesRes.value;
    } else if (battlesRes.status === 'rejected' && !ui.kiskBattles?.length) {
      ui.kiskBattles = [];
    }
    if (specRes.status === 'fulfilled' && specRes.value) {
      ui.specialtyMeta = specRes.value;
    }
  } catch (err) {
    const t = getT(ctx);
    ctx.notify?.(err?.message || t('Community Meta konnte nicht geladen werden', 'Failed to load community meta'), 'error');
  } finally {
    ui.metaLoading = false;
    if (ui.subTab === 'meta') renderSubTabContent(container, ctx);
  }
}

async function loadProtocol(container, ctx) {
  ui.protocolLoading = true;
  if (ui.subTab === 'protocol') renderSubTabContent(container, ctx);
  try {
    const data = ctx.api?.getProtocol ? await ctx.api.getProtocol() : await fetch('/api/combat/protocol').then((r) => r.json());
    ui.protocol = data || {};
    if (ui.protocol.captureFilter) ui.bpfFilter = ui.protocol.captureFilter;
  } catch (err) {
    const t = getT(ctx);
    ctx.notify?.(err?.message || t('protocol.json konnte nicht geladen werden', 'Failed to load protocol.json'), 'error');
  } finally {
    ui.protocolLoading = false;
    if (ui.subTab === 'protocol') renderSubTabContent(container, ctx);
  }
}

async function exportCombatLogsJson(ctx) {
  const t = ctx.t || ((de) => de);
  try {
    const data = ui.history.length ? ui.history : await ctx.api.getCombatHistory();
    const list = Array.isArray(data) ? data : [];
    const blob = new Blob([JSON.stringify(list, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `aetherlog-combat-logs-${new Date().toISOString().slice(0, 10)}.json`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    ctx.notify?.(t(`${list.length} Kampf-Logs exportiert.`, `Exported ${list.length} combat logs.`), 'success');
  } catch (err) {
    ctx.notify?.(err?.message || t('Export fehlgeschlagen', 'Export failed'), 'error');
  }
}

function wireNpcapEvents(container, ctx) {
  const t = ctx.t || ((de) => de);
  container.querySelector('[data-dps-refresh-devices]')?.addEventListener('click', () => ensureDevices(container, ctx, true));
  container.querySelector('[data-dps-device]')?.addEventListener('change', (e) => { ui.selectedDevice = e.target.value; });
  container.querySelector('[data-dps-bpf]')?.addEventListener('input', (e) => { ui.bpfFilter = e.target.value; });

  container.querySelectorAll('[data-dps-elevate]').forEach((btn) => {
    btn.onclick = async () => {
      ui.elevating = true;
      btn.disabled = true;
      try {
        const res = await ctx.api.elevateAdmin();
        ctx.notify?.(res?.message || t('AetherLog startet als Admin neu.', 'Restarting AetherLog as Administrator.'), 'info');
      } catch (err) {
        ui.elevating = false;
        btn.disabled = false;
        ctx.notify?.(err?.message || t('Admin-Neustart fehlgeschlagen', 'Admin elevation failed'), 'error');
      }
    };
  });

  container.querySelectorAll('[data-dps-cap-btn]').forEach((capBtn) => {
    capBtn.onclick = async () => {
      const snap = ui.lastSnapshot || ctx.state?.combat;
      const isCap = (snap?.mode || '').toLowerCase() === 'npcap' && Boolean(snap?.active);
      try {
        if (isCap) {
          await ctx.api.stopCapture();
          ctx.notify?.(t('Npcap-Aufzeichnung gestoppt.', 'Npcap capture stopped.'), 'info');
        } else {
          await ctx.api.startCapture(ui.selectedDevice || 'auto', ui.bpfFilter);
          ctx.notify?.(t('Npcap Auto-Detect aktiv.', 'Npcap Auto-Detect active.'), 'success');
        }
      } catch (err) {
        ctx.notify?.(err?.message || t('Capture-Fehler', 'Capture error'), 'error');
      }
    };
  });
}

function wireLiveSubTabEvents(container, ctx) {
  container.querySelectorAll('[data-dps-metric]').forEach((btn) => {
    btn.onclick = () => {
      ui.metric = btn.getAttribute('data-dps-metric') || 'dps';
      container.querySelectorAll('[data-dps-metric]').forEach((b) => {
        b.classList.toggle('active', b.getAttribute('data-dps-metric') === ui.metric);
      });
      updateDpsLive(container, ui.lastSnapshot || ctx.state?.combat, ctx);
    };
  });

  container.querySelectorAll('[data-log-filter]').forEach((btn) => {
    btn.onclick = () => {
      ui.logFilter = btn.getAttribute('data-log-filter') || 'all';
      container.querySelectorAll('[data-log-filter]').forEach((b) => {
        b.classList.toggle('active', b.getAttribute('data-log-filter') === ui.logFilter);
      });
      updateDpsLive(container, ui.lastSnapshot || ctx.state?.combat, ctx);
    };
  });

  const meterWrap = container.querySelector('[data-live="meterBody"]');
  if (meterWrap) {
    meterWrap.onclick = (e) => {
      const tr = e.target.closest('tr[data-combatant-id]');
      if (!tr) return;
      const id = tr.getAttribute('data-combatant-id');
      ui.selectedCombatantId = ui.selectedCombatantId === id ? null : id;
      updateDpsLive(container, ui.lastSnapshot || ctx.state?.combat, ctx);
    };
  }

  const drawerWrap = container.querySelector('[data-live="skillDrawer"]');
  if (drawerWrap) {
    drawerWrap.onclick = (e) => {
      if (e.target.closest('[data-close-drawer="live"]')) {
        ui.selectedCombatantId = null;
        updateDpsLive(container, ui.lastSnapshot || ctx.state?.combat, ctx);
      }
    };
  }
}

function wireHistoryEvents(container, ctx) {
  const t = ctx.t || ((de) => de);
  container.querySelector('[data-history-refresh]')?.addEventListener('click', () => loadHistory(container, ctx));
  container.querySelector('[data-export-logs]')?.addEventListener('click', () => exportCombatLogsJson(ctx));

  container.querySelectorAll('[data-history-delete]').forEach((btn) => {
    btn.onclick = async (e) => {
      e.stopPropagation();
      const id = btn.getAttribute('data-history-delete');
      try {
        await ctx.api.deleteCombatHistory(id);
        if (ui.selectedHistoryId === id) ui.selectedHistoryId = null;
        ui.history = ui.history.filter((x) => x.id !== id);
        ctx.notify?.(t('Kampf aus Historie gelöscht.', 'Encounter deleted from history.'), 'info');
        renderSubTabContent(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Löschen fehlgeschlagen', 'Delete failed'), 'error');
      }
    };
  });

  container.querySelectorAll('[data-history-inspect]').forEach((el) => {
    el.onclick = (e) => {
      if (e.target.closest('[data-history-delete]')) return;
      e.stopPropagation();
      const id = el.getAttribute('data-history-inspect');
      const isOpening = ui.selectedHistoryId !== id;
      ui.selectedHistoryId = isOpening ? id : null;
      ui.selectedHistoryPlayerId = null;
      renderSubTabContent(container, ctx);
      if (isOpening && typeof requestAnimationFrame === 'function') {
        requestAnimationFrame(() => {
          const detailEl = container.querySelector('[data-history-inline-detail]');
          if (detailEl && typeof detailEl.scrollIntoView === 'function') {
            detailEl.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
          }
        });
      }
    };
  });

  if (typeof window !== 'undefined') {
    if (ui._historyResizeHandler) {
      window.removeEventListener('resize', ui._historyResizeHandler);
    }
    ui._historyResizeHandler = () => {
      if (!container?.isConnected || ui.subTab !== 'history' || !ui.selectedHistoryId) return;
      const nextCols = getHistoryGridColumns();
      if (nextCols !== ui.historyGridCols) {
        renderSubTabContent(container, ctx);
      }
    };
    window.addEventListener('resize', ui._historyResizeHandler, { passive: true });
  }

  container.querySelector('[data-history-close]')?.addEventListener('click', () => {
    ui.selectedHistoryId = null;
    ui.selectedHistoryPlayerId = null;
    renderSubTabContent(container, ctx);
  });

  container.querySelectorAll('[data-history-player]').forEach((tr) => {
    tr.onclick = () => {
      const pid = tr.getAttribute('data-history-player');
      ui.selectedHistoryPlayerId = ui.selectedHistoryPlayerId === pid ? null : pid;
      renderSubTabContent(container, ctx);
    };
  });

  container.querySelector('[data-close-drawer="history"]')?.addEventListener('click', () => {
    ui.selectedHistoryPlayerId = null;
    renderSubTabContent(container, ctx);
  });
}

function wireMetaEvents(container, ctx) {
  const t = getT(ctx);
  container.querySelector('[data-kisk-region]')?.addEventListener('change', (e) => {
    ui.metaRegion = e.target.value || 'eu';
    ui.metaServer = '';
    loadMeta(container, ctx);
  });
  container.querySelector('[data-kisk-server]')?.addEventListener('change', (e) => {
    ui.metaServer = e.target.value || '';
    loadMeta(container, ctx);
  });
  container.querySelectorAll('[data-specialty-class]').forEach((btn) => {
    btn.onclick = () => {
      ui.metaSpecialtyClass = btn.getAttribute('data-specialty-class') || '';
      loadSpecialtyMetaOnly(container, ctx);
    };
  });
  container.querySelectorAll('[data-pick-specialty-class]').forEach((row) => {
    row.onclick = () => {
      const picked = row.getAttribute('data-pick-specialty-class') || '';
      ui.metaSpecialtyClass = ui.metaSpecialtyClass === picked ? '' : picked;
      loadSpecialtyMetaOnly(container, ctx);
    };
  });
  container.querySelector('[data-meta-boss]')?.addEventListener('change', (e) => {
    ui.metaBoss = e.target.value || 'all';
    loadMeta(container, ctx);
  });
  container.querySelector('[data-meta-refresh]')?.addEventListener('click', () => loadMeta(container, ctx));
  container.querySelector('[data-export-logs]')?.addEventListener('click', () => exportCombatLogsJson(ctx));
  container.querySelectorAll('[data-toggle-import]').forEach((btn) => {
    btn.onclick = () => { ui.showImportModal = !ui.showImportModal; renderSubTabContent(container, ctx); };
  });

  const fileInp = container.querySelector('[data-import-file]');
  if (fileInp) {
    fileInp.onchange = async () => {
      const f = fileInp.files?.[0];
      if (!f) return;
      try {
        ui.importText = await f.text();
        const ta = container.querySelector('[data-import-textarea]');
        if (ta) ta.value = ui.importText;
      } catch (err) {
        ctx.notify?.(t(`Datei konnte nicht gelesen werden: ${err?.message || err}`, `Failed to read file: ${err?.message || err}`), 'error');
      }
    };
  }
  const ta = container.querySelector('[data-import-textarea]');
  if (ta) ta.oninput = () => { ui.importText = ta.value; };

  container.querySelector('[data-do-import]')?.addEventListener('click', async () => {
    const raw = (container.querySelector('[data-import-textarea]')?.value || ui.importText || '').trim();
    if (!raw) { ctx.notify?.(t('Bitte JSON-Daten einfügen.', 'Please select or paste JSON log data.'), 'warn'); return; }
    ui.importing = true;
    renderSubTabContent(container, ctx);
    try {
      const parsed = JSON.parse(raw);
      const logs = Array.isArray(parsed) ? parsed : [parsed];
      await ctx.api.importCommunityLogs(logs);
      ui.showImportModal = false;
      ui.importText = '';
      ctx.notify?.(t(`${logs.length} Kampf-Log(s) importiert!`, `Imported ${logs.length} combat log(s)!`), 'success');
      await loadMeta(container, ctx);
    } catch (err) {
      ctx.notify?.(t(`Import fehlgeschlagen: ${err.message}`, `Import failed: ${err.message}`), 'error');
    } finally {
      ui.importing = false;
      if (ui.subTab === 'meta') renderSubTabContent(container, ctx);
    }
  });
}

function wireProtocolEvents(container, ctx) {
  const t = ctx.t || ((de) => de);
  container.querySelector('[data-proto-reload]')?.addEventListener('click', () => loadProtocol(container, ctx));
  const form = container.querySelector('[data-proto-form]');
  container.querySelector('[data-proto-reset]')?.addEventListener('click', () => {
    if (!form) return;
    for (const [k, v] of Object.entries(DEFAULT_PROTOCOL_VALUES)) {
      const inp = form.querySelector(`[name="${k}"]`);
      if (inp) inp.value = v;
    }
    ctx.notify?.(t('Standard-Opcodes wiederhergestellt — klicke auf „Protokoll speichern“ zum Übernehmen.', 'Default opcodes restored — click "Save Protocol" to apply.'), 'info');
  });
  if (form) {
    form.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(form);
      const ports = String(fd.get('gamePorts') || '').split(/[\s,;]+/).map((s) => parseInt(s.trim(), 10)).filter((n) => Number.isFinite(n) && n > 0 && n <= 65535);
      const payload = {
        ...ui.protocol,
        gameVersion: String(fd.get('gameVersion') || '').trim(),
        gamePorts: ports.length ? ports : [7777, 10241, 17700, 2106],
        captureFilter: String(fd.get('captureFilter') || 'tcp').trim(),
        heartbeatHex: String(fd.get('heartbeatHex') || '0E 00 36').trim(),
        damageOpcodeHex: String(fd.get('damageOpcodeHex') || '0x3804').trim(),
        dotDamageOpcodeHex: String(fd.get('dotDamageOpcodeHex') || '0x3805').trim(),
        healOpcodeHex: String(fd.get('healOpcodeHex') || '0x3804').trim(),
        remainHpOpcodeHex: String(fd.get('remainHpOpcodeHex') || '0x8D00').trim(),
        mobSummonOpcodeHex: String(fd.get('mobSummonOpcodeHex') || '0x3641').trim(),
        playerInfoOpcodeHex: String(fd.get('playerInfoOpcodeHex') || '0x3633').trim(),
        otherPlayersOpcodeHex: String(fd.get('otherPlayersOpcodeHex') || '0x3645').trim(),
        entityDeathOpcodeHex: String(fd.get('entityDeathOpcodeHex') || '0x8D04').trim(),
        buffOpcodeHex: String(fd.get('buffOpcodeHex') || '0x382A').trim()
      };
      ui.protocolSaving = true;
      renderSubTabContent(container, ctx);
      try {
        ui.protocol = await ctx.api.saveProtocol(payload);
        ctx.notify?.(t('protocol.json gespeichert!', 'protocol.json saved!'), 'success');
      } catch (err) {
        ctx.notify?.(err?.message || t('Speichern fehlgeschlagen', 'Save failed'), 'error');
      } finally {
        ui.protocolSaving = false;
        renderSubTabContent(container, ctx);
      }
    };
  }
}

function renderSubTabContent(container, ctx) {
  const t = ctx.t || ((de) => de);
  const slot = container.querySelector('[data-dps-tab-body]');
  if (!slot) return;

  if (ui.subTab === 'history') { slot.innerHTML = renderHistoryTabHtml(ctx); wireHistoryEvents(container, ctx); return; }
  if (ui.subTab === 'meta') { slot.innerHTML = renderMetaTabHtml(ctx); wireMetaEvents(container, ctx); return; }
  if (ui.subTab === 'protocol') { slot.innerHTML = renderProtocolTabHtml(ctx); wireProtocolEvents(container, ctx); return; }

  const snap = ui.lastSnapshot || ctx.state?.combat || {};
  const modeMeta = getModeMeta(snap, t);
  const bossHp = Math.max(0, Math.min(100, Number(snap.bossHpPercent ?? 100)));
  const selfClass = resolveSelfClass(snap, ctx);
  const selfColor = getClassColor(ctx, selfClass);
  const partyHps = (Array.isArray(snap.combatants) ? snap.combatants : []).reduce((acc, c) => acc + Number(c.hps || 0), 0);

  slot.innerHTML = `
    <div class="stack gap-md">
      <!-- Live Encounter Hero Banner + KPI Strip + Phase-Marked Boss HP Bar -->
      <div class="dps-encounter-hero" style="border-left:3.5px solid ${selfColor};">
        <div class="dps-encounter-top">
          <div style="display:flex;align-items:center;gap:12px;flex-wrap:wrap;min-width:0;">
            <div data-live="bannerClassWrap" class="dps-class-emblem" style="border:1.5px solid ${selfColor};box-shadow:0 0 18px ${selfColor}36;">
              <img data-live="bannerClassImg" src="${esc(getClassIcon(selfClass, '', ctx))}" alt="${esc(selfClass)}" width="36" height="36" style="width:36px;height:36px;object-fit:contain;" onerror="this.style.display='none'" />
            </div>
            <div style="min-width:0;">
              <div class="flex-wrap" style="gap:8px;">
                <h3 data-live="encounterName" style="font-size:1.12rem;font-weight:800;color:#ffffff;letter-spacing:-0.015em;">${esc(snap.encounterName || 'Aion 2 Live')}</h3>
                <span data-live="bannerClassBadge" class="badge" style="background:${selfColor}24;color:${selfColor};border:1px solid ${selfColor}66;font-size:0.72rem;">${esc(selfClass)}</span>
                <span class="badge ${(snap.mode || '').toLowerCase() === 'npcap' && snap.active ? 'live-pulse' : ''}" data-live="modeBadge" style="background:${modeMeta.bg};color:${modeMeta.color};border:1px solid ${modeMeta.border};">${modeMeta.label}</span>
              </div>
              <div data-live="statusMessage" class="muted" style="font-size:0.8rem;margin-top:3px;">${esc(snap.statusMessage || '')}</div>
            </div>
          </div>

          <div class="dps-kpi-strip">
            <div class="dps-kpi-tile">
              <span class="dps-kpi-label">⏱ ${t('Dauer', 'Duration')}</span>
              <span class="dps-kpi-val" data-live="duration">${fmtDur(ctx, snap.durationSeconds)}</span>
            </div>
            <div class="dps-kpi-tile is-accent">
              <span class="dps-kpi-label">⚡ Party DPS</span>
              <span class="dps-kpi-val" data-live="partyDps" style="color:var(--accent);">${fmtNum(ctx, snap.partyDps)}</span>
            </div>
            <div class="dps-kpi-tile">
              <span class="dps-kpi-label">💥 ${t('Gesamtschaden', 'Total Damage')}</span>
              <span class="dps-kpi-val" data-live="partyTotal">${fmtNum(ctx, snap.partyTotalDamage)}</span>
            </div>
            <div class="dps-kpi-tile">
              <span class="dps-kpi-label">💚 Party HPS</span>
              <span class="dps-kpi-val" data-live="partyHps" style="color:#4ade80;">${fmtNum(ctx, partyHps)}</span>
            </div>
          </div>
        </div>

        <div class="dps-boss-hp-wrap">
          <div class="flex-between" style="font-size:0.78rem;margin-bottom:6px;">
            <span style="font-weight:700;color:#fecaca;">👹 ${t('Ziel / Boss HP', 'Target / Boss HP')}</span>
            <strong class="mono" data-live="bossHpText" style="color:#f87171;font-size:0.88rem;">${bossHp.toFixed(1)}%</strong>
          </div>
          <div class="dps-boss-hp-track">
            <div class="progress-fill" data-live="bossHpFill" style="width:${bossHp.toFixed(1)}%;background:linear-gradient(90deg,#dc2626 0%,#ef4444 55%,#f59e0b 100%);box-shadow:0 0 12px rgba(239,68,68,0.5);transition:width 0.3s ease;"></div>
            <div class="dps-boss-hp-ticks"></div>
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-header">
          <div class="flex-wrap" style="gap:10px;">
            <strong style="font-size:0.98rem;">⚔ ${t('Gruppen-Meter', 'Party Meter')}</strong>
            <div class="tabs">
              <button type="button" class="tab-btn ${ui.metric === 'dps' ? 'active' : ''}" data-dps-metric="dps">DPS</button>
              <button type="button" class="tab-btn ${ui.metric === 'hps' ? 'active' : ''}" data-dps-metric="hps">HPS</button>
              <button type="button" class="tab-btn ${ui.metric === 'damage' ? 'active' : ''}" data-dps-metric="damage">${t('Gesamt', 'Total')}</button>
            </div>
          </div>
          <span class="text-muted" style="font-size:0.75rem;">${t('Base vs. Multi-Hit · Crit% · Back% · Front% · Double% · PlayNC Skill-Icons', 'Base vs. Multi-Hit · Crit% · Back% · Front% · Double% · Official PlayNC Skill Icons')}</span>
        </div>
        <div data-live="meterBody">${renderMeterTableHtml(snap, ctx)}</div>
        <div data-live="skillDrawer">${(() => {
          if (!ui.selectedCombatantId) return '';
          const found = (snap.combatants || []).find((c) => c.id === ui.selectedCombatantId);
          return found ? renderSkillDrawerHtml(found, ctx, false) : '';
        })()}</div>
      </div>

      <div class="card">
        <div class="card-header">
          <strong style="font-size:0.98rem;">📜 ${t('Live Kampf-Log (mit offiziellen PlayNC Skill-Icons)', 'Live Combat Log (Official PlayNC Skill Icons)')}</strong>
          <div class="tabs">
            <button type="button" class="tab-btn ${ui.logFilter === 'all' ? 'active' : ''}" data-log-filter="all">${t('Alle', 'All')}</button>
            <button type="button" class="tab-btn ${ui.logFilter === 'damage' ? 'active' : ''}" data-log-filter="damage">${t('Schaden', 'Damage')}</button>
            <button type="button" class="tab-btn ${ui.logFilter === 'heal' ? 'active' : ''}" data-log-filter="heal">${t('Heilung', 'Heal')}</button>
          </div>
        </div>
        <div data-live="logList" class="dps-log-feed">
          ${renderLogEventsHtml(snap, ctx)}
        </div>
      </div>
    </div>
  `;

  wireLiveSubTabEvents(container, ctx);
}

export function renderDps(container, ctx) {
  const t = ctx.t || ((de) => de);
  const snap = ctx.state?.combat || ui.lastSnapshot || {};
  ui.lastSnapshot = snap;
  const isSim = (snap.mode || '').toLowerCase() === 'simulator' && Boolean(snap.active);
  const isCap = (snap.mode || '').toLowerCase() === 'npcap' && Boolean(snap.active);

  const isAdminClient = Boolean(ctx.state?.health?.isAdminClient);
  if (!isAdminClient && ui.subTab === 'protocol') ui.subTab = 'live';

  container.innerHTML = `
    <div data-dps-root>
      <div class="view-header">
        <div>
          <h1 class="view-title">📊 ${t('Live DPS & Kampf-Logs', 'Live DPS & Combat Logs')}</h1>
          <p class="view-subtitle">${t('Echtzeit Npcap-Analyse mit echten Klassen-Icons, Base/Multi-Hit Aufschlüsselung, visueller Historie & Community Meta.', 'Real-time Npcap combat analysis with real Aion 2 Class Icons, Base/Multi-Hit split, visual history & community meta.')}</p>
        </div>
        <div class="tab-bar">
          <button type="button" class="tab-btn ${ui.subTab === 'live' ? 'active' : ''}" data-dps-subtab="live">⚡ ${t('Live Meter', 'Live Meter')}</button>
          <button type="button" class="tab-btn ${ui.subTab === 'history' ? 'active' : ''}" data-dps-subtab="history">🏆 ${t('Kampf-Historie', 'Combat History')}</button>
          <button type="button" class="tab-btn ${ui.subTab === 'meta' ? 'active' : ''}" data-dps-subtab="meta">📈 ${t('Community Meta', 'Community Meta')}</button>
          ${isAdminClient ? `<button type="button" class="tab-btn ${ui.subTab === 'protocol' ? 'active' : ''}" data-dps-subtab="protocol">🧩 ${t('Protokoll', 'Protocol')}</button>` : ''}
        </div>
      </div>

      <div class="dps-control-deck">
        <div class="dps-control-top">
          <div class="flex-wrap" style="gap:8px;">
            <label class="switch dps-sim-pill">
              <input type="checkbox" data-dps-sim-toggle ${isSim ? 'checked' : ''} />
              <span class="switch-track"></span>
              <span style="font-size:0.83rem;font-weight:700;">${t('Live-Simulation (Vorschau)', 'Live Simulation (Preview)')}</span>
            </label>
            <select class="select" data-dps-encounter style="width:auto;min-width:240px;">
              ${ENCOUNTERS.map((enc) => `<option value="${esc(enc)}" ${ui.selectedEncounter === enc ? 'selected' : ''}>${esc(enc)}</option>`).join('')}
            </select>
          </div>
          <div class="flex gap-sm flex-wrap">
            <button type="button" class="btn btn-cta ${isCap ? 'btn-danger' : 'btn-primary'}" data-dps-cap-btn>
              ${isCap ? `⏹ ${t('Capture stoppen', 'Stop Capture')}` : `⚡ ${t('Live Capture', 'Start Capture')}`}
            </button>
            <button type="button" class="btn btn-cta" data-dps-reset-btn>
              ↻ ${t('Reset & Speichern', 'Reset & Save')}
            </button>
          </div>
        </div>
        ${renderNpcapTelemetryStrip(snap, ctx)}
        <div data-npcap-slot style="${ui.npcapExpanded ? '' : 'display:none;'}">
          ${renderNpcapPanelHtml(snap, ctx)}
        </div>
      </div>

      <div data-dps-tab-body></div>
    </div>
  `;

  container.querySelector('[data-dps-encounter]')?.addEventListener('change', (e) => {
    ui.selectedEncounter = e.target.value;
  });

  const simToggle = container.querySelector('[data-dps-sim-toggle]');
  if (simToggle) {
    simToggle.onchange = async () => {
      const wantRun = simToggle.checked;
      try {
        if (!wantRun) {
          await ctx.api.stopSim();
          ctx.notify?.(t('Live-Simulation gestoppt.', 'Live simulation stopped.'), 'info');
        } else {
          await ctx.api.startSim(ui.selectedEncounter);
          ctx.notify?.(t(`Live-Simulation aktiv: ${ui.selectedEncounter}`, `Live simulation active: ${ui.selectedEncounter}`), 'success');
        }
      } catch (err) {
        simToggle.checked = !wantRun;
        ctx.notify?.(err?.message || t('Simulator-Fehler', 'Simulator error'), 'error');
      }
    };
  }

  container.querySelector('[data-dps-reset-btn]')?.addEventListener('click', async () => {
    try {
      await ctx.api.resetCombat();
      ui.selectedCombatantId = null;
      ctx.notify?.(t('Begegnung zurückgesetzt & archiviert.', 'Encounter reset & archived.'), 'info');
      if (ui.subTab === 'history') loadHistory(container, ctx);
    } catch (err) {
      ctx.notify?.(err?.message || t('Reset fehlgeschlagen.', 'Reset failed'), 'error');
    }
  });

  container.querySelector('[data-dps-toggle-npcap]')?.addEventListener('click', () => {
    ui.npcapExpanded = !ui.npcapExpanded;
    const slot = container.querySelector('[data-npcap-slot]');
    if (slot) slot.style.display = ui.npcapExpanded ? '' : 'none';
    const btn = container.querySelector('[data-dps-toggle-npcap]');
    if (btn) btn.textContent = `📡 ${t('Adapter & Npcap', 'Adapter & Npcap')} ${ui.npcapExpanded ? '▲' : '▼'}`;
    if (ui.npcapExpanded) ensureDevices(container, ctx, false);
  });

  container.querySelectorAll('[data-dps-subtab]').forEach((btn) => {
    btn.onclick = () => {
      ui.subTab = btn.getAttribute('data-dps-subtab') || 'live';
      container.querySelectorAll('[data-dps-subtab]').forEach((b) => {
        b.classList.toggle('active', b.getAttribute('data-dps-subtab') === ui.subTab);
      });
      renderSubTabContent(container, ctx);
      if (ui.subTab === 'history') loadHistory(container, ctx);
      if (ui.subTab === 'meta') loadMeta(container, ctx);
      if (ui.subTab === 'protocol') loadProtocol(container, ctx);
    };
  });

  wireNpcapEvents(container, ctx);
  renderSubTabContent(container, ctx);
  if (ui.npcapExpanded) ensureDevices(container, ctx, false);
  if (ui.subTab === 'history') loadHistory(container, ctx);
  if (ui.subTab === 'meta') loadMeta(container, ctx);
  if (ui.subTab === 'protocol') loadProtocol(container, ctx);
}

export function updateDpsLive(container, snapshot, ctx) {
  if (!container || !snapshot) return;
  const root = container.querySelector('[data-dps-root]');
  if (!root) return;

  const t = getT(ctx);
  ui.lastSnapshot = snapshot;

  const mode = (snapshot.mode || 'idle').toLowerCase();
  const isSim = mode === 'simulator' && Boolean(snapshot.active);
  const isCap = mode === 'npcap' && Boolean(snapshot.active);

  const gameProcBadge = root.querySelector('[data-live="gameProcBadge"]');
  if (gameProcBadge) {
    const gameFound = Boolean(snapshot.gameProcessDetected);
    gameProcBadge.className = `badge ${gameFound ? 'badge-live' : 'badge-idle'}`;
    gameProcBadge.innerHTML = `<span class="dot ${gameFound ? 'dot-online live-pulse' : 'dot-maintenance'}"></span> AION2.exe: ${gameFound ? t('Erkannt', 'Detected') : t('Nicht aktiv', 'Not running')}`;
  }

  const simToggle = root.querySelector('[data-dps-sim-toggle]');
  if (simToggle && simToggle.checked !== isSim) simToggle.checked = isSim;

  root.querySelectorAll('[data-dps-cap-btn]').forEach((capBtn) => {
    capBtn.className = `btn btn-cta ${isCap ? 'btn-danger' : 'btn-primary'}`;
    capBtn.textContent = isCap ? `⏹ ${t('Capture stoppen', 'Stop Capture')}` : `⚡ ${t('Live Capture', 'Start Capture')}`;
  });

  const setText = (sel, text) => {
    const el = root.querySelector(sel);
    if (el && el.textContent !== text) el.textContent = text;
  };

  setText('[data-live="framesDecoded"]', fmtNum(ctx, snapshot.framesDecoded || 0));
  setText('[data-live="lz4Decoded"]', fmtNum(ctx, snapshot.lz4BundlesDecoded || 0));
  setText('[data-live="packets"]', `${fmtNum(ctx, snapshot.packetsCaptured || 0)} / ${fmtNum(ctx, snapshot.combatPacketsMatched || 0)}`);

  const pingEl = root.querySelector('[data-live="dpsPing"]');
  if (pingEl) {
    const pingMs = Number(snapshot.pingMs || ctx.state?.livePing?.pingMs || 0);
    pingEl.textContent = pingMs > 0 ? `${Math.round(pingMs)} ms` : '-- ms';
    pingEl.style.color = pingMs <= 0 ? '#94a3b8' : pingMs <= 55 ? '#4ade80' : pingMs <= 115 ? '#fbbf24' : '#f87171';
  }

  const syncPill = root.querySelector('[data-live="npcapSyncPill"]');
  if (syncPill) {
    syncPill.className = `badge ${snapshot.streamSynchronized ? 'badge-live' : isCap ? 'badge-sim' : 'badge-idle'}`;
    syncPill.textContent = snapshot.streamSynchronized
      ? `● Sync · Port :${snapshot.lockedPort || '?'}`
      : isCap
        ? t('◌ Suche Port/Heartbeat…', '◌ Scanning Port/Heartbeat…')
        : t('Npcap Standby', 'Npcap Standby');
  }

  if (ui.subTab !== 'live') return;

  const selfClass = resolveSelfClass(snapshot, ctx);
  const selfColor = getClassColor(ctx, selfClass);
  const bannerWrap = root.querySelector('[data-live="bannerClassWrap"]');
  if (bannerWrap) bannerWrap.style.borderColor = selfColor;
  const bannerImg = root.querySelector('[data-live="bannerClassImg"]');
  if (bannerImg) {
    bannerImg.src = getClassIcon(selfClass, '', ctx);
    bannerImg.style.display = '';
  }
  const bannerBadge = root.querySelector('[data-live="bannerClassBadge"]');
  if (bannerBadge) {
    bannerBadge.textContent = selfClass;
    bannerBadge.style.color = selfColor;
    bannerBadge.style.background = `${selfColor}22`;
    bannerBadge.style.borderColor = `${selfColor}66`;
  }

  setText('[data-live="encounterName"]', snapshot.encounterName || 'Aion 2 Live');
  setText('[data-live="statusMessage"]', snapshot.statusMessage || '');
  setText('[data-live="duration"]', fmtDur(ctx, snapshot.durationSeconds));
  setText('[data-live="partyTotal"]', fmtNum(ctx, snapshot.partyTotalDamage));
  setText('[data-live="partyDps"]', fmtNum(ctx, snapshot.partyDps));
  const livePartyHps = (Array.isArray(snapshot.combatants) ? snapshot.combatants : []).reduce((acc, c) => acc + Number(c.hps || 0), 0);
  setText('[data-live="partyHps"]', fmtNum(ctx, livePartyHps));

  const modeBadge = root.querySelector('[data-live="modeBadge"]');
  if (modeBadge) {
    const meta = getModeMeta(snapshot, t);
    modeBadge.textContent = meta.label;
    modeBadge.classList.toggle('live-pulse', isCap);
    modeBadge.style.background = meta.bg;
    modeBadge.style.color = meta.color;
    modeBadge.style.border = `1px solid ${meta.border}`;
  }

  const bossHp = Math.max(0, Math.min(100, Number(snapshot.bossHpPercent ?? 100)));
  setText('[data-live="bossHpText"]', `${bossHp.toFixed(1)}%`);
  const hpFill = root.querySelector('[data-live="bossHpFill"]');
  if (hpFill) hpFill.style.width = `${bossHp.toFixed(1)}%`;

  const meterBody = root.querySelector('[data-live="meterBody"]');
  if (meterBody) meterBody.innerHTML = renderMeterTableHtml(snapshot, ctx);

  const drawer = root.querySelector('[data-live="skillDrawer"]');
  if (drawer) {
    if (ui.selectedCombatantId) {
      const found = (snapshot.combatants || []).find((c) => c.id === ui.selectedCombatantId);
      drawer.innerHTML = found ? renderSkillDrawerHtml(found, ctx, false) : '';
    } else if (drawer.innerHTML !== '') {
      drawer.innerHTML = '';
    }
  }

  const logList = root.querySelector('[data-live="logList"]');
  if (logList) logList.innerHTML = renderLogEventsHtml(snapshot, ctx);
}
