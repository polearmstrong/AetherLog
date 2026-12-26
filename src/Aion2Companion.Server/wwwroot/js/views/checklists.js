// AetherLog v2 — Overhauled Character-Synced Daily & Weekly Checklists
// Top header with active character portrait + real Class PNG icon + Live Daily Reset (HH:MM:SS)
// & Live Weekly Reset (Xd HH:MM) countdown cards, PlayNC Character Switcher (zero demo names),
// Grouped Daily & Weekly sections across 5 authentic Aion 2 categories, reward badges,
// crisp progress rings/bars, 1-click resets & Add Custom Task form — 100% EN/DE.

const CATEGORIES = [
  { id: 'Dungeons & Raids', icon: '🏰', color: '#818cf8', de: 'Dungeons & Raids', en: 'Dungeons & Raids' },
  { id: 'Abyss & PvP', icon: '🔥', color: '#f43f5e', de: 'Abyss & PvP', en: 'Abyss & PvP' },
  { id: 'Events & Bosses', icon: '⚡', color: '#f59e0b', de: 'Events & Bosse', en: 'Events & Bosses' },
  { id: 'Daeva Pass', icon: '✨', color: '#38bdf8', de: 'Daeva Pass', en: 'Daeva Pass' },
  { id: 'Crafting & Economy', icon: '⚒', color: '#2dd4bf', de: 'Handwerk & Wirtschaft', en: 'Crafting & Economy' }
];

const DEMO_NAMES = new Set(['vaeloria', 'kaelen', 'lyra', 'tharos', 'seraphina', 'drakon']);

const ui = {
  cadenceFilter: 'all', // all | daily | weekly
  categoryFilter: 'all',
  selectedCharId: null, // null -> auto-follow active synced character
  lastActiveKey: null,
  showAddTaskForm: false
};

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function getClassColor(ctx, className) {
  return ctx?.classColor ? ctx.classColor(className) : (ctx?.state?.settings?.classColors?.[className] || '#818cf8');
}

function getT(ctx) {
  if (typeof ctx?.t === 'function') return ctx.t;
  return (de, en) => (ctx?.state?.settings?.language === 'en' ? (en ?? de) : de);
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

function renderClassImg(ctx, cls, size = 20) {
  if (typeof ctx?.renderClassIcon === 'function') return ctx.renderClassIcon(cls, size);
  const url = typeof ctx?.getClassIconUrl === 'function'
    ? ctx.getClassIconUrl(cls)
    : (typeof window !== 'undefined' && typeof window.getClassIconUrl === 'function')
      ? window.getClassIconUrl(cls)
      : `/assets/classes/${getClassSlug(cls)}.png`;
  return `<img src="${esc(url)}" alt="${esc(cls || '')}" width="${size}" height="${size}" class="class-icon-img" style="width:${size}px;height:${size}px;" onerror="this.style.display='none'" />`;
}

function renderProgressRing(pct, color, size = 48) {
  const r = (size - 6) / 2;
  const circ = 2 * Math.PI * r;
  const clamped = Math.max(0, Math.min(100, pct));
  const dash = circ - (clamped / 100) * circ;
  return `
    <svg width="${size}" height="${size}" viewBox="0 0 ${size} ${size}" style="flex-shrink:0;">
      <circle cx="${size / 2}" cy="${size / 2}" r="${r}" fill="none" stroke="rgba(148,163,184,0.16)" stroke-width="4.2" />
      <circle cx="${size / 2}" cy="${size / 2}" r="${r}" fill="none" stroke="${clamped === 100 ? '#22c55e' : color}" stroke-width="4.2"
        stroke-dasharray="${circ.toFixed(1)}" stroke-dashoffset="${dash.toFixed(1)}"
        stroke-linecap="round" transform="rotate(-90 ${size / 2} ${size / 2})" />
      <text x="50%" y="53%" text-anchor="middle" dominant-baseline="middle" fill="#f1f5f9" font-size="${size >= 52 ? 12 : 10.5}" font-weight="800" font-family="var(--font-mono)">${clamped}%</text>
    </svg>
  `;
}

function normalizeCategory(task) {
  const raw = String(task?.category || '').trim().toLowerCase();
  const text = `${task?.title || ''} ${task?.notes || ''}`.toLowerCase();

  if (raw.includes('daeva') || text.includes('daeva pass')) return 'Daeva Pass';
  if (raw.includes('event') || raw.includes('boss') || text.includes('shugo festival') || text.includes('field boss') || text.includes('world boss') || text.includes('hidden cube') || text.includes('nightmare')) {
    return 'Events & Bosses';
  }
  if (raw.includes('abyss') || raw.includes('pvp') || text.includes('abyss') || text.includes('arena') || text.includes('siege') || text.includes('fortress') || text.includes('artifact')) {
    return 'Abyss & PvP';
  }
  if (raw.includes('craft') || raw.includes('econ') || raw.includes('gather') || raw.includes('legion') || raw.includes('exchange') || text.includes('craft') || text.includes('handwerk') || text.includes('black market') || text.includes('exchange') || text.includes('supply') || text.includes('odyle') || text.includes('duty mission')) {
    return 'Crafting & Economy';
  }
  return 'Dungeons & Raids';
}

function extractRewardBadges(task, ctx = null) {
  const t = getT(ctx);
  if (Array.isArray(task.rewards) && task.rewards.length > 0) return task.rewards.slice(0, 3);
  if (typeof task.reward === 'string' && task.reward.trim()) {
    return task.reward.split(/[,·&+]/).map((s) => s.trim()).filter(Boolean).slice(0, 3);
  }
  const src = `${task.notes || ''} ${task.title || ''}`;
  const found = [];
  const patterns = [
    [/odyle/i, t('⚡ Odyle-Energie', '⚡ Odyle Energy')],
    [/kinah/i, '🪙 Kinah'],
    [/abyss\s*point|\bap\b/i, '🔥 AP'],
    [/empyrean\s*trace/i, '💠 Empyrean Traces'],
    [/daevanion/i, '✦ Daevanion'],
    [/amplify/i, '⚒ Amplify Stones'],
    [/stigma/i, '✨ Stigma Shards'],
    [/manastone|soulstone/i, '💎 Stones'],
    [/medal|medaille/i, t('🏅 Medaillen', '🏅 Medals')],
    [/shugo|coin|münz/i, t('🪙 Event-Münzen', '🪙 Event Coins')],
    [/key|cube|würfel/i, '🗝 Cube Keys'],
    [/ludra|raid|sanctuary|transcendence|expedition/i, '🛡 Dungeon/Raid Loot']
  ];
  for (const [rx, label] of patterns) {
    if (rx.test(src)) found.push(label);
    if (found.length >= 2) break;
  }
  return found;
}

function computeNextDailyResetMs(cl) {
  if (cl?.nextDailyResetUtc) {
    const ms = Date.parse(cl.nextDailyResetUtc);
    if (Number.isFinite(ms) && ms > Date.now()) return ms;
  }
  // Aion 2 Global Daily Reset: 07:00 UTC (16:00 KST)
  const now = new Date();
  let target = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate(), 7, 0, 0, 0);
  if (target <= now.getTime()) target += 86400_000;
  return target;
}

function computeNextWeeklyResetMs(cl) {
  if (cl?.nextWeeklyResetUtc) {
    const ms = Date.parse(cl.nextWeeklyResetUtc);
    if (Number.isFinite(ms) && ms > Date.now()) return ms;
  }
  // Aion 2 Global Weekly Reset: Wednesday (3) 07:00 UTC (16:00 KST)
  const now = new Date();
  const base = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate(), 7, 0, 0, 0);
  const dow = now.getUTCDay();
  let daysAhead = (3 - dow + 7) % 7;
  let target = base + daysAhead * 86400_000;
  if (target <= now.getTime()) target += 7 * 86400_000;
  return target;
}

function formatDailyHms(msRemaining) {
  const sec = Math.max(0, Math.floor(msRemaining / 1000));
  const h = Math.floor(sec / 3600);
  const m = Math.floor((sec % 3600) / 60);
  const s = sec % 60;
  return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
}

function formatWeeklyDHm(msRemaining) {
  const sec = Math.max(0, Math.floor(msRemaining / 1000));
  const d = Math.floor(sec / 86400);
  const h = Math.floor((sec % 86400) / 3600);
  const m = Math.floor((sec % 3600) / 60);
  return `${d}d ${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
}

export function tickChecklistTimers(container, ctx) {
  if (!container) return;
  const cl = ctx?.state?.checklists;
  const now = Date.now();
  const dailyEl = container.querySelector('[data-cl-daily-reset]');
  const weeklyEl = container.querySelector('[data-cl-weekly-reset]');
  if (dailyEl) dailyEl.textContent = formatDailyHms(computeNextDailyResetMs(cl) - now);
  if (weeklyEl) weeklyEl.textContent = formatWeeklyDHm(computeNextWeeklyResetMs(cl) - now);
}

function resolveAccountCharacters(ctx) {
  const clChars = Array.isArray(ctx.state?.checklists?.characters) ? ctx.state.checklists.characters : [];
  const roster = Array.isArray(ctx.state?.roster) ? ctx.state.roster : [];
  const me = ctx.state?.myCharacter || null;

  const activeName = (me?.name || roster.find((r) => r.isActive)?.name || '').trim().toLowerCase();
  const merged = [];
  const seen = new Set();

  const pushChar = (entry) => {
    const key = (entry.name || '').trim().toLowerCase();
    if (!key || DEMO_NAMES.has(key) || seen.has(key)) return;
    seen.add(key);
    merged.push(entry);
  };

  if (me?.detected && me.name) {
    const meKey = me.name.trim().toLowerCase();
    const clMatch = clChars.find((c) => (c.name || '').trim().toLowerCase() === meKey);
    const rMatch = roster.find((r) => (r.name || '').trim().toLowerCase() === meKey);
    const region = String(me.region || rMatch?.region || ctx.state?.settings?.defaultRegion || 'eu').toUpperCase();
    const srv = me.serverName || me.profile?.server || clMatch?.server || rMatch?.serverName || '';
    pushChar({
      id: clMatch?.id || rMatch?.id || me.name,
      name: me.name,
      className: me.profile?.className || me.className || clMatch?.className || rMatch?.className || 'Gladiator',
      server: srv,
      region,
      level: me.profile?.level || rMatch?.level || 0,
      profileImageUrl: me.profile?.profileImageUrl || rMatch?.profileImageUrl || '',
      combatPower: me.profile?.combatPower || rMatch?.combatPower || 0,
      isActive: true
    });
  }

  for (const ch of clChars) {
    const key = (ch.name || '').trim().toLowerCase();
    const rMatch = roster.find((r) => (r.name || '').trim().toLowerCase() === key);
    pushChar({
      id: ch.id,
      name: ch.name,
      className: ch.className || rMatch?.className || 'Gladiator',
      server: ch.server || rMatch?.serverName || '',
      region: String(rMatch?.region || ctx.state?.settings?.defaultRegion || 'eu').toUpperCase(),
      level: rMatch?.level || 0,
      profileImageUrl: rMatch?.profileImageUrl || '',
      combatPower: rMatch?.combatPower || 0,
      isActive: activeName ? key === activeName : Boolean(rMatch?.isActive)
    });
  }

  for (const r of roster) {
    const key = (r.name || '').trim().toLowerCase();
    pushChar({
      id: r.id || r.name,
      name: r.name,
      className: r.className || 'Gladiator',
      server: r.serverName || '',
      region: String(r.region || ctx.state?.settings?.defaultRegion || 'eu').toUpperCase(),
      level: r.level || 0,
      profileImageUrl: r.profileImageUrl || '',
      combatPower: r.combatPower || 0,
      isActive: activeName ? key === activeName : Boolean(r.isActive)
    });
  }

  merged.sort((a, b) => (b.isActive ? 1 : 0) - (a.isActive ? 1 : 0));
  return { characters: merged, activeName };
}

async function syncChecklistsState(ctx) {
  const playNcLang = ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE';
  const data = ctx.api?.getChecklists
    ? await ctx.api.getChecklists(playNcLang)
    : await fetch(`/api/checklists?lang=${encodeURIComponent(playNcLang)}`).then((r) => r.json());
  if (ctx.state && data) ctx.state.checklists = data;
}

function renderGroupedTaskList(ch, tasks, progress, cadenceLabel, cadenceAccent, ctx) {
  const t = ctx.t || ((de, en) => en);
  if (tasks.length === 0) return '';

  const doneCount = tasks.filter((tk) => Number(progress[`${ch.id}:${tk.id}`] || 0) >= Math.max(1, Number(tk.maxCount || 1))).length;
  const pct = Math.round((doneCount / tasks.length) * 100);

  // Group tasks into the 5 canonical categories preserving category order
  const groups = CATEGORIES.map((cat) => ({
    cat,
    items: tasks.filter((tk) => normalizeCategory(tk) === cat.id)
  })).filter((g) => g.items.length > 0);

  return `
    <div style="margin-bottom:14px;">
      <div class="flex-between" style="margin-bottom:8px;">
        <div class="flex" style="gap:8px;">
          <span style="width:9px;height:9px;border-radius:50%;background:${cadenceAccent};box-shadow:0 0 8px ${cadenceAccent};"></span>
          <strong style="font-size:0.94rem;">${cadenceLabel}</strong>
          <span class="mono badge" style="background:${cadenceAccent}1c;color:${cadenceAccent};border-color:${cadenceAccent}55;">${doneCount}/${tasks.length} (${pct}%)</span>
        </div>
        <div class="progress-bar" style="width:140px;height:6px;">
          <div class="progress-fill" style="width:${pct}%;background:${pct === 100 ? '#22c55e' : cadenceAccent};"></div>
        </div>
      </div>

      <div class="stack" style="gap:10px;">
        ${groups.map(({ cat, items }) => {
          const gDone = items.filter((tk) => Number(progress[`${ch.id}:${tk.id}`] || 0) >= Math.max(1, Number(tk.maxCount || 1))).length;
          const gPct = Math.round((gDone / items.length) * 100);
          return `
            <div class="cl-category-group" style="border-left:3px solid ${cat.color};">
              <div class="flex-between" style="margin-bottom:7px;">
                <div class="flex" style="gap:6px;">
                  <span>${cat.icon}</span>
                  <strong style="font-size:0.83rem;color:${cat.color};">${t(cat.de, cat.en)}</strong>
                  <span class="mono muted" style="font-size:0.72rem;">${gDone}/${items.length}</span>
                </div>
                <div class="progress-bar" style="width:82px;height:4px;">
                  <div class="progress-fill" style="width:${gPct}%;background:${gPct === 100 ? '#22c55e' : cat.color};"></div>
                </div>
              </div>

              <div class="stack" style="gap:5px;">
                ${items.map((tk) => {
                  const max = Math.max(1, Number(tk.maxCount || 1));
                  const cur = Number(progress[`${ch.id}:${tk.id}`] || 0);
                  const complete = cur >= max;
                  const rewards = extractRewardBadges(tk, ctx);
                  return `
                    <div class="cl-task-row ${complete ? 'is-complete' : ''}">
                      <div data-cl-toggle data-cl-char-id="${esc(ch.id)}" data-cl-task-id="${esc(tk.id)}" style="display:flex;align-items:center;gap:10px;flex:1;min-width:0;cursor:pointer;">
                        <span class="mono" style="display:inline-flex;align-items:center;justify-content:center;width:24px;height:24px;border-radius:6px;font-size:0.78rem;font-weight:800;flex-shrink:0;background:${complete ? '#22c55e' : 'rgba(148,163,184,0.14)'};color:${complete ? '#06120b' : '#f1f5f9'};border:1px solid ${complete ? '#4ade80' : 'rgba(148,163,184,0.28)'};">
                          ${complete ? '✓' : cur}
                        </span>
                        <div style="min-width:0;flex:1;">
                          <div style="font-size:0.85rem;font-weight:600;${complete ? 'text-decoration:line-through;opacity:0.62;' : ''}">${esc(tk.title)}</div>
                          <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;margin-top:2px;">
                            ${tk.notes ? `<span class="muted" style="font-size:0.72rem;">${esc(tk.notes)}</span>` : ''}
                            ${rewards.map((rw) => `<span class="pill" style="font-size:0.65rem;padding:1px 6px;border-color:rgba(250,204,21,0.34);color:#fde68a;">${esc(rw)}</span>`).join('')}
                          </div>
                        </div>
                      </div>
                      <div class="flex" style="gap:5px;flex-shrink:0;">
                        <button type="button" class="btn btn-xs mono ${complete ? 'btn-success' : ''}" data-cl-toggle data-cl-char-id="${esc(ch.id)}" data-cl-task-id="${esc(tk.id)}">${cur}/${max}</button>
                        <button type="button" class="btn btn-ghost btn-xs" data-delete-task="${esc(tk.id)}" title="${t('Aufgabe löschen', 'Delete task')}" style="opacity:0.6;">🗑</button>
                      </div>
                    </div>`;
                }).join('')}
              </div>
            </div>`;
        }).join('')}
      </div>
    </div>
  `;
}

function draw(container, ctx) {
  const t = ctx.t || ((de, en) => en);
  const cl = ctx.state?.checklists || { characters: [], tasks: [], progress: {} };
  const allTasks = Array.isArray(cl.tasks) ? cl.tasks : [];
  const progress = cl.progress || {};
  const { characters, activeName } = resolveAccountCharacters(ctx);

  // Auto-switch selected character whenever active synced character changes
  const activeChar = characters.find((c) => c.isActive) || characters[0] || null;
  const activeKey = activeChar ? `${activeChar.id}:${activeChar.name}` : activeName;
  if (activeKey && ui.lastActiveKey !== activeKey) {
    ui.lastActiveKey = activeKey;
    if (activeChar) ui.selectedCharId = activeChar.id;
  }

  if (ui.selectedCharId && ui.selectedCharId !== 'all' && !characters.some((c) => c.id === ui.selectedCharId)) {
    ui.selectedCharId = characters[0]?.id || 'all';
  }
  if (!ui.selectedCharId && characters.length > 0) {
    ui.selectedCharId = (activeChar || characters[0]).id;
  }

  const calcStats = (charId, cadence = null) => {
    const scope = cadence ? allTasks.filter((tk) => String(tk.cadence || '').toLowerCase() === cadence) : allTasks;
    let done = 0;
    for (const tk of scope) {
      const cur = Number(progress[`${charId}:${tk.id}`] || 0);
      if (cur >= Math.max(1, Number(tk.maxCount || 1))) done++;
    }
    const total = scope.length;
    const pct = total > 0 ? Math.round((done / total) * 100) : 0;
    return { done, total, pct };
  };

  const heroChar = characters.find((c) => c.id === ui.selectedCharId) || activeChar;
  const heroColor = heroChar ? getClassColor(ctx, heroChar.className) : '#818cf8';
  const heroDaily = heroChar ? calcStats(heroChar.id, 'daily') : { done: 0, total: allTasks.filter((x) => String(x.cadence || '').toLowerCase() === 'daily').length, pct: 0 };
  const heroWeekly = heroChar ? calcStats(heroChar.id, 'weekly') : { done: 0, total: allTasks.filter((x) => String(x.cadence || '').toLowerCase() === 'weekly').length, pct: 0 };

  const nowMs = Date.now();
  const dailyCountdown = formatDailyHms(computeNextDailyResetMs(cl) - nowMs);
  const weeklyCountdown = formatWeeklyDHm(computeNextWeeklyResetMs(cl) - nowMs);

  const npcapLive = Boolean(ctx.state?.combat?.mode === 'npcap' && ctx.state?.combat?.active);
  const autoProgressCount = heroChar
    ? allTasks.filter((tk) => Number(progress[`${heroChar.id}:${tk.id}`] || 0) > 0).length
    : 0;
  const clLiveCount = Number.isFinite(Number(cl.liveTrackedCount))
    ? Number(cl.liveTrackedCount)
    : autoProgressCount;
  const clLastSyncStr = (() => {
    const iso = cl.lastLiveSyncUtc || cl.lastAutoTrackedUtc || '';
    const ms = iso ? Date.parse(iso) : NaN;
    if (!Number.isFinite(ms)) return '';
    try {
      return new Date(ms).toLocaleTimeString(ctx.state?.settings?.language === 'en' ? 'en-US' : 'de-DE', {
        hour: '2-digit',
        minute: '2-digit'
      });
    } catch {
      return '';
    }
  })();
  const clHasLive = npcapLive || clLiveCount > 0;

  const visibleChars = ui.selectedCharId === 'all'
    ? characters
    : characters.filter((c) => c.id === ui.selectedCharId);

  const filterTasks = (cadence) => allTasks.filter((tk) => {
    if (String(tk.cadence || '').toLowerCase() !== cadence) return false;
    if (ui.categoryFilter !== 'all' && normalizeCategory(tk) !== ui.categoryFilter) return false;
    return true;
  });

  container.innerHTML = `
    <div data-checklists-root>
      <!-- Top Header: Active Character Portrait + Class PNG + Live Daily & Weekly Reset Countdown Cards -->
      <div class="cl-hero-grid" style="margin-bottom:14px;">
        <div class="hero-profile-banner" style="margin-bottom:0;display:flex;align-items:center;justify-content:space-between;gap:14px;flex-wrap:wrap;">
          <div class="flex" style="gap:12px;min-width:0;">
            ${heroChar?.profileImageUrl
              ? `<div style="position:relative;width:54px;height:54px;flex-shrink:0;">
                   <img src="${esc(heroChar.profileImageUrl)}" alt="" referrerpolicy="no-referrer" style="width:54px;height:54px;border-radius:12px;object-fit:cover;border:2px solid ${heroColor};box-shadow:0 0 14px ${heroColor}44;display:block;" onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" />
                   <div style="width:54px;height:54px;border-radius:12px;display:none;place-items:center;background:${heroColor}1c;border:2px solid ${heroColor}66;">${renderClassImg(ctx, heroChar?.className || 'Gladiator', 36)}</div>
                 </div>`
              : `<div style="width:54px;height:54px;border-radius:12px;display:grid;place-items:center;background:${heroColor}1c;border:2px solid ${heroColor}66;flex-shrink:0;">${renderClassImg(ctx, heroChar?.className || 'Gladiator', 36)}</div>`}
            <div style="min-width:0;">
              <div class="flex-wrap" style="gap:7px;">
                ${heroChar ? renderClassImg(ctx, heroChar.className, 22) : ''}
                <h1 class="view-title" style="font-size:1.15rem;">
                  ${heroChar ? esc(heroChar.name) : t('Daily & Weekly Checklisten', 'Daily & Weekly Checklists')}
                </h1>
                ${heroChar ? `<span class="badge" style="background:${heroColor}1e;color:${heroColor};border-color:${heroColor}55;">${esc(heroChar.className)}${heroChar.level ? ` · Lv.${heroChar.level}` : ''}</span>` : ''}
                ${heroChar?.server ? `<span class="pill">${esc(heroChar.region)} ${esc(heroChar.server)}</span>` : ''}
                <span class="live-npcap-sync-pill ${clHasLive ? '' : 'is-idle'}" title="${t('Synchronisiert Dungeons, Abyss, Arena, Bosse & Odyle 1:1 live über Npcap', 'Auto-syncs Dungeons, Abyss, Arena, Bosses & Odyle 1:1 live via Npcap')}">
                  <span class="dot ${clHasLive ? 'dot-online live-pulse' : 'dot-online'}" style="width:6px;height:6px;"></span>
                  <span>📡 ${t('Live Npcap Sync', 'Live Npcap Sync')}<span class="mono">${clLiveCount > 0 ? ` · ${clLiveCount} ${t('aktiv', 'tracked')}` : ''}${clLastSyncStr ? ` · ${esc(clLastSyncStr)}` : ''}</span></span>
                </span>
              </div>
              <p class="view-subtitle" style="margin-top:3px;">
                ${t('Automatisch mit deinen PlayNC-Account-Charakteren synchronisiert — wechselt sofort beim Umloggen.', 'Automatically synced with your PlayNC account characters — switches instantly when your active character changes.')}
              </p>
            </div>
          </div>

          <div class="flex" style="gap:12px;">
            <div class="flex" style="gap:8px;">
              ${renderProgressRing(heroDaily.pct, '#38bdf8', 50)}
              <div>
                <div style="font-size:0.68rem;text-transform:uppercase;color:var(--text-muted);font-weight:700;">${t('Täglich', 'Daily')}</div>
                <div class="mono" style="font-size:0.92rem;font-weight:800;">${heroDaily.done}/${heroDaily.total}</div>
              </div>
            </div>
            <div class="flex" style="gap:8px;">
              ${renderProgressRing(heroWeekly.pct, '#c084fc', 50)}
              <div>
                <div style="font-size:0.68rem;text-transform:uppercase;color:var(--text-muted);font-weight:700;">${t('Wöchentlich', 'Weekly')}</div>
                <div class="mono" style="font-size:0.92rem;font-weight:800;">${heroWeekly.done}/${heroWeekly.total}</div>
              </div>
            </div>
          </div>
        </div>

        <!-- Live Daily Reset Card (HH:MM:SS) -->
        <div class="card cl-reset-card" style="border-top:2px solid #38bdf8;">
          <div class="stat-label" style="color:#7dd3fc;">⏱ ${t('Täglicher Reset', 'Daily Reset')}</div>
          <div class="mono" data-cl-daily-reset style="font-size:1.38rem;font-weight:800;color:#ffffff;letter-spacing:0.03em;margin:3px 0;">${dailyCountdown}</div>
          <div class="muted" style="font-size:0.71rem;">07:00 UTC · ${t('Auto-Reset aktiv', 'Auto-reset active')}</div>
        </div>

        <!-- Live Weekly Reset Card (Xd HH:MM) -->
        <div class="card cl-reset-card" style="border-top:2px solid #c084fc;">
          <div class="stat-label" style="color:#d8b4fe;">📅 ${t('Wöchentlicher Reset', 'Weekly Reset')}</div>
          <div class="mono" data-cl-weekly-reset style="font-size:1.38rem;font-weight:800;color:#ffffff;letter-spacing:0.03em;margin:3px 0;">${weeklyCountdown}</div>
          <div class="muted" style="font-size:0.71rem;">${t('Mittwoch 07:00 UTC', 'Wednesday 07:00 UTC')}</div>
        </div>
      </div>

      <!-- Character Switcher + Reset & Add Task Toolbar -->
      <div class="card" style="padding:12px 14px;margin-bottom:14px;">
        <div class="flex-between flex-wrap" style="gap:10px;margin-bottom:10px;">
          <div class="flex-wrap" style="gap:6px;">
            <span class="text-muted" style="font-size:0.74rem;font-weight:700;text-transform:uppercase;">${t('Charakter:', 'Character:')}</span>
            ${characters.map((ch) => {
              const color = getClassColor(ctx, ch.className);
              const st = calcStats(ch.id);
              const selected = ui.selectedCharId === ch.id;
              return `
                <button type="button" class="btn btn-sm ${selected ? 'btn-primary' : ''}" data-cl-char="${esc(ch.id)}" style="${selected ? '' : `border-color:${color}55;`}">
                  ${renderClassImg(ctx, ch.className, 16)}
                  <span>${esc(ch.name)}</span>
                  ${ch.isActive ? `<span class="badge badge-live" style="font-size:0.62rem;padding:1px 5px;">● ${t('Aktiv', 'Active')}</span>` : ''}
                  <span class="mono" style="opacity:0.86;font-size:0.73rem;">${st.done}/${st.total}</span>
                </button>`;
            }).join('')}
            ${characters.length > 1 ? `
              <button type="button" class="btn btn-sm ${ui.selectedCharId === 'all' ? 'btn-primary' : 'btn-ghost'}" data-cl-char="all">
                ${t('Alle vergleichen', 'Compare All')} (${characters.length})
              </button>` : ''}
          </div>

          <div class="flex-wrap" style="gap:7px;">
            <button type="button" class="btn btn-sm btn-cta" data-cl-reset="daily">↻ ${t('Daily zurücksetzen', 'Reset Daily')}</button>
            <button type="button" class="btn btn-sm btn-cta" data-cl-reset="weekly">↻ ${t('Weekly zurücksetzen', 'Reset Weekly')}</button>
            <button type="button" class="btn btn-primary btn-sm btn-cta" data-toggle-add-task>+ ${t('Eigene Aufgabe', 'Add Custom Task')}</button>
          </div>
        </div>

        <div class="flex-between flex-wrap" style="gap:8px;padding-top:8px;border-top:1px solid var(--border-subtle);">
          <div class="tabs">
            <button type="button" class="tab-btn ${ui.cadenceFilter === 'all' ? 'active' : ''}" data-cl-cadence="all">${t('Alle', 'All')} (${allTasks.length})</button>
            <button type="button" class="tab-btn ${ui.cadenceFilter === 'daily' ? 'active' : ''}" data-cl-cadence="daily">☀ Daily (${allTasks.filter((x) => String(x.cadence || '').toLowerCase() === 'daily').length})</button>
            <button type="button" class="tab-btn ${ui.cadenceFilter === 'weekly' ? 'active' : ''}" data-cl-cadence="weekly">📅 Weekly (${allTasks.filter((x) => String(x.cadence || '').toLowerCase() === 'weekly').length})</button>
          </div>

          <div class="flex-wrap" style="gap:6px;">
            <button type="button" class="pill-btn ${ui.categoryFilter === 'all' ? 'active' : ''}" data-cl-cat="all">${t('Alle Kategorien', 'All Categories')}</button>
            ${CATEGORIES.map((cat) => `
              <button type="button" class="pill-btn ${ui.categoryFilter === cat.id ? 'active' : ''}" data-cl-cat="${esc(cat.id)}" style="${ui.categoryFilter === cat.id ? `border-color:${cat.color};` : ''}">
                ${cat.icon} ${t(cat.de, cat.en)}
              </button>`).join('')}
          </div>
        </div>
      </div>

      ${ui.showAddTaskForm ? `
        <form data-add-task-form class="card" style="margin-bottom:14px;border-color:rgba(var(--accent-rgb),0.55);">
          <div class="flex-between" style="margin-bottom:10px;">
            <strong>+ ${t('Neue Checklisten-Aufgabe hinzufügen', 'Add Custom Checklist Task')}</strong>
            <button type="button" class="btn btn-ghost btn-xs" data-toggle-add-task>✕</button>
          </div>
          <div class="grid-3" style="margin-bottom:10px;">
            <div class="form-group">
              <label class="form-label">${t('Titel', 'Task Title')} *</label>
              <input class="input" name="title" required placeholder="${t('z.B. Abyssal Forge: Ludra Clear', 'e.g. Abyssal Forge: Ludra Clear')}" />
            </div>
            <div class="form-group">
              <label class="form-label">${t('Rhythmus', 'Cadence')}</label>
              <select class="select" name="cadence">
                <option value="daily">${t('Täglich (Daily)', 'Daily')}</option>
                <option value="weekly">${t('Wöchentlich (Weekly)', 'Weekly')}</option>
              </select>
            </div>
            <div class="form-group">
              <label class="form-label">${t('Kategorie', 'Category')}</label>
              <select class="select" name="category">
                ${CATEGORIES.map((c) => `<option value="${esc(c.id)}">${t(c.de, c.en)}</option>`).join('')}
              </select>
            </div>
          </div>
          <div style="display:grid;grid-template-columns:120px 1fr auto;gap:10px;align-items:end;">
            <div class="form-group">
              <label class="form-label">${t('Ziel-Anzahl', 'Max Count')}</label>
              <input class="input mono" name="maxCount" type="number" min="1" max="20" value="1" />
            </div>
            <div class="form-group">
              <label class="form-label">${t('Belohnung / Notiz', 'Reward / Notes')}</label>
              <input class="input" name="notes" placeholder="${t('z.B. Kinah, Empyrean Traces, AP…', 'e.g. Kinah, Empyrean Traces, AP…')}" />
            </div>
            <button type="submit" class="btn btn-primary btn-cta">💾 ${t('Speichern', 'Save Task')}</button>
          </div>
        </form>` : ''}

      ${visibleChars.length === 0
        ? `<div class="empty-state">
            <div style="font-weight:700;margin-bottom:4px;">${t('Noch kein Charakter synchronisiert', 'No synced character detected yet')}</div>
            <div class="muted" style="font-size:0.84rem;">${t('Logge dich in Aion 2 ein oder verknüpfe deinen Charakter in der Armory — er erscheint hier automatisch ohne Demo-Charaktere.', 'Log into Aion 2 or bind your character in the Armory — it binds here automatically with zero demo characters.')}</div>
          </div>`
        : `<div class="${visibleChars.length > 1 ? 'grid-2' : ''}" style="gap:14px;">
            ${visibleChars.map((ch) => {
              const color = getClassColor(ctx, ch.className);
              const st = calcStats(ch.id);
              const dailyTasks = ui.cadenceFilter === 'weekly' ? [] : filterTasks('daily');
              const weeklyTasks = ui.cadenceFilter === 'daily' ? [] : filterTasks('weekly');

              return `
                <div class="card" style="border-top:3px solid ${color};">
                  ${visibleChars.length > 1 ? `
                    <div class="flex-between flex-wrap" style="margin-bottom:12px;padding-bottom:10px;border-bottom:1px solid var(--border-subtle);">
                      <div class="flex gap-md">
                        ${renderProgressRing(st.pct, color, 44)}
                        <div>
                          <div class="flex-wrap" style="gap:6px;">
                            ${renderClassImg(ctx, ch.className, 20)}
                            <strong style="font-size:1rem;">${esc(ch.name)}</strong>
                            <span class="badge" style="background:${color}1e;color:${color};border-color:${color}55;">${esc(ch.className)}</span>
                            ${ch.server ? `<span class="pill">${esc(ch.region)} ${esc(ch.server)}</span>` : ''}
                          </div>
                        </div>
                      </div>
                      <span class="mono muted" style="font-size:0.78rem;">${st.done}/${st.total}</span>
                    </div>` : ''}

                  <div class="${ui.cadenceFilter === 'all' && visibleChars.length === 1 ? 'grid-2' : ''}" style="gap:16px;align-items:start;">
                    ${dailyTasks.length > 0 ? renderGroupedTaskList(ch, dailyTasks, progress, `☀ ${t('Tägliche Aufgaben', 'Daily Checklist')}`, '#38bdf8', ctx) : ''}
                    ${weeklyTasks.length > 0 ? renderGroupedTaskList(ch, weeklyTasks, progress, `📅 ${t('Wöchentliche Aufgaben', 'Weekly Checklist')}`, '#c084fc', ctx) : ''}
                  </div>

                  ${dailyTasks.length === 0 && weeklyTasks.length === 0
                    ? `<div class="empty-state">${t('Keine Aufgaben für diesen Filter.', 'No tasks match this filter.')}</div>`
                    : ''}
                </div>`;
            }).join('')}
          </div>`}
    </div>
  `;

  wireEvents(container, ctx);
}

function wireEvents(container, ctx) {
  const t = getT(ctx);

  container.querySelectorAll('[data-cl-char]').forEach((btn) => {
    btn.onclick = () => {
      ui.selectedCharId = btn.getAttribute('data-cl-char');
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-cl-cadence]').forEach((btn) => {
    btn.onclick = () => {
      ui.cadenceFilter = btn.getAttribute('data-cl-cadence') || 'all';
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-cl-cat]').forEach((btn) => {
    btn.onclick = () => {
      ui.categoryFilter = btn.getAttribute('data-cl-cat') || 'all';
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-toggle-add-task]').forEach((btn) => {
    btn.onclick = () => {
      ui.showAddTaskForm = !ui.showAddTaskForm;
      draw(container, ctx);
    };
  });

  const addTaskForm = container.querySelector('[data-add-task-form]');
  if (addTaskForm) {
    addTaskForm.onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(addTaskForm);
      const payload = {
        title: String(fd.get('title') || '').trim(),
        cadence: String(fd.get('cadence') || 'daily'),
        category: String(fd.get('category') || 'Dungeons & Raids'),
        maxCount: Math.max(1, parseInt(String(fd.get('maxCount') || '1'), 10) || 1),
        notes: String(fd.get('notes') || '').trim()
      };
      if (!payload.title) return;
      try {
        await ctx.api.addTask(payload);
        await syncChecklistsState(ctx);
        ui.showAddTaskForm = false;
        ctx.notify?.(t('Aufgabe hinzugefügt!', 'Task added!'), 'success');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Aufgabe konnte nicht hinzugefügt werden.', 'Add task failed'), 'error');
      }
    };
  }

  container.querySelectorAll('[data-delete-task]').forEach((btn) => {
    btn.onclick = async () => {
      const taskId = btn.getAttribute('data-delete-task');
      try {
        await ctx.api.deleteTask(taskId);
        await syncChecklistsState(ctx);
        ctx.notify?.(t('Aufgabe gelöscht.', 'Task deleted.'), 'info');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Aufgabe konnte nicht gelöscht werden.', 'Delete task failed'), 'error');
      }
    };
  });

  container.querySelectorAll('[data-cl-toggle]').forEach((el) => {
    el.onclick = async () => {
      const charId = el.getAttribute('data-cl-char-id') || '';
      const taskId = el.getAttribute('data-cl-task-id') || '';
      if (!charId || !taskId) return;
      try {
        const updated = await ctx.api.toggleChecklist(charId, taskId);
        if (updated && updated.characters && ctx.state) ctx.state.checklists = updated;
        else await syncChecklistsState(ctx);
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Status konnte nicht geändert werden.', 'Toggle failed'), 'error');
      }
    };
  });

  container.querySelectorAll('[data-cl-reset]').forEach((btn) => {
    btn.onclick = async () => {
      const cadence = btn.getAttribute('data-cl-reset') || 'daily';
      try {
        const updated = await ctx.api.resetChecklists(cadence);
        if (updated && updated.characters && ctx.state) ctx.state.checklists = updated;
        else await syncChecklistsState(ctx);
        ctx.notify?.(
          cadence === 'weekly'
            ? t('Weekly Checklisten zurückgesetzt.', 'Weekly checklists reset.')
            : t('Daily Checklisten zurückgesetzt.', 'Daily checklists reset.'),
          'info'
        );
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || t('Zurücksetzen fehlgeschlagen.', 'Reset failed'), 'error');
      }
    };
  });
}

export function renderChecklists(container, ctx) {
  draw(container, ctx);
  syncChecklistsState(ctx)
    .then(() => {
      if (container.querySelector('[data-checklists-root]')) {
        updateChecklistsLive(container, ctx);
      }
    })
    .catch(() => {});
}

export function updateChecklistsLive(container, ctx) {
  if (!container || !container.querySelector('[data-checklists-root]')) return;
  const ae = document.activeElement;
  const addForm = container.querySelector('[data-add-task-form]');
  if (addForm && ae && addForm.contains(ae)) return;

  const prevWinY = typeof window !== 'undefined' ? window.scrollY : 0;
  const prevTop = container.scrollTop || 0;
  draw(container, ctx);
  container.scrollTop = prevTop;
  if (typeof window !== 'undefined' && Math.abs(window.scrollY - prevWinY) > 1) {
    window.scrollTo({ top: prevWinY, behavior: 'instant' });
  }
}
