// Calm, Compact AetherLog v7.16 Overview Dashboard (Interactive User Card + Live Telemetry + Compact Bottom Shop/Odyle Limits)

import {
  LAYOUT_PRESETS,
  applyPresetToSettings,
  soulBindingTierInfo,
  renderClassIcon,
  renderSignalBars,
  formatCountdown,
  getPlayNcLang,
  escapeHtml
} from '../state.js';
import {
  mountArmory3dViewer,
  unmountArmory3dViewer
} from '../components/armory3dViewer.js';

let activeChecklistCharId = null;
let activeShopFilter = 'all'; // 'all' | 'open' | 'energy' | 'nightmare' | 'abyss' | 'shugo' | 'supply'
let showManualShopAdjust = false; // Pure Live Auto-Track by default (no +/- clutter!)
let shopDrawerCollapsed = false;
let shopAutoFetchPending = false;
let shopAutoRetryTimer = null;
const pendingShopItemIds = new Set();
const DASH_DEEP_CHAR_CACHE = new Map();
const DASH_DEEP_INFLIGHT = new Set();
let dashUserCardController = null;

function ensureDashboardCompactStyles() {
  if (typeof document === 'undefined' || document.getElementById('aetherlog-dashboard-v716-styles')) return;
  const style = document.createElement('style');
  style.id = 'aetherlog-dashboard-v716-styles';
  style.textContent = `
    /* AetherLog v7.16 — Home Dashboard User Card Hero & Ultra-Compact Bottom Shop/Odyle Limits */
    .dash-hero-grid {
      display: grid;
      grid-template-columns: minmax(300px, 385px) minmax(0, 1fr);
      gap: 0.9rem;
      align-items: stretch;
      margin-bottom: 0.95rem;
    }
    @media (max-width: 980px) {
      .dash-hero-grid {
        grid-template-columns: minmax(0, 1fr);
      }
    }
    .dash-usercard-host {
      min-width: 0;
    }
    .dash-usercard-host .armory-studio-stage {
      position: static !important;
      top: auto !important;
    }
    .dash-usercard-host .armory-studio-viewport {
      min-height: 318px;
    }
    .dash-usercard-host .armory-studio-center {
      min-height: 312px;
      padding: 28px 8px 18px;
    }
    .dash-hero-telemetry {
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      gap: 0.72rem;
      padding: 0.95rem 1.05rem;
    }
    .dash-kpi-row {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(135px, 1fr));
      gap: 0.55rem;
    }
    .dash-kpi-tile {
      padding: 0.62rem 0.78rem;
      border-radius: var(--radius-sm, 8px);
      background: rgba(9, 13, 22, 0.58);
      border: 1px solid var(--border-subtle);
      display: flex;
      flex-direction: column;
      gap: 0.16rem;
    }
    .dash-kpi-tile-label {
      font-size: 0.67rem;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      color: var(--text-muted);
      font-weight: 700;
    }
    .dash-kpi-tile-val {
      font-family: var(--font-mono, ui-monospace, monospace);
      font-size: 1.18rem;
      font-weight: 800;
      line-height: 1.15;
    }

    /* Compact Bottom Shop, Odyle Energy & Limits Overview */
    .dash-shop-bottom-section {
      margin-top: 0.9rem;
    }
    .dash-shop-summary-bar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
      flex-wrap: wrap;
      padding: 5px 8px;
      border-radius: var(--radius-sm, 8px);
      background: rgba(9, 13, 22, 0.5);
      border: 1px solid var(--border-subtle);
      margin-bottom: 0.45rem;
    }
    .dash-shop-filter-strip {
      display: flex;
      align-items: center;
      gap: 4px;
      flex-wrap: wrap;
      margin-bottom: 0.45rem;
    }
    .dash-shop-filter-strip .pill-btn {
      padding: 3px 8px;
      font-size: 0.71rem;
      min-height: 24px;
    }
    .dash-shop-cat-heading {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 6px;
      margin: 6px 0 4px;
      padding: 0 2px;
      font-size: 0.74rem;
    }
    .dash-shop-compact-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(232px, 1fr));
      gap: 6px;
    }
    .dash-shop-slim-row {
      display: flex;
      flex-direction: column;
      gap: 4px;
      padding: 6px 8px;
      border-radius: 7px;
      background: rgba(11, 16, 28, 0.72);
      border: 1px solid rgba(148, 163, 184, 0.16);
      transition: border-color 0.14s ease, background 0.14s ease;
    }
    .dash-shop-slim-row:hover {
      border-color: rgba(56, 189, 248, 0.36);
      background: rgba(15, 22, 38, 0.84);
    }
    .dash-shop-slim-row.is-done {
      border-color: rgba(34, 197, 94, 0.28);
      background: rgba(12, 30, 24, 0.48);
    }
    .dash-shop-slim-row.is-server {
      border-left: 2px solid rgba(245, 158, 11, 0.55);
    }
    .dash-shop-slim-top {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 5px;
    }
    .dash-shop-slim-name {
      font-weight: 700;
      font-size: 0.76rem;
      line-height: 1.2;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      min-width: 0;
      flex: 1;
    }
    .dash-shop-slim-bar {
      width: 100%;
      height: 3px;
      border-radius: 999px;
      background: rgba(148, 163, 184, 0.14);
      overflow: hidden;
    }
    .dash-shop-slim-foot {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 4px;
      font-size: 0.66rem;
      color: var(--text-muted);
    }
    .dash-shop-micro-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      min-width: 21px;
      height: 20px;
      padding: 0 5px;
      border-radius: 4px;
      border: 1px solid rgba(148, 163, 184, 0.28);
      background: rgba(20, 28, 44, 0.9);
      color: #e2e8f0;
      font-family: var(--font-mono, ui-monospace, monospace);
      font-size: 0.68rem;
      font-weight: 700;
      cursor: pointer;
    }
    .dash-shop-micro-btn:hover:not(:disabled) {
      border-color: rgba(56, 189, 248, 0.65);
      color: #ffffff;
    }
    .dash-shop-micro-btn:disabled {
      opacity: 0.4;
      cursor: not-allowed;
    }
    .dash-cdn-icon {
      width: 17px;
      height: 17px;
      border-radius: 4px;
      object-fit: contain;
      flex-shrink: 0;
      vertical-align: middle;
    }
    .dash-char-chip {
      display: inline-flex;
      align-items: center;
      border-radius: 999px;
      background: rgba(15, 23, 42, 0.72);
      border: 1px solid rgba(148, 163, 184, 0.24);
      overflow: hidden;
      transition: border-color 0.14s ease, background 0.14s ease;
    }
    .dash-char-chip.active {
      border-color: rgba(var(--accent-rgb, 129, 140, 248), 0.72);
      background: rgba(var(--accent-rgb, 129, 140, 248), 0.18);
    }
    .dash-char-chip-main {
      border: none;
      background: transparent;
      color: var(--text-primary);
      padding: 3px 7px 3px 8px;
      font-size: 0.73rem;
      font-weight: 600;
      display: inline-flex;
      align-items: center;
      gap: 5px;
      cursor: pointer;
    }
    .dash-char-chip-main:hover {
      color: #fff;
    }
    .dash-char-remove-btn {
      border: none;
      border-left: 1px solid rgba(148, 163, 184, 0.16);
      background: transparent;
      color: var(--text-muted, #94a3b8);
      padding: 3px 7px 3px 6px;
      font-size: 0.66rem;
      line-height: 1;
      cursor: pointer;
      transition: background 0.14s ease, color 0.14s ease;
    }
    .dash-char-remove-btn:hover {
      background: rgba(239, 68, 68, 0.22);
      color: #fca5a5;
    }
  `;
  document.head.appendChild(style);
}

// Strictly exclude Amulet / Offenbarungsamulett, Belt / Gürtel, Rune 1 & Rune 2 from Dashboard Soul Binding Rate badge
function isExcludedFromSoulBindingDash(piece) {
  if (!piece) return false;
  const pos = Number(piece.slotPos || 0);
  if (pos === 17 || pos === 22 || pos === 23 || pos === 24) return true;
  const slot = String(piece.slot || piece.slotName || '').trim().toLowerCase();
  const name = String(piece.itemName || piece.name || '').trim().toLowerCase();
  return /(amulet|amulett|offenbarungsamulett|belt|gürtel|guertel|waist|rune\s*1|rune\s*2|rune1|rune2|clash\s*rune|kampfrune)/i.test(slot)
    || /(offenbarungsamulett|amulett|\bamulet\b|gürtel|guertel|\bbelt\b|clash\s*rune|kampfrune|\brune\s*[12]\b)/i.test(name);
}

function computeFilteredDashSbScore(sbObj) {
  if (!sbObj) return null;
  const pieces = Array.isArray(sbObj.pieces) ? sbObj.pieces : [];
  const eligible = pieces.filter((p) => !isExcludedFromSoulBindingDash(p));
  if (eligible.length === 0) return Number(sbObj.overallScore || 0);
  const sum = eligible.reduce((acc, p) => acc + (Number(p.score) || 0), 0);
  return Math.round(sum / eligible.length);
}

const LEGACY_PLACEHOLDER_BUILD_NAMES = new Set([
  'aether storm sanctuary burn',
  'shatterburst reshanta roamer',
  'celestial ward sanctuary heal'
]);

function isTransientShopError(err) {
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

function resolveAuthoritativeClassName(charObj, ctx) {
  const me = ctx?.state?.myCharacter;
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

const PLAYNC_CDN_BASE = 'https://assets.playnccdn.com/static-aion2-gamedata/resources/';

function sanitizePlayNcIconUrl(rawUrl) {
  const s = String(rawUrl || '').trim();
  if (!s) return '';
  if (/fizz-download\.playnccdn\.com/i.test(s)) return '';
  if (s.startsWith('http://') || s.startsWith('https://')) {
    return s.replace('/resources/Item/ETC/', '/resources/');
  }
  const clean = s.replace(/^\/+/, '').replace(/^Item\/ETC\//i, '');
  return `${PLAYNC_CDN_BASE}${clean.endsWith('.png') ? clean : `${clean}.png`}`;
}

function renderDashCdnIcon(iconUrl, alt = '', size = 16) {
  const safe = sanitizePlayNcIconUrl(iconUrl);
  if (!safe) return '';
  return `<img src="${escapeHtml(safe)}" alt="${escapeHtml(alt)}" width="${size}" height="${size}" class="dash-cdn-icon" style="width:${size}px;height:${size}px;" loading="lazy" referrerpolicy="no-referrer" onerror="this.style.display='none'" />`;
}

const SHOP_CATEGORIES = [
  { id: 'energy', iconUrl: `${PLAYNC_CDN_BASE}Icon_Item_Odenergy_A_001.png`, labelDe: 'Odyle / Odella-Energie & Crafting', labelEn: 'Odyle / Odella Energy & Crafting', shortDe: 'Odyle / Crafting', shortEn: 'Odyle / Crafting', color: '#38bdf8' },
  { id: 'nightmare', iconUrl: `${PLAYNC_CDN_BASE}Icon_Ticket_Entrance_BossChallenge_001.png`, labelDe: 'Nightmare Shop', labelEn: 'Nightmare Shop', shortDe: 'Nightmare', shortEn: 'Nightmare', color: '#a78bfa' },
  { id: 'abyss', iconUrl: `${PLAYNC_CDN_BASE}Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_001.png`, labelDe: 'Abyss Trade Shop', labelEn: 'Abyss Trade Shop', shortDe: 'Abyss', shortEn: 'Abyss', color: '#f97316' },
  { id: 'shugo', iconUrl: `${PLAYNC_CDN_BASE}Icon_Currency_Treasure_Key_Legend_004.png`, labelDe: 'Shugo Festival & Schlüssel', labelEn: 'Shugo Festival & Keys', shortDe: 'Shugo', shortEn: 'Shugo', color: '#fbbf24' },
  { id: 'supply', iconUrl: `${PLAYNC_CDN_BASE}Icon_Item_QuestScroll_A_001.png`, labelDe: 'Befehle, Versorgung & Legion', labelEn: 'Commands, Supply & Legion', shortDe: 'Versorgung', shortEn: 'Supply', color: '#34d399' }
];

// Exact 1:1 verified PlayNC CDN icons matching ShopTrackerService.cs & #256
const SHOP_ITEM_ICON_MAP = {
  'shop-energy-morph-char': `${PLAYNC_CDN_BASE}Icon_Recipe_Conversion_001.png`,
  'shop-energy-morph-server': `${PLAYNC_CDN_BASE}Icon_Item_Gather_Od_A_u_001.png`,
  'shop-energy-wind-breeze': `${PLAYNC_CDN_BASE}Icon_Item_Odenergy_A_001.png`,
  'shop-energy-daily-cap': `${PLAYNC_CDN_BASE}Icon_Item_Odenergy_A_001.png`,
  'shop-nightmare-stigma': `${PLAYNC_CDN_BASE}Icon_StigmaShard.png`,
  'shop-nightmare-daevanion': `${PLAYNC_CDN_BASE}Icon_Item_Usable_Potion_Skillpoint_007.png`,
  'shop-nightmare-soul-codex': `${PLAYNC_CDN_BASE}Icon_Item_Currency_Soulbind_Retry_A_001.png`,
  'shop-nightmare-attempts': `${PLAYNC_CDN_BASE}Icon_Ticket_Entrance_BossChallenge_001.png`,
  'shop-abyss-stigma': `${PLAYNC_CDN_BASE}Icon_StigmaShard.png`,
  'shop-abyss-potential': `${PLAYNC_CDN_BASE}Icon_Item_Usable_Enchant_Surpass_A_004.png`,
  'shop-abyss-manastones': `${PLAYNC_CDN_BASE}Icon_Item_Usable_Enchant_MagicStone_Abyss_A_r_001.png`,
  'shop-abyss-soulstones': `${PLAYNC_CDN_BASE}Icon_Item_Usable_Enchant_SoulStone_Abyss_A_r_001.png`,
  'shop-shugo-stigma': `${PLAYNC_CDN_BASE}Icon_StigmaShard.png`,
  'shop-shugo-soul-crystals': `${PLAYNC_CDN_BASE}Icon_Item_Soulcrystal_All.png`,
  'shop-shugo-keys': `${PLAYNC_CDN_BASE}Icon_Currency_Treasure_Key_Legend_004.png`,
  'shop-shugo-dim-keys': `${PLAYNC_CDN_BASE}Icon_Currency_Treasure_Key_Legend_002.png`,
  'shop-supply-command-scrolls': `${PLAYNC_CDN_BASE}Icon_Item_QuestScroll_A_001.png`,
  'shop-supply-duty-missions': `${PLAYNC_CDN_BASE}Icon_Item_QuestScroll_Christmas_Event_A_c_001.png`,
  'shop-supply-requests': `${PLAYNC_CDN_BASE}Icon_Currency_Box_AchievementGroup_step_4.png`
};

// Exact 1:1 verified PlayNC CDN icons matching checklists.js & TimerChecklistService.cs
const CHECKLIST_TASK_ICON_MAP = {
  'tsk-daily-odyle': `${PLAYNC_CDN_BASE}Icon_Item_Odenergy_A_001.png`,
  'tsk-daily-nightmare': `${PLAYNC_CDN_BASE}Icon_Ticket_Entrance_BossChallenge_001.png`,
  'tsk-weekly-unknown-fissure': `${PLAYNC_CDN_BASE}Icon_Ticket_Entrance_DailyDungeon_001.png`,
  'tsk-weekly-ascension': `${PLAYNC_CDN_BASE}Icon_Ticket_Entrance_Awaken_001.png`,
  'tsk-daily-shugo': `${PLAYNC_CDN_BASE}Icon_Currency_Treasure_Key_Legend_004.png`,
  'tsk-daily-dim-key': `${PLAYNC_CDN_BASE}Icon_Currency_Treasure_Key_Legend_002.png`,
  'tsk-daily-duty': `${PLAYNC_CDN_BASE}Icon_Item_QuestScroll_A_001.png`,
  'tsk-daily-supply': `${PLAYNC_CDN_BASE}Icon_Currency_Box_AchievementGroup_step_4.png`,
  'tsk-daily-expedition': `${PLAYNC_CDN_BASE}Icon_Add_Ticket_Dungeon_002.png`,
  'tsk-daily-transcendence': `${PLAYNC_CDN_BASE}Icon_Add_Ticket_Dungeon_001.png`,
  'tsk-daily-daevapass': `${PLAYNC_CDN_BASE}icon_battlepass.png`,
  'tsk-weekly-ludra': `${PLAYNC_CDN_BASE}Icon_Add_Ticket_Dungeon_002.png`,
  'tsk-weekly-siege': `${PLAYNC_CDN_BASE}Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_001.png`,
  'tsk-weekly-corridor-root': `${PLAYNC_CDN_BASE}Icon_Item_Currency_AbyssTicket_A_c_002.png`,
  'tsk-weekly-corridor-sulfur': `${PLAYNC_CDN_BASE}Icon_Item_Currency_AbyssTicket_A_c_003.png`,
  'tsk-weekly-corridor-siel': `${PLAYNC_CDN_BASE}Icon_Item_Currency_AbyssTicekt_A_c_001.png`,
  'tsk-weekly-corridor-heart': `${PLAYNC_CDN_BASE}Icon_Item_Currency_AbyssTicket_A_c_004.png`
};

function resolveShopItemIconUrl(item, catMeta) {
  const fromBackend = sanitizePlayNcIconUrl(item?.iconUrl);
  if (fromBackend) return fromBackend;
  const fromMap = SHOP_ITEM_ICON_MAP[String(item?.id || '').toLowerCase()];
  if (fromMap) return fromMap;
  return catMeta?.iconUrl || `${PLAYNC_CDN_BASE}Icon_Currency_Box_Normal_Legend_01.png`;
}

function resolveChecklistTaskIconUrl(tk) {
  const id = String(tk?.id || '').toLowerCase();
  if (CHECKLIST_TASK_ICON_MAP[id]) return CHECKLIST_TASK_ICON_MAP[id];
  const fromBackend = sanitizePlayNcIconUrl(tk?.iconUrl);
  if (fromBackend) return fromBackend;
  const title = String(tk?.title || '').toLowerCase();
  if (title.includes('odyle') || title.includes('odella')) return `${PLAYNC_CDN_BASE}Icon_Item_Odenergy_A_001.png`;
  if (title.includes('nightmare') || title.includes('albtraum')) return `${PLAYNC_CDN_BASE}Icon_Ticket_Entrance_BossChallenge_001.png`;
  if (title.includes('fissure') || title.includes('riss')) return `${PLAYNC_CDN_BASE}Icon_Ticket_Entrance_DailyDungeon_001.png`;
  if (title.includes('ascension') || title.includes('aszensus')) return `${PLAYNC_CDN_BASE}Icon_Ticket_Entrance_Awaken_001.png`;
  if (title.includes('shugo')) return `${PLAYNC_CDN_BASE}Icon_Currency_Treasure_Key_Legend_004.png`;
  if (title.includes('dimensional') || title.includes('invasion')) return `${PLAYNC_CDN_BASE}Icon_Currency_Treasure_Key_Legend_002.png`;
  if (title.includes('hidden cube') || title.includes('kubus')) return `${PLAYNC_CDN_BASE}Icon_Item_Currency_Treasure_Key_A_s_001.png`;
  if (title.includes('abyss') || title.includes('siege') || title.includes('reshanta')) return `${PLAYNC_CDN_BASE}Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_001.png`;
  if (title.includes('daeva pass')) return `${PLAYNC_CDN_BASE}icon_battlepass.png`;
  if (title.includes('supply') || title.includes('versorgung')) return `${PLAYNC_CDN_BASE}Icon_Currency_Box_AchievementGroup_step_4.png`;
  return `${PLAYNC_CDN_BASE}Icon_Item_QuestScroll_A_001.png`;
}

function computeNextDailyResetMs(nowMs = Date.now()) {
  const d = new Date(nowMs);
  let target = Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate(), 7, 0, 0, 0);
  if (target <= nowMs) target += 86_400_000;
  return target;
}

function computeNextWeeklyResetMs(nowMs = Date.now()) {
  const d = new Date(nowMs);
  const todayAt7 = Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate(), 7, 0, 0, 0);
  const dow = d.getUTCDay(); // 0=Sun .. 3=Wed .. 6=Sat
  let deltaDays = (3 - dow + 7) % 7;
  if (deltaDays === 0 && todayAt7 <= nowMs) deltaDays = 7;
  return todayAt7 + deltaDays * 86_400_000;
}

function resolveResetSeconds(isoStr, fallbackMs, nowMs = Date.now()) {
  if (isoStr) {
    const parsed = Date.parse(isoStr);
    if (Number.isFinite(parsed) && parsed > nowMs) {
      return Math.max(0, Math.ceil((parsed - nowMs) / 1000));
    }
  }
  return Math.max(0, Math.ceil((fallbackMs - nowMs) / 1000));
}

function normalizeShopCategory(rawCat) {
  const c = String(rawCat || '').trim().toLowerCase();
  if (c === 'energy' || c.includes('odyle') || c.includes('odella') || c.includes('craft')) return 'energy';
  if (c === 'nightmare' || c.includes('night')) return 'nightmare';
  if (c === 'abyss') return 'abyss';
  if (c === 'shugo' || c.includes('key') || c.includes('schl')) return 'shugo';
  return 'supply';
}

function normalizeShopTracker(raw, ctx) {
  const rawList = Array.isArray(raw?.items)
    ? raw.items
    : Array.isArray(raw?.entries)
      ? raw.entries
      : Array.isArray(raw)
        ? raw
        : [];

  const items = rawList.map((it) => {
    const max = Math.max(1, Number(it?.maxCount ?? it?.limit ?? it?.max ?? 1) || 1);
    const current = Math.max(0, Math.min(max, Number(it?.currentCount ?? it?.count ?? it?.purchased ?? it?.used ?? 0) || 0));
    const remaining = it?.remaining !== undefined && Number.isFinite(Number(it.remaining))
      ? Math.max(0, Number(it.remaining))
      : Math.max(0, max - current);
    const completed = Boolean(it?.completed ?? it?.isDone ?? (current >= max));
    const scopeRaw = String(it?.scope || 'character').toLowerCase();
    const scope = (scopeRaw.includes('server') || scopeRaw.includes('account') || scopeRaw.includes('shared'))
      ? 'server'
      : 'character';
    const cadenceRaw = String(it?.cadence || 'weekly').toLowerCase();
    const cadence = cadenceRaw.includes('daily') ? 'daily' : 'weekly';

    return {
      id: String(it?.id || it?.itemId || ''),
      name: String(it?.name || it?.title || it?.id || ''),
      category: normalizeShopCategory(it?.category),
      shopName: String(it?.shopName || it?.shop || it?.source || ''),
      currency: String(it?.currency || it?.cost || ''),
      scope,
      cadence,
      current,
      max,
      remaining,
      completed,
      notes: String(it?.notes || it?.note || it?.description || ''),
      iconUrl: String(it?.iconUrl || ''),
      isCustom: Boolean(it?.isCustom || it?.custom),
      autoTracked: Boolean(it?.autoTracked),
      lastAutoTrackedUtc: String(it?.lastAutoTrackedUtc || ''),
      autoTrackSource: String(it?.autoTrackSource || '')
    };
  }).filter(it => it.id);

  const me = ctx?.state?.myCharacter;
  const totalCount = items.length;
  const doneCount = items.filter(it => it.completed).length;
  const openCount = Math.max(0, totalCount - doneCount);
  const autoItems = items.filter(it => it.autoTracked);
  const liveTrackedCount = Number.isFinite(Number(raw?.liveTrackedCount))
    ? Number(raw.liveTrackedCount)
    : autoItems.length;
  let lastLiveSyncUtc = String(raw?.lastLiveSyncUtc || raw?.lastAutoTrackedUtc || '').trim();
  if (!lastLiveSyncUtc) {
    let bestMs = 0;
    for (const it of autoItems) {
      const ms = Date.parse(it.lastAutoTrackedUtc || '');
      if (Number.isFinite(ms) && ms > bestMs) {
        bestMs = ms;
        lastLiveSyncUtc = it.lastAutoTrackedUtc;
      }
    }
  }

  return {
    characterId: String(raw?.characterId || me?.profile?.id || me?.id || me?.name || '').trim(),
    characterName: String(raw?.characterName || me?.name || ctx.t('Aktiver Charakter', 'Active Character')).trim(),
    serverName: normalizeServerName(raw?.serverName || me?.serverName || me?.profile?.server || ctx?.state?.settings?.defaultServer || ''),
    nextDailyResetUtc: raw?.nextDailyResetUtc || raw?.dailyResetUtc || null,
    nextWeeklyResetUtc: raw?.nextWeeklyResetUtc || raw?.weeklyResetUtc || null,
    items,
    totalCount,
    doneCount,
    openCount,
    liveTrackedCount,
    lastLiveSyncUtc
  };
}

function formatLiveSyncTime(isoStr, ctx) {
  if (!isoStr) return '';
  const ms = Date.parse(isoStr);
  if (!Number.isFinite(ms)) return '';
  try {
    return new Date(ms).toLocaleTimeString(ctx?.state?.settings?.language === 'en' ? 'en-US' : 'de-DE', {
      hour: '2-digit',
      minute: '2-digit'
    });
  } catch {
    return '';
  }
}

function renderShopLiveStatusPill(ctx) {
  const raw = ctx?.state?.shopTracker;
  const data = raw ? normalizeShopTracker(raw, ctx) : null;
  const liveCount = data ? data.liveTrackedCount : 0;
  const syncTime = data ? formatLiveSyncTime(data.lastLiveSyncUtc, ctx) : '';
  const npcapLive = Boolean(ctx?.state?.combat?.mode === 'npcap' && ctx?.state?.combat?.active);
  const hasLive = liveCount > 0 || npcapLive;
  const tooltip = ctx.t(
    'Erkennt Käufe, Odyle-Crafting, Dungeon-Clears, Abyss & Arena 1:1 live über Npcap',
    'Auto-detects shop buys, Odyle crafting, dungeon clears, Abyss & Arena 1:1 live via Npcap'
  );
  const countLabel = liveCount > 0
    ? ` · ${liveCount} ${ctx.t('erfasst', 'tracked')}`
    : '';
  const timeLabel = syncTime ? ` · ${syncTime}` : '';

  return `
    <span class="live-npcap-sync-pill ${hasLive ? '' : 'is-idle'}" title="${escapeHtml(tooltip)}">
      <span class="dot ${hasLive ? 'dot-online live-pulse' : 'dot-online'}" style="width:6px;height:6px;"></span>
      <span>📡 ${ctx.t('Live Npcap Sync', 'Live Npcap Sync')}<span class="mono">${escapeHtml(countLabel)}${escapeHtml(timeLabel)}</span></span>
    </span>
  `;
}

function normalizeServerName(name) {
  return String(name || '').replace(/tahavatha/gi, 'Tahabata');
}

function getOrderedWidgets(settings) {
  const list = Array.isArray(settings?.dashboardWidgets) ? settings.dashboardWidgets : [];
  return [...list].sort((a, b) => (a.order ?? 0) - (b.order ?? 0));
}

function widgetTitle(w, ctx) {
  const map = {
    'shop-tracker': ctx.t('Shop-, Odyle-Energie & Limit-Übersicht', 'Shop, Odyle Energy & Limits Overview'),
    'dps-live': ctx.t('Live DPS', 'Live DPS'),
    'timers-next': ctx.t('Favoriten & Nächste Timer', 'Favorite & Next Timers'),
    'armory-pinned': ctx.t('Account-Charaktere', 'Account Characters'),
    'checklists-quick': ctx.t('Checkliste (Aktiver Char)', 'Checklist (Active Char)'),
    'server-status': ctx.t('Server & Live-Ping', 'Servers & Live Ping'),
    'builds-quick': ctx.t('Soul Binding & Pre-Builder', 'Soul Binding & Pre-Builder')
  };
  return map[w.id] || w.title || w.id;
}

function renderActiveCharacterCard(ctx) {
  const me = ctx.state.myCharacter;
  const p = me?.profile;
  const detected = Boolean(me?.detected && me?.name);
  const clsName = p?.className || me?.className || '';
  const col = ctx.classColor(clsName || 'Gladiator');

  if (!detected) {
    return `
      <section class="hero-profile-banner">
        <div class="flex-between flex-wrap" style="gap:0.75rem;">
          <div>
            <div style="font-weight:700; font-size:0.92rem;">
              ✨ ${ctx.t('Charakter verbinden', 'Connect Character')}
            </div>
            <div class="muted" style="font-size:0.76rem;">
              ${ctx.t(
                'Wird in Aion 2 automatisch erkannt — oder jetzt direkt per Charakternamen verknüpfen:',
                'Auto-detected in Aion 2 — or link directly by character name:'
              )}
            </div>
          </div>
          <form data-action="quick-bind-me" class="flex gap-sm flex-wrap">
            <input class="input" name="charName" placeholder="${ctx.t('Charaktername…', 'Character name…')}" style="width:180px; padding:0.32rem 0.6rem;" />
            <button type="submit" class="btn btn-sm btn-primary">${ctx.t('Live verbinden', 'Link Live')}</button>
          </form>
        </div>
      </section>
    `;
  }

  const cp = me.combatPower || p?.combatPower || 0;
  const ilvl = p?.itemLevel || 0;
  const legion = p?.legion || '';
  const srv = normalizeServerName(me.serverName || p?.server || '');
  const reg = String(me.region || p?.region || 'eu').toUpperCase();
  const faction = p?.faction || p?.race || '';
  const sbPve = p?.resonancePve;
  const filteredSbScore = sbPve ? computeFilteredDashSbScore(sbPve) : null;
  const sbTier = filteredSbScore !== null ? soulBindingTierInfo(filteredSbScore) : null;
  const roster = Array.isArray(ctx.state.roster) ? ctx.state.roster : [];
  const activeLower = String(me.name || '').trim().toLowerCase();

  // Unified Home Hero: Embedded Interactive User Card (Name & Class shown ONCE on User Card!) + Single KPI Telemetry Panel (CP shown ONCE!)
  return `
    <section class="dash-hero-grid" data-dash-active-char="${escapeHtml(p?.id || me.name)}">
      <div class="dash-usercard-host" data-dash-usercard-host></div>

      <div class="card dash-hero-telemetry" style="border-top:2px solid ${col};">
        <div>
          <div class="flex-between flex-wrap" style="gap:0.5rem; margin-bottom:0.65rem;">
            <div class="flex gap-sm flex-wrap" style="align-items:center;">
              <span class="badge" style="color:${me.armorySynced ? '#4ade80' : '#7dd3fc'}; border-color:${me.armorySynced ? 'rgba(34,197,94,0.42)' : 'rgba(56,189,248,0.4)'}; background:${me.armorySynced ? 'rgba(34,197,94,0.12)' : 'rgba(56,189,248,0.12)'};">
                ${me.armorySynced ? ctx.t('🟢 PlayNC Live Sync', '🟢 PlayNC Live Sync') : ctx.t('✨ In-Game erkannt', '✨ Detected In-Game')}
              </span>
              ${srv ? `<span class="pill">🌐 ${escapeHtml(reg)} · ${escapeHtml(srv)}</span>` : ''}
              ${faction ? `<span class="badge ${String(faction).toLowerCase().includes('asmo') ? 'badge-asmodian' : 'badge-elyos'}">${escapeHtml(faction)}</span>` : ''}
              ${legion ? `<button type="button" class="legion-badge-btn is-compact" data-action="open-my-legion" title="${ctx.t('Legions-Roster öffnen', 'Open Legion Roster')}"><span class="legion-badge-sword">⚔</span><span>${escapeHtml(legion)}</span><span class="legion-badge-arrow">↗</span></button>` : ''}
            </div>
            <div class="flex gap-sm" style="align-items:center;">
              <button type="button" class="btn btn-xs" data-action="refresh-me" title="${ctx.t('Live von PlayNC aktualisieren', 'Refresh live from PlayNC')}">↻ ${ctx.t('Aktualisieren', 'Refresh')}</button>
              <button type="button" class="btn btn-xs btn-primary" data-action="inspect-me">${ctx.t('Armory →', 'Armory →')}</button>
              <button type="button" class="btn btn-xs btn-ghost" data-action="goto-prebuilder" style="border:1px solid var(--border-subtle);">✦ ${ctx.t('Pre-Builder', 'Pre-Builder')}</button>
            </div>
          </div>

          <div class="dash-kpi-row">
            <div class="dash-kpi-tile" style="border-color:rgba(var(--accent-rgb),0.4);">
              <span class="dash-kpi-tile-label">${ctx.t('Combat Power', 'Combat Power')}</span>
              <span class="dash-kpi-tile-val" style="color:var(--accent);">${ctx.formatNumber(cp)}</span>
            </div>
            ${ilvl > 0 ? `
              <div class="dash-kpi-tile">
                <span class="dash-kpi-tile-label">${ctx.t('Item Level', 'Item Level')}</span>
                <span class="dash-kpi-tile-val" style="color:#fbbf24;">${ctx.formatNumber(ilvl)}</span>
              </div>
            ` : ''}
            ${sbTier !== null ? `
              <div class="dash-kpi-tile" style="border-color:${sbTier.border}; background:${sbTier.bg};">
                <span class="dash-kpi-tile-label">${ctx.t('Soul Binding Rate', 'Soul Binding Rate')}</span>
                <span class="dash-kpi-tile-val" style="color:${sbTier.textColor};">${filteredSbScore}% <span style="font-size:0.62em;font-weight:700;">${escapeHtml(sbTier.label)}</span></span>
              </div>
            ` : ''}
          </div>
        </div>

        ${roster.length > 0 ? `
          <div style="padding-top:0.55rem; border-top:1px solid var(--border-subtle);">
            <div class="muted" style="font-size:0.68rem; text-transform:uppercase; letter-spacing:0.05em; font-weight:700; margin-bottom:0.35rem;">
              ${roster.length > 1 ? ctx.t('Aktiven Charakter wechseln', 'Switch Active Character') : ctx.t('Meine Account-Charaktere', 'My Account Characters')}
            </div>
            <div class="flex gap-sm flex-wrap" style="gap:0.35rem;">
              ${roster.slice(0, 6).map((ch) => {
                const isCur = String(ch.name || '').trim().toLowerCase() === activeLower;
                const cCls = resolveAuthoritativeClassName(ch, ctx);
                return `
                  <span class="dash-char-chip ${isCur ? 'active' : ''}">
                    <button type="button"
                      class="dash-char-chip-main"
                      data-action="dash-switch-char"
                      data-char-name="${escapeHtml(ch.name)}"
                      data-char-id="${escapeHtml(ch.id || '')}"
                      data-server-id="${escapeHtml(ch.serverId || '')}"
                      data-region="${escapeHtml(ch.region || '')}">
                      ${renderClassIcon(cCls || 'Gladiator', 14)}
                      <span>${escapeHtml(ch.name)}</span>
                    </button>
                    <button type="button"
                      class="dash-char-remove-btn"
                      data-action="dash-remove-char"
                      data-char-name="${escapeHtml(ch.name)}"
                      data-char-id="${escapeHtml(ch.id || '')}"
                      title="${escapeHtml(ctx.t(`${ch.name} aus Account-Charakteren entfernen`, `Remove ${ch.name} from My Account Characters`))}">✕</button>
                  </span>`;
              }).join('')}
            </div>
          </div>
        ` : `
          <div class="muted" style="font-size:0.72rem; padding-top:0.45rem; border-top:1px solid var(--border-subtle);">
            ✦ ${ctx.t('Klicke einen Ausrüstungs-Slot auf deiner User Card, um direkt in die Armory zu springen.', 'Click any equipment slot on your User Card to jump straight into the Armory.')}
          </div>
        `}
      </div>
    </section>
  `;
}

function mountDashboardUserCard(container, ctx) {
  const hostEl = container?.querySelector('[data-dash-usercard-host]');
  if (!hostEl) {
    if (dashUserCardController) {
      try { dashUserCardController.destroy(); } catch {}
      dashUserCardController = null;
    }
    return;
  }

  const me = ctx.state.myCharacter;
  if (!me?.detected || !me?.name) return;

  const p = me.profile || {};
  const lang = getPlayNcLang();
  const charKey = `${p.id || me.name}|${lang}`;
  const cachedDeep = DASH_DEEP_CHAR_CACHE.get(charKey);
  const src = cachedDeep || p;

  const charDetail = {
    ...src,
    id: src.id || p.id || me.id || me.name,
    name: src.name || p.name || me.name,
    className: src.className || p.className || me.className || 'Gladiator',
    level: Number(src.level || p.level || 45),
    faction: src.faction || src.race || p.faction || p.race || '',
    combatPower: Number(src.combatPower || me.combatPower || p.combatPower || 0),
    itemLevel: Number(src.itemLevel || p.itemLevel || 0),
    profileImageUrl: src.profileImageUrl || p.profileImageUrl || '',
    equipment: Array.isArray(src.equipment) ? src.equipment : [],
    skins: Array.isArray(src.skins) ? src.skins : [],
    petWing: src.petWing || p.petWing || null
  };

  try { unmountArmory3dViewer(hostEl); } catch {}
  dashUserCardController = mountArmory3dViewer(hostEl, charDetail, {
    t: ctx.t,
    classColor: ctx.classColor(charDetail.className),
    fmtNum: (n) => ctx.formatNumber(n),
    compact: true,
    onSelectEquipment: () => {
      if (charDetail.id) {
        ctx.navigate('armory', {
          characterId: charDetail.id,
          serverId: me.serverId || p.serverId || '',
          region: me.region || p.region || undefined
        });
      } else {
        ctx.navigate('armory');
      }
    },
    onOpenWeaponTooltip: () => {
      ctx.navigate('armory', {
        characterId: charDetail.id || undefined,
        serverId: me.serverId || p.serverId || '',
        region: me.region || p.region || undefined
      });
    }
  });

  // If the profile doesn't yet have equipment loaded for the paperdoll, hydrate once silently in background
  if (p.id && charDetail.equipment.length === 0 && !DASH_DEEP_INFLIGHT.has(charKey) && typeof ctx.api?.getCharacter === 'function') {
    DASH_DEEP_INFLIGHT.add(charKey);
    ctx.api.getCharacter({
      id: String(p.id),
      name: String(me.name || p.name || ''),
      region: String(me.region || p.region || 'eu').toLowerCase(),
      serverId: String(me.serverId || p.serverId || ''),
      live: true,
      deep: true,
      lang
    })
      .then((res) => {
        if (res?.character) {
          DASH_DEEP_CHAR_CACHE.set(charKey, res.character);
          if (ctx.state?.myCharacter?.profile?.id === res.character.id) {
            ctx.state.myCharacter.profile = res.character;
          }
          if (ctx.state.activeView === 'dashboard' && hostEl.isConnected) {
            mountDashboardUserCard(container, ctx);
          }
        }
      })
      .catch(() => {})
      .finally(() => {
        DASH_DEEP_INFLIGHT.delete(charKey);
      });
  }
}

function renderDpsWidgetBody(snap, ctx) {
  const active = Boolean(snap?.active);
  const mode = snap?.mode || 'idle';
  const combatants = Array.isArray(snap?.combatants) ? snap.combatants : [];
  const top = combatants.slice(0, 4);
  const topDps = Math.max(1, ...top.map(c => Number(c.dps) || 0));

  const modeBadge = mode === 'npcap' && active
    ? `<span class="badge badge-live"><span class="dot dot-online live-pulse"></span>LIVE</span>`
    : mode === 'simulator' && active
      ? `<span class="badge badge-sim"><span class="dot dot-busy live-pulse"></span>SIM</span>`
      : `<span class="badge badge-idle">${ctx.t('Bereit', 'Idle')}</span>`;

  const rawEnc = snap?.encounterName || '';
  const displayEnc = !rawEnc || /^(bereit|ready)$/i.test(rawEnc.trim()) ? ctx.t('Bereit', 'Ready') : rawEnc;

  const barsHtml = top.length > 0
    ? top.map((c, i) => {
        const col = ctx.classColor(c.className);
        const pct = Math.min(100, Math.max(5, ((Number(c.dps) || 0) / topDps) * 100));
        return `
          <div class="dps-row ${c.isSelf ? 'is-self' : ''}" data-action="goto-dps">
            <div class="dps-bar-fill" style="width:${pct}%; background: linear-gradient(90deg, ${col}, transparent);"></div>
            <div class="dps-row-content">
              <div class="flex gap-sm" style="min-width:0;">
                <span class="mono muted" style="font-size:0.72rem; width:16px;">#${i + 1}</span>
                ${renderClassIcon(c.className, 18)}
                <strong style="overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">${escapeHtml(c.name)}</strong>
              </div>
              <div class="flex gap-sm mono" style="font-size:0.76rem;">
                <strong>${ctx.formatNumber(c.dps)}</strong>
                <span class="muted" style="font-size:0.7rem;">${(Number(c.damageSharePercent) || 0).toFixed(1)}%</span>
              </div>
            </div>
          </div>
        `;
      }).join('')
    : `<div class="empty-state" style="padding:1rem;">
        ${ctx.t('Kein aktiver Kampf. Startet automatisch in Aion 2 oder per Sim.', 'No active fight. Starts automatically in Aion 2 or via Sim.')}
      </div>`;

  return `
    <div class="flex-between flex-wrap" style="margin-bottom:0.45rem;">
      <div class="flex gap-sm" style="min-width:0;">
        ${modeBadge}
        <strong style="font-size:0.82rem; overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">${escapeHtml(displayEnc)}</strong>
      </div>
      <div class="flex gap-sm mono muted" style="font-size:0.74rem;">
        <span>${ctx.formatDuration(snap?.durationSeconds || 0)}</span>
        <span>·</span>
        <strong style="color:var(--text-primary);">${ctx.formatNumber(snap?.partyDps || 0)} DPS</strong>
      </div>
    </div>
    ${active ? `
      <div class="progress-bar" style="height:4px; margin-bottom:0.55rem;">
        <div class="progress-fill" style="width:${Math.max(0, Math.min(100, Number(snap?.bossHpPercent ?? 100)))}%; background:linear-gradient(90deg,#ef4444,#f59e0b);"></div>
      </div>
    ` : ''}
    <div class="stack" style="gap:0.32rem;">
      ${barsHtml}
    </div>
  `;
}

function renderTimersWidgetBody(ctx) {
  const timers = Array.isArray(ctx.state.timers) ? ctx.state.timers : [];
  if (timers.length === 0) {
    return `<div class="empty-state" style="padding:1rem;">${ctx.t('Keine Timer vorhanden.', 'No timers configured.')}</div>`;
  }

  const now = new Date();
  const favs = timers.filter(tm => tm.favorite);
  const pool = favs.length > 0 ? favs : timers;

  const top4 = pool
    .map(tm => ({ tm, occ: ctx.computeNextOccurrence(tm, now) }))
    .sort((a, b) => {
      if (a.occ.isActive !== b.occ.isActive) return a.occ.isActive ? -1 : 1;
      return a.occ.secondsRemaining - b.occ.secondsRemaining;
    })
    .slice(0, 4);

  return `
    <div class="stack" style="gap:0.4rem;">
      ${top4.map(({ tm, occ }) => `
        <div class="panel" style="padding:0.46rem 0.65rem;" data-dash-timer-id="${escapeHtml(tm.id)}">
          <div class="flex-between" style="margin-bottom:0.25rem;">
            <div class="flex gap-sm" style="min-width:0;">
              <span class="dot ${occ.isActive ? 'live-pulse' : ''}" style="background:${escapeHtml(tm.color || '#818cf8')};"></span>
              <div style="min-width:0;">
                <div style="font-weight:600; font-size:0.82rem; overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">
                  ${tm.favorite ? '<span style="color:#fbbf24; margin-right:3px;">★</span>' : ''}${escapeHtml(tm.name)}
                </div>
                <div class="muted" style="font-size:0.69rem;">
                  ${tm.spawnSource === 'live-server' ? `<span style="color:#4ade80;font-weight:700;">● Live${tm.serverName ? ` · ${escapeHtml(tm.serverName)}` : ''}</span> · ` : ''}${escapeHtml(tm.zone || tm.category)}
                </div>
              </div>
            </div>
            <div style="text-align:right; flex-shrink:0;">
              <div class="mono" data-dash-timer-cd style="font-weight:700; font-size:0.82rem; color:${occ.isActive ? '#4ade80' : 'var(--text-primary)'};">
                ${occ.isActive ? `LIVE · ${occ.formattedCountdown}` : occ.formattedCountdown}
              </div>
              <div class="muted mono" style="font-size:0.66rem;">${occ.nextAt.toLocaleTimeString(ctx.state.settings?.language === 'en' ? 'en-US' : 'de-DE', { hour: '2-digit', minute: '2-digit' })}</div>
            </div>
          </div>
          <div class="progress-bar" style="height:3px;">
            <div class="progress-fill" data-dash-timer-bar style="width:${occ.progressPercent.toFixed(1)}%; background:${escapeHtml(tm.color || 'var(--accent)')};"></div>
          </div>
        </div>
      `).join('')}
    </div>
  `;
}

function renderChecklistsWidgetBody(ctx) {
  const cl = ctx.state.checklists || { characters: [], tasks: [], progress: {} };
  const chars = Array.isArray(cl.characters) ? cl.characters : [];
  const tasks = Array.isArray(cl.tasks) ? cl.tasks : [];
  const progress = cl.progress || {};

  if (chars.length === 0 || tasks.length === 0) {
    return `<div class="empty-state" style="padding:1rem;">${ctx.t('Noch keine Checklisten-Aufgaben für deinen Charakter.', 'No checklist tasks for your character yet.')}</div>`;
  }

  const activeMeName = (ctx.state.myCharacter?.name || '').toLowerCase();
  if (!activeChecklistCharId || !chars.some(c => c.id === activeChecklistCharId)) {
    const matched = activeMeName ? chars.find(c => (c.name || '').toLowerCase() === activeMeName) : null;
    activeChecklistCharId = matched ? matched.id : chars[0].id;
  }

  const dailyTasks = tasks.filter(tk => (tk.cadence || 'daily') === 'daily');
  const weeklyTasks = tasks.filter(tk => tk.cadence === 'weekly');

  const calcStats = (list) => {
    let done = 0;
    for (const tk of list) {
      const cur = Number(progress[`${activeChecklistCharId}:${tk.id}`]) || 0;
      if (cur >= (tk.maxCount || 1)) done++;
    }
    const pct = list.length === 0 ? 0 : Math.round((done / list.length) * 100);
    return { done, total: list.length, pct };
  };

  const daily = calcStats(dailyTasks);
  const weekly = calcStats(weeklyTasks);

  return `
    <div class="flex-between flex-wrap" style="margin-bottom:0.45rem;">
      <select class="topbar-select" data-action="select-checklist-char" style="min-width:130px;">
        ${chars.map(c => {
          const cls = resolveAuthoritativeClassName(c, ctx);
          return `<option value="${escapeHtml(c.id)}" ${c.id === activeChecklistCharId ? 'selected' : ''}>${escapeHtml(c.name)} (${escapeHtml(cls || c.className || '')})</option>`;
        }).join('')}
      </select>
      <div class="flex gap-sm mono" style="font-size:0.73rem;">
        <span class="muted">Daily <strong style="color:var(--text-primary);">${daily.done}/${daily.total}</strong></span>
        <span class="muted">Weekly <strong style="color:var(--text-primary);">${weekly.done}/${weekly.total}</strong></span>
      </div>
    </div>

    <div class="grid-2" style="gap:0.45rem; margin-bottom:0.55rem;">
      <div class="progress-bar" style="height:5px;"><div class="progress-fill" style="width:${daily.pct}%;"></div></div>
      <div class="progress-bar" style="height:5px;"><div class="progress-fill" style="width:${weekly.pct}%; background:linear-gradient(90deg,#22c55e,#38bdf8);"></div></div>
    </div>

    <div class="stack" style="gap:0.3rem;">
      ${tasks.slice(0, 4).map(tk => {
        const max = Math.max(1, Number(tk.maxCount) || 1);
        const cur = Number(progress[`${activeChecklistCharId}:${tk.id}`]) || 0;
        const done = cur >= max;
        const iconUrl = resolveChecklistTaskIconUrl(tk);
        return `
          <button
            class="panel flex-between"
            style="padding:0.38rem 0.6rem; cursor:pointer; text-align:left; border-color:${done ? 'rgba(34,197,94,0.38)' : 'var(--border-subtle)'};"
            data-action="toggle-quick-task"
            data-task-id="${escapeHtml(tk.id)}"
            data-char-id="${escapeHtml(activeChecklistCharId)}"
          >
            <div class="flex gap-sm" style="min-width:0; align-items:center;">
              <span style="font-size:0.88rem; color:${done ? 'var(--success)' : 'var(--text-muted)'};">${done ? '☑' : '☐'}</span>
              ${renderDashCdnIcon(iconUrl, tk.title, 18)}
              <span style="font-size:0.79rem; ${done ? 'text-decoration:line-through; color:var(--text-muted);' : 'color:var(--text-primary);'} overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">${escapeHtml(tk.title)}</span>
            </div>
            <span class="mono" style="font-size:0.72rem; color:${done ? 'var(--success)' : 'var(--text-secondary)'}; flex-shrink:0;">${cur}/${max}</span>
          </button>
        `;
      }).join('')}
    </div>
  `;
}

function renderServerWidgetBody(ctx) {
  const servers = Array.isArray(ctx.state.servers) ? ctx.state.servers : [];
  if (servers.length === 0) {
    return `<div class="empty-state" style="padding:1rem;">${ctx.t('Keine Serverdaten geladen.', 'No server data loaded.')}</div>`;
  }

  const mySrv = normalizeServerName(ctx.state.myCharacter?.serverName || ctx.state.settings?.defaultServer || '').toLowerCase();
  const sorted = [...servers].sort((a, b) => {
    const aMine = normalizeServerName(a.name).toLowerCase() === mySrv ? 0 : 1;
    const bMine = normalizeServerName(b.name).toLowerCase() === mySrv ? 0 : 1;
    return aMine - bMine;
  });
  const liveRegionPing = Number(ctx.state.livePing?.pingMs || 0);

  return `
    <div class="grid-2" style="gap:0.42rem;">
      ${sorted.slice(0, 4).map(srv => {
        const displayName = normalizeServerName(srv.name);
        const st = (srv.status || 'Online').toLowerCase();
        const dotClass = st === 'online' ? 'dot-online' : st === 'busy' ? 'dot-busy' : st === 'full' ? 'dot-full' : 'dot-maintenance';
        const facClass = (srv.faction || '').toLowerCase() === 'asmodian' ? 'badge-asmodian' : 'badge-elyos';
        const isMine = displayName.toLowerCase() === mySrv;
        const ping = Number(srv.pingMs || liveRegionPing || 0);
        return `
          <div class="panel" style="padding:0.45rem 0.62rem; ${isMine ? 'border-color:rgba(var(--accent-rgb),0.5);' : ''}">
            <div class="flex-between" style="margin-bottom:0.2rem;">
              <div class="flex gap-sm">
                <span class="dot ${dotClass}"></span>
                <strong style="font-size:0.82rem;">${escapeHtml(displayName)}</strong>
              </div>
              ${srv.faction ? `<span class="badge ${facClass}" style="padding:0.06rem 0.36rem; font-size:0.64rem;">${escapeHtml(srv.faction)}</span>` : ''}
            </div>
            <div class="flex-between muted mono" style="font-size:0.7rem;">
              <span>${escapeHtml(srv.status)} · ${srv.populationPercent || 0}%</span>
              <span class="flex gap-sm" style="gap:4px;">${renderSignalBars(ping)} ${ping > 0 ? `${ping} ms` : '—'}</span>
            </div>
          </div>
        `;
      }).join('')}
    </div>
  `;
}

function renderArmoryWidgetBody(ctx) {
  const roster = Array.isArray(ctx.state.roster) ? ctx.state.roster : [];
  const pinned = Array.isArray(ctx.state.pinned) ? ctx.state.pinned : [];
  const list = roster.length > 0 ? roster : pinned;

  if (list.length === 0) {
    return `
      <div class="empty-state" style="padding:1rem;">
        <div style="margin-bottom:0.45rem;">${ctx.t('Noch keine Charaktere gespeichert.', 'No saved characters yet.')}</div>
        <button class="btn btn-xs btn-primary" data-action="goto-armory">${ctx.t('Armory öffnen', 'Open Armory')}</button>
      </div>
    `;
  }

  return `
    <div class="stack" style="gap:0.38rem;">
      ${list.slice(0, 4).map(ch => {
        const clsName = resolveAuthoritativeClassName(ch, ctx);
        return `
          <div class="panel flex-between" style="padding:0.45rem 0.65rem;">
            <div class="flex gap-sm" style="min-width:0;">
              ${renderClassIcon(clsName, 22)}
              <div style="min-width:0;">
                <strong style="font-size:0.82rem;">${escapeHtml(ch.name)}</strong>
                <div class="muted" style="font-size:0.7rem;">${escapeHtml([clsName, normalizeServerName(ch.serverName || ch.server || ''), ch.level ? `Lv.${ch.level}` : ''].filter(Boolean).join(' · '))}</div>
              </div>
            </div>
            <div class="flex gap-sm" style="align-items:center;">
              <span class="mono" style="font-weight:700; font-size:0.78rem; color:var(--accent);">${ctx.formatNumber(ch.combatPower || 0)}</span>
              <button class="btn btn-xs" data-action="inspect-char" data-char-id="${escapeHtml(ch.id)}" data-server-id="${escapeHtml(ch.serverId || '')}" data-region="${escapeHtml(ch.region || '')}">${ctx.t('Prüfen', 'Inspect')}</button>
              ${roster.length > 0 ? `<button type="button" class="btn btn-xs btn-ghost" data-action="dash-remove-char" data-char-id="${escapeHtml(ch.id || '')}" data-char-name="${escapeHtml(ch.name || '')}" style="color:#fca5a5;padding:2px 6px;" title="${escapeHtml(ctx.t(`${ch.name} aus Account-Charakteren entfernen`, `Remove ${ch.name} from My Account Characters`))}">🗑</button>` : ''}
            </div>
          </div>
        `;
      }).join('')}
    </div>
  `;
}

function renderBuildsWidgetBody(ctx) {
  const rawBuilds = Array.isArray(ctx.state.builds) ? ctx.state.builds : [];
  const realBuilds = rawBuilds.filter(b => {
    const nm = String(b?.name || '').trim().toLowerCase();
    return nm && !LEGACY_PLACEHOLDER_BUILD_NAMES.has(nm);
  });
  const drafts = Array.isArray(ctx.state.prebuilderDrafts)
    ? ctx.state.prebuilderDrafts
        .filter(d => {
          const nm = String(d?.name || '').trim().toLowerCase();
          return nm && !LEGACY_PLACEHOLDER_BUILD_NAMES.has(nm);
        })
        .map(d => ({
          name: d.name,
          className: d.className || 'Gladiator',
          role: `${String(d.mode || 'pve').toUpperCase()}${d.level ? ` · Lv.${d.level}` : ''}`
        }))
    : [];

  const list = [...drafts, ...realBuilds].slice(0, 3);
  if (list.length === 0) {
    return `
      <div class="empty-state" style="padding:1rem;">
        <div style="margin-bottom:0.45rem;">${ctx.t('Noch keine eigenen Pre-Builder-Entwürfe gespeichert. Plane Skills, Daevanion & Arkanas vorab im Pre-Builder.', 'No saved Pre-Builder drafts yet. Plan Skills, Daevanion & Arcanas ahead in Pre-Builder.')}</div>
        <button class="btn btn-xs btn-primary" data-action="goto-prebuilder">✦ ${ctx.t('Pre-Builder öffnen', 'Open Pre-Builder')}</button>
      </div>
    `;
  }

  return `
    <div class="stack" style="gap:0.4rem;">
      ${list.map(b => {
        const col = ctx.classColor(b.className);
        return `
          <div class="panel flex-between" style="padding:0.48rem 0.68rem; border-left:2px solid ${col};">
            <div class="flex gap-sm">
              ${renderClassIcon(b.className, 20)}
              <div>
                <strong style="font-size:0.82rem;">${escapeHtml(b.name)}</strong>
                <div class="muted" style="font-size:0.7rem;">${escapeHtml([b.className, b.role].filter(Boolean).join(' · '))}</div>
              </div>
            </div>
            <button class="btn btn-xs btn-ghost" data-action="goto-prebuilder">${ctx.t('Öffnen →', 'Open →')}</button>
          </div>
        `;
      }).join('')}
    </div>
  `;
}

function renderShopItemCard(item, catMeta, ctx) {
  const pct = Math.min(100, Math.max(0, Math.round((item.current / Math.max(1, item.max)) * 100)));
  const isBusy = pendingShopItemIds.has(item.id);
  const barColor = item.completed ? '#22c55e' : (catMeta?.color || 'var(--accent)');
  const cadenceTag = item.cadence === 'daily'
    ? `<span style="font-size:0.61rem;font-weight:800;color:#7dd3fc;" title="${ctx.t('Täglich', 'Daily')}">D</span>`
    : `<span style="font-size:0.61rem;font-weight:800;color:#c4b5fd;" title="${ctx.t('Wöchentlich', 'Weekly')}">W</span>`;
  const scopeTag = item.scope === 'server'
    ? `<span style="font-size:0.63rem;" title="${ctx.t('Serverweit geteiltes Limit', 'Server-wide shared limit')}">🌐</span>`
    : `<span style="font-size:0.63rem;opacity:0.75;" title="${ctx.t('Charakterspezifisches Limit', 'Character-specific limit')}">👤</span>`;

  const tooltipLines = [
    item.name,
    item.shopName ? `${ctx.t('Shop', 'Shop')}: ${item.shopName}` : '',
    item.currency ? `${ctx.t('Währung', 'Currency')}: ${item.currency}` : '',
    item.notes || ''
  ].filter(Boolean).join(' · ');

  const subMeta = [item.shopName, item.currency].filter(Boolean).join(' · ');
  const itemIconUrl = resolveShopItemIconUrl(item, catMeta);

  return `
    <article class="dash-shop-slim-row ${item.completed ? 'is-done' : ''} ${item.scope === 'server' ? 'is-server' : ''}" data-shop-item-id="${escapeHtml(item.id)}" title="${escapeHtml(tooltipLines)}">
      <div class="dash-shop-slim-top">
        <div class="flex" style="gap:6px; align-items:center; min-width:0; flex:1;">
          ${renderDashCdnIcon(itemIconUrl, item.name, 18)}
          <span class="dash-shop-slim-name" style="${item.completed ? 'text-decoration:line-through; color:var(--text-muted);' : 'color:var(--text-primary);'}">
            ${escapeHtml(item.name)}
          </span>
        </div>
        <div class="flex" style="gap:4px; align-items:center; flex-shrink:0;">
          ${scopeTag}
          ${cadenceTag}
          <span class="mono" style="font-size:0.72rem; font-weight:800; color:${item.completed ? '#4ade80' : barColor};">
            ${item.current}/${item.max}
          </span>
        </div>
      </div>

      <div class="dash-shop-slim-bar">
        <div class="progress-fill" style="width:${pct}%; background:${barColor}; height:100%;"></div>
      </div>

      <div class="dash-shop-slim-foot">
        ${showManualShopAdjust ? `
          <span style="overflow:hidden; text-overflow:ellipsis; white-space:nowrap; max-width:110px;">
            ${escapeHtml(subMeta || ctx.t('Korrektur', 'Adjust'))}
          </span>
          <div class="flex" style="gap:3px; flex-shrink:0;">
            <button type="button" class="dash-shop-micro-btn" data-shop-action="dec" data-item-id="${escapeHtml(item.id)}"
              ${item.current <= 0 || isBusy ? 'disabled' : ''}
              title="${ctx.t('Um 1 verringern', 'Decrease by 1')}">−</button>
            <button type="button" class="dash-shop-micro-btn" data-shop-action="inc" data-item-id="${escapeHtml(item.id)}"
              ${item.current >= item.max || isBusy ? 'disabled' : ''}
              title="${ctx.t('Um 1 erhöhen', 'Increase by 1')}">+</button>
            <button type="button" class="dash-shop-micro-btn" data-shop-action="${item.completed ? 'zero' : 'max'}" data-item-id="${escapeHtml(item.id)}"
              ${isBusy ? 'disabled' : ''}
              style="${item.completed ? 'color:#fca5a5;' : 'color:#4ade80;'}"
              title="${item.completed ? ctx.t('Auf 0 zurücksetzen', 'Reset item to 0') : ctx.t('Als erledigt markieren (Max)', 'Mark completed (Max)')}">
              ${item.completed ? '↺0' : '✓'}
            </button>
          </div>
        ` : `
          <span style="overflow:hidden; text-overflow:ellipsis; white-space:nowrap; min-width:0; flex:1;">
            ${item.autoTracked
              ? `<span style="color:#4ade80;font-weight:700;">● ${ctx.t('Live', 'Live')}</span>`
              : `<span style="color:#7dd3fc;">⚡ ${ctx.t('Auto', 'Auto')}</span>`}${subMeta ? ` · ${escapeHtml(subMeta)}` : ''}
          </span>
          <span class="mono" style="flex-shrink:0; font-weight:700; color:${item.completed ? '#4ade80' : 'var(--text-secondary)'};">
            ${item.completed ? `✓ ${ctx.t('Fertig', 'Done')}` : ctx.t(`${item.remaining} offen`, `${item.remaining} left`)}
          </span>
        `}
      </div>
    </article>
  `;
}

function renderShopTrackerWidgetBody(ctx) {
  const raw = ctx.state.shopTracker;
  if (!raw) {
    const status = ctx.state.shopTrackerStatus || 'idle';
    const isRestarting = status === 'restarting';
    const isLoading = status === 'loading' || shopAutoFetchPending;
    return `
      <div class="flex-between flex-wrap" style="gap:0.5rem; padding:0.45rem 0.25rem; font-size:0.78rem;">
        <span class="muted">
          ${isRestarting
            ? ctx.t('AetherLog Backend startet gerade neu — Shop- & Odyle-Übersicht ist gleich bereit…', 'AetherLog backend is starting/restarting — Shop & Odyle overview will be ready shortly…')
            : isLoading
              ? ctx.t('Lade Shop-, Odyle-Energie & Limit-Übersicht…', 'Loading Shop, Odyle Energy & Limits overview…')
              : ctx.t('Shop-, Odyle-Energie & Limit-Übersicht bereit zum Laden.', 'Shop, Odyle Energy & Limits overview ready to load.')}
        </span>
        <button type="button" class="btn btn-xs btn-primary" data-action="shop-refresh" ${isLoading ? 'disabled' : ''}>
          ${isLoading ? `⏳ ${ctx.t('Lädt…', 'Loading…')}` : `↻ ${ctx.t('Jetzt laden', 'Load Now')}`}
        </button>
      </div>
    `;
  }

  const data = normalizeShopTracker(raw, ctx);
  const nowMs = Date.now();
  const dailySec = resolveResetSeconds(data.nextDailyResetUtc, computeNextDailyResetMs(nowMs), nowMs);
  const weeklySec = resolveResetSeconds(data.nextWeeklyResetUtc, computeNextWeeklyResetMs(nowMs), nowMs);

  const catCounts = {};
  for (const cat of SHOP_CATEGORIES) {
    const inCat = data.items.filter(it => it.category === cat.id);
    catCounts[cat.id] = {
      total: inCat.length,
      open: inCat.filter(it => !it.completed).length,
      done: inCat.filter(it => it.completed).length
    };
  }

  const filterPills = [
    { id: 'all', iconUrl: '', label: ctx.t('Alle', 'All'), count: data.totalCount },
    { id: 'open', iconUrl: '', label: ctx.t('Offen', 'Open'), count: data.openCount },
    ...SHOP_CATEGORIES.map(c => ({
      id: c.id,
      iconUrl: c.iconUrl,
      label: ctx.t(c.shortDe, c.shortEn),
      count: catCounts[c.id]?.open ?? 0,
      total: catCounts[c.id]?.total ?? 0
    }))
  ];

  const filteredItems = data.items.filter((it) => {
    if (activeShopFilter === 'open') return !it.completed;
    if (activeShopFilter !== 'all') return it.category === activeShopFilter;
    return true;
  });

  const groupedSections = SHOP_CATEGORIES
    .map(cat => ({
      cat,
      items: filteredItems.filter(it => it.category === cat.id)
    }))
    .filter(g => g.items.length > 0);

  const summaryTone = data.openCount === 0
    ? 'color:#4ade80; border-color:rgba(34,197,94,0.45); background:rgba(34,197,94,0.12);'
    : 'color:#fde68a; border-color:rgba(245,158,11,0.42); background:rgba(245,158,11,0.12);';

  return `
    <div class="dash-shop-summary-bar">
      <div class="flex gap-sm flex-wrap" style="align-items:center; gap:0.4rem;">
        <span class="pill" style="font-size:0.72rem; padding:2px 7px; font-weight:700; color:var(--text-primary);">
          👤 ${escapeHtml(data.characterName)}${data.serverName ? ` <span class="muted" style="font-weight:500;">· ${escapeHtml(data.serverName)}</span>` : ''}
        </span>
        <span class="badge" style="${summaryTone} font-size:0.7rem; padding:2px 7px; font-weight:700;">
          ${ctx.t(`${data.openCount} offen / ${data.doneCount} erledigt`, `${data.openCount} open / ${data.doneCount} done`)}
        </span>
      </div>
      <div class="flex gap-sm flex-wrap" style="align-items:center; gap:0.35rem; font-size:0.7rem;">
        <span class="pill mono" style="padding:2px 7px;" title="${ctx.t('Täglicher Global-Reset um 07:00 UTC', 'Daily Global reset at 07:00 UTC')}">
          ☀ ${ctx.t('Daily', 'Daily')} · <strong data-shop-reset-daily style="color:#7dd3fc;">${formatCountdown(dailySec)}</strong>
        </span>
        <span class="pill mono" style="padding:2px 7px;" title="${ctx.t('Wöchentlicher Global-Reset jeden Mittwoch um 07:00 UTC', 'Weekly Global reset every Wednesday at 07:00 UTC')}">
          📅 ${ctx.t('Weekly', 'Weekly')} (${ctx.t('Mi', 'Wed')}) · <strong data-shop-reset-weekly style="color:#c4b5fd;">${formatCountdown(weeklySec)}</strong>
        </span>
      </div>
    </div>

    ${shopDrawerCollapsed ? '' : `
      <div class="dash-shop-filter-strip">
        ${filterPills.map(fp => {
          const isActive = activeShopFilter === fp.id;
          const badgeText = fp.total !== undefined
            ? `${fp.count}/${fp.total}`
            : String(fp.count);
          return `
            <button type="button" class="pill-btn ${isActive ? 'active' : ''}" data-shop-filter="${escapeHtml(fp.id)}" style="display:inline-flex;align-items:center;gap:4px;">
              ${fp.iconUrl ? renderDashCdnIcon(fp.iconUrl, fp.label, 14) : ''}
              <span>${escapeHtml(fp.label)}</span>
              <span class="mono" style="opacity:0.8; font-size:0.68rem;">(${badgeText})</span>
            </button>
          `;
        }).join('')}
      </div>

      ${groupedSections.length === 0 ? `
        <div class="empty-state" style="padding:0.7rem; font-size:0.78rem;">
          ${activeShopFilter === 'open'
            ? `🎉 ${ctx.t('Alle Shop-, Odyle-Energie & Daily/Weekly Limits sind erledigt!', 'All Shop, Odyle Energy & Daily/Weekly limits are completed!')}`
            : ctx.t('Keine Einträge in dieser Kategorie vorhanden.', 'No items in this category.')}
        </div>
      ` : `
        <div>
          ${groupedSections.map(({ cat, items }) => {
            const stats = catCounts[cat.id] || { done: 0, total: items.length };
            return `
              <div style="margin-bottom:4px;">
                <div class="dash-shop-cat-heading">
                  <div class="flex" style="gap:6px; align-items:center;">
                    ${renderDashCdnIcon(cat.iconUrl, ctx.t(cat.labelDe, cat.labelEn), 17)}
                    <strong style="color:${cat.color};">${ctx.t(cat.labelDe, cat.labelEn)}</strong>
                  </div>
                  <span class="mono muted" style="font-size:0.69rem;">${stats.done}/${stats.total} ${ctx.t('erledigt', 'done')}</span>
                </div>
                <div class="dash-shop-compact-grid">
                  ${items.map(it => renderShopItemCard(it, cat, ctx)).join('')}
                </div>
              </div>
            `;
          }).join('')}
        </div>
      `}
    `}
  `;
}

function renderWidgetContent(w, ctx) {
  switch (w.id) {
    case 'shop-tracker':
      return `<div data-widget-live="shop-tracker">${renderShopTrackerWidgetBody(ctx)}</div>`;
    case 'dps-live':
      return `<div data-widget-live="dps">${renderDpsWidgetBody(ctx.state.combat, ctx)}</div>`;
    case 'timers-next':
      return `<div data-widget-live="timers">${renderTimersWidgetBody(ctx)}</div>`;
    case 'armory-pinned':
      return renderArmoryWidgetBody(ctx);
    case 'checklists-quick':
      return `<div data-widget-live="checklists">${renderChecklistsWidgetBody(ctx)}</div>`;
    case 'server-status':
      return renderServerWidgetBody(ctx);
    case 'builds-quick':
      return renderBuildsWidgetBody(ctx);
    default:
      return `<div class="muted">${escapeHtml(w.id)}</div>`;
  }
}

function renderWidgetHeaderAction(w, ctx) {
  switch (w.id) {
    case 'shop-tracker':
      return `
        <div class="flex gap-sm flex-wrap" style="align-items:center;">
          <span data-shop-live-pill>${renderShopLiveStatusPill(ctx)}</span>
          <button type="button" class="btn btn-xs ${showManualShopAdjust ? 'btn-primary' : 'btn-ghost'}" data-action="shop-toggle-manual" title="${ctx.t('Optionale manuelle Korrektur ein-/ausblenden (falls vor App-Start gekauft)', 'Toggle optional manual adjustment (if bought before launching app)')}">
            ⚙ ${showManualShopAdjust ? ctx.t('Fertig', 'Done') : ctx.t('Korrektur', 'Adjust')}
          </button>
          ${showManualShopAdjust ? `
            <button type="button" class="btn btn-xs btn-ghost" data-action="shop-reset-daily" title="${ctx.t('Daily-Limits zurücksetzen', 'Reset daily limits')}">↺ Daily</button>
            <button type="button" class="btn btn-xs btn-ghost" data-action="shop-reset-weekly" title="${ctx.t('Weekly-Limits zurücksetzen', 'Reset weekly limits')}">↺ Weekly</button>
          ` : ''}
          <button type="button" class="btn btn-xs btn-ghost" data-action="shop-refresh" title="${ctx.t('Shop-Übersicht aktualisieren', 'Refresh shop overview')}">↻</button>
          <button type="button" class="btn btn-xs btn-ghost" data-action="shop-toggle-collapse" title="${shopDrawerCollapsed ? ctx.t('Kategorien aufklappen', 'Expand categories') : ctx.t('Kompakt einklappen', 'Collapse to summary bar')}">
            ${shopDrawerCollapsed ? `▾ ${ctx.t('Aufklappen', 'Expand')}` : `▴ ${ctx.t('Kompakt', 'Compact')}`}
          </button>
        </div>
      `;
    case 'dps-live': {
      const simRunning = ctx.state.combat?.mode === 'simulator' && ctx.state.combat?.active;
      return `
        <div class="flex gap-sm">
          <button class="btn btn-xs ${simRunning ? 'btn-danger' : 'btn-success'}" data-action="quick-sim">
            ${simRunning ? '⏹ Stop' : '▶ Sim'}
          </button>
          <button class="btn btn-xs btn-ghost" data-action="goto-dps">${ctx.t('Details →', 'Details →')}</button>
        </div>
      `;
    }
    case 'timers-next':
      return `<button class="btn btn-xs btn-ghost" data-action="goto-timers">${ctx.t('Alle Timer →', 'All Timers →')}</button>`;
    case 'armory-pinned':
      return `<button class="btn btn-xs btn-ghost" data-action="goto-armory">${ctx.t('Armory →', 'Armory →')}</button>`;
    case 'checklists-quick':
      return `<button class="btn btn-xs btn-ghost" data-action="goto-checklists">${ctx.t('Checklisten →', 'Checklists →')}</button>`;
    case 'server-status':
      return `<button class="btn btn-xs btn-ghost" data-action="goto-servers">${ctx.t('Alle Server →', 'All Servers →')}</button>`;
    case 'builds-quick':
      return `<button class="btn btn-xs btn-ghost" data-action="goto-prebuilder">${ctx.t('Pre-Builder →', 'Pre-Builder →')}</button>`;
    default:
      return '';
  }
}

export function renderDashboard(container, ctx) {
  ensureDashboardCompactStyles();
  const editMode = Boolean(ctx.state.dashboardEditMode);
  const ordered = getOrderedWidgets(ctx.state.settings);
  const visibleAll = editMode ? ordered : ordered.filter(w => w.enabled);
  // Always separate Shop/Odyle Limits so it renders cleanly at the VERY BOTTOM of Home Dashboard!
  const mainWidgets = visibleAll.filter(w => w.id !== 'shop-tracker');
  const shopWidget = visibleAll.find(w => w.id === 'shop-tracker') || null;
  const activePreset = ctx.state.settings?.activePreset || 'all-in-one';

  container.innerHTML = `
    <div class="view-header">
      <div>
        <h1 class="view-title">${ctx.t('Dashboard', 'Dashboard')}</h1>
        <p class="view-subtitle">
          ${ctx.t('Kompakte Aion 2 Übersicht — User Card, Live-Telemetrie & tägliche Limits auf einen Blick.', 'Compact Aion 2 overview — User Card, live telemetry & daily limits at a glance.')}
        </p>
      </div>
      <div class="flex-wrap">
        <select class="topbar-select" data-action="select-preset" aria-label="${ctx.t('Layout-Vorlage', 'Layout Preset')}">
          ${Object.values(LAYOUT_PRESETS).map(p => `
            <option value="${p.id}" ${activePreset === p.id ? 'selected' : ''}>
              ${ctx.t('Vorlage', 'Preset')}: ${ctx.t(p.labelDe, p.labelEn)}
            </option>
          `).join('')}
        </select>
        <button class="btn btn-sm ${editMode ? 'btn-primary' : ''}" data-action="toggle-edit-layout">
          ${editMode ? ctx.t('✓ Fertig', '✓ Done') : ctx.t('⊞ Layout anpassen', '⊞ Customize Layout')}
        </button>
      </div>
    </div>

    ${editMode ? `
      <div class="alert-banner" style="margin-bottom:0.8rem; border-color:rgba(var(--accent-rgb),0.45); background:rgba(var(--accent-rgb),0.1); color:var(--text-primary);">
        <span>⊞</span>
        <span>${ctx.t(
          'Widgets mit ◀/▶ sortieren, Breite umschalten oder ein-/ausblenden. Speichert automatisch.',
          'Reorder widgets with ◀/▶, toggle column width, or show/hide modules. Auto-saves immediately.'
        )}</span>
      </div>
    ` : ''}

    ${renderActiveCharacterCard(ctx)}

    <div class="widget-grid">
      ${mainWidgets.length === 0 && !shopWidget ? `
        <div class="empty-state span-2">
          <div style="margin-bottom:0.5rem;">${ctx.t('Alle Widgets sind ausgeblendet.', 'All widgets are hidden.')}</div>
          <button class="btn btn-sm btn-primary" data-action="toggle-edit-layout">${ctx.t('Widgets einblenden', 'Show Widgets')}</button>
        </div>
      ` : mainWidgets.map((w, idx) => `
        <section class="card widget-card ${w.span === 2 ? 'span-2' : 'span-1'} ${editMode ? 'edit-mode' : ''} ${!w.enabled ? 'widget-disabled' : ''}" data-widget-id="${escapeHtml(w.id)}">
          ${editMode ? `
            <div class="widget-edit-bar">
              <div class="flex gap-sm">
                <button class="btn btn-xs" data-action="move-widget" data-id="${escapeHtml(w.id)}" data-dir="-1" ${idx === 0 ? 'disabled' : ''}>◀</button>
                <button class="btn btn-xs" data-action="move-widget" data-id="${escapeHtml(w.id)}" data-dir="1" ${idx === mainWidgets.length - 1 ? 'disabled' : ''}>▶</button>
                <button class="btn btn-xs" data-action="toggle-span" data-id="${escapeHtml(w.id)}">${w.span === 2 ? '2→1' : '1→2'}</button>
              </div>
              <button class="btn btn-xs ${w.enabled ? 'btn-success' : 'btn-danger'}" data-action="toggle-enabled" data-id="${escapeHtml(w.id)}">
                ${w.enabled ? ctx.t('An', 'On') : ctx.t('Aus', 'Off')}
              </button>
            </div>
          ` : ''}

          <div class="card-header" style="margin-bottom:0.15rem;">
            <h2 class="card-title">${escapeHtml(widgetTitle(w, ctx))}</h2>
            ${renderWidgetHeaderAction(w, ctx)}
          </div>

          ${renderWidgetContent(w, ctx)}
        </section>
      `).join('')}
    </div>

    ${shopWidget ? `
      <section class="card widget-card dash-shop-bottom-section ${editMode ? 'edit-mode' : ''} ${!shopWidget.enabled ? 'widget-disabled' : ''}" data-widget-id="shop-tracker" style="padding:0.75rem 0.9rem;">
        ${editMode ? `
          <div class="widget-edit-bar">
            <span class="muted" style="font-size:0.72rem;">${ctx.t('Kompakter Footer-Bereich (unten fixiert)', 'Compact Footer Section (pinned to bottom)')}</span>
            <button class="btn btn-xs ${shopWidget.enabled ? 'btn-success' : 'btn-danger'}" data-action="toggle-enabled" data-id="shop-tracker">
              ${shopWidget.enabled ? ctx.t('An', 'On') : ctx.t('Aus', 'Off')}
            </button>
          </div>
        ` : ''}

        <div class="card-header" style="margin-bottom:0.35rem;">
          <h2 class="card-title" style="font-size:0.9rem; display:inline-flex; align-items:center; gap:6px;">
            ${renderDashCdnIcon(`${PLAYNC_CDN_BASE}Icon_Item_Odenergy_A_001.png`, 'Odyle', 18)}
            <span>${escapeHtml(widgetTitle(shopWidget, ctx))}</span>
          </h2>
          ${renderWidgetHeaderAction(shopWidget, ctx)}
        </div>

        ${renderWidgetContent(shopWidget, ctx)}
      </section>
    ` : ''}
  `;

  mountDashboardUserCard(container, ctx);
  bindDashboardEvents(container, ctx);

  // If shopTracker wasn't loaded yet (e.g. cold startup race or brief restart), fetch once smoothly in place
  if (!ctx.state.shopTracker && !shopAutoFetchPending && typeof ctx.refreshShopTracker === 'function') {
    shopAutoFetchPending = true;
    ctx.refreshShopTracker({ retries: 2 })
      .then((loaded) => {
        if (ctx.state.activeView === 'dashboard') {
          rerenderShopTrackerInPlace(container, ctx);
        }
        if (!loaded && ctx.state.shopTrackerStatus === 'restarting' && !shopAutoRetryTimer) {
          shopAutoRetryTimer = setTimeout(() => {
            shopAutoRetryTimer = null;
            if (ctx.state.activeView === 'dashboard' && !ctx.state.shopTracker) {
              ctx.refreshShopTracker({ retries: 1 }).then(() => {
                if (ctx.state.activeView === 'dashboard') {
                  rerenderShopTrackerInPlace(container, ctx);
                }
              });
            }
          }, 2500);
        }
      })
      .finally(() => {
        shopAutoFetchPending = false;
      });
  }
}

async function triggerManualShopRefresh(container, ctx, triggerBtn) {
  if (typeof ctx.refreshShopTracker !== 'function') return;
  if (triggerBtn) triggerBtn.disabled = true;
  try {
    const loaded = await ctx.refreshShopTracker({ retries: 2 });
    rerenderShopTrackerInPlace(container, ctx);
    if (loaded) {
      ctx.notify?.(ctx.t('Shop- & Odyle-Übersicht aktualisiert', 'Shop & Odyle overview refreshed'), 'info', 2000);
    } else if (ctx.state.shopTrackerStatus === 'restarting') {
      ctx.notify?.(
        ctx.t('Backend startet gerade neu — bitte in einem Moment erneut versuchen.', 'Backend is restarting — please try again in a moment.'),
        'warn',
        3200
      );
    } else {
      ctx.notify?.(
        ctx.state.shopTrackerError || ctx.t('Shop-Übersicht konnte nicht geladen werden.', 'Could not load Shop overview.'),
        'warn',
        3200
      );
    }
  } finally {
    if (triggerBtn && triggerBtn.isConnected) triggerBtn.disabled = false;
  }
}

function rerenderShopTrackerInPlace(container, ctx) {
  const host = container?.querySelector('[data-widget-live="shop-tracker"]');
  if (host) {
    host.innerHTML = renderShopTrackerWidgetBody(ctx);
    bindShopTrackerInnerEvents(container, host, ctx);
  }
  const pillSlot = container?.querySelector('[data-shop-live-pill]');
  if (pillSlot) {
    pillSlot.innerHTML = renderShopLiveStatusPill(ctx);
  }
}

function bindChecklistsWidgetInnerEvents(container, host, ctx) {
  if (!host) return;
  host.querySelector('[data-action="select-checklist-char"]')?.addEventListener('change', (e) => {
    activeChecklistCharId = e.target.value;
    updateDashboardChecklists(container, ctx);
  });

  host.querySelectorAll('[data-action="toggle-quick-task"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      try {
        const updated = await ctx.api.toggleChecklist({
          characterId: btn.dataset.charId,
          taskId: btn.dataset.taskId
        });
        if (updated) ctx.state.checklists = updated;
        updateDashboardChecklists(container, ctx);
      } catch (err) {
        ctx.notify(err.message, 'error');
      }
    });
  });
}

export function updateDashboardShopTracker(container, ctx) {
  if (!container) return;
  rerenderShopTrackerInPlace(container, ctx);
}

export function updateDashboardChecklists(container, ctx) {
  const host = container?.querySelector('[data-widget-live="checklists"]');
  if (!host) return;
  host.innerHTML = renderChecklistsWidgetBody(ctx);
  bindChecklistsWidgetInnerEvents(container, host, ctx);
}

function bindShopTrackerInnerEvents(container, host, ctx) {
  if (!host) return;

  host.querySelectorAll('[data-shop-filter]').forEach(btn => {
    btn.addEventListener('click', () => {
      const nextFilter = btn.dataset.shopFilter || 'all';
      if (activeShopFilter === nextFilter) return;
      activeShopFilter = nextFilter;
      rerenderShopTrackerInPlace(container, ctx);
    });
  });

  host.querySelector('[data-action="shop-refresh"]')?.addEventListener('click', (e) => {
    triggerManualShopRefresh(container, ctx, e.currentTarget);
  });

  host.querySelectorAll('[data-shop-action]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const itemId = btn.dataset.itemId;
      const action = btn.dataset.shopAction;
      if (!itemId || pendingShopItemIds.has(itemId)) return;

      const data = normalizeShopTracker(ctx.state.shopTracker, ctx);
      const item = data.items.find(x => x.id === itemId);
      if (!item) return;

      const payload = {
        characterId: data.characterId,
        itemId,
        lang: getPlayNcLang()
      };
      if (action === 'inc') payload.delta = 1;
      else if (action === 'dec') payload.delta = -1;
      else if (action === 'max') payload.setCount = item.max;
      else if (action === 'zero') payload.setCount = 0;

      pendingShopItemIds.add(itemId);
      btn.disabled = true;
      try {
        let updated;
        try {
          updated = await ctx.api.updateShopTracker(payload);
        } catch (firstErr) {
          if (isTransientShopError(firstErr)) {
            await new Promise(r => setTimeout(r, 700));
            updated = await ctx.api.updateShopTracker(payload);
          } else {
            throw firstErr;
          }
        }
        if (updated && (Array.isArray(updated.items) || Array.isArray(updated.entries))) {
          ctx.state.shopTracker = updated;
          ctx.state.shopTrackerStatus = 'ready';
          ctx.state.shopTrackerError = '';
        } else if (typeof ctx.refreshShopTracker === 'function') {
          await ctx.refreshShopTracker({ retries: 1 });
        }
      } catch (err) {
        if (isTransientShopError(err)) {
          ctx.notify?.(
            ctx.t('Backend startet gerade neu — Änderung bitte gleich erneut klicken.', 'Backend is restarting — please click again in a moment.'),
            'warn',
            3200
          );
        } else {
          ctx.notify?.(err?.message || ctx.t('Shop-Update fehlgeschlagen', 'Shop update failed'), 'error');
        }
      } finally {
        pendingShopItemIds.delete(itemId);
        rerenderShopTrackerInPlace(container, ctx);
      }
    });
  });
}

function bindDashboardEvents(container, ctx) {
  container.querySelector('[data-action="inspect-me"]')?.addEventListener('click', () => {
    const me = ctx.state.myCharacter;
    if (me?.profile?.id) {
      ctx.navigate('armory', {
        characterId: me.profile.id,
        serverId: me.serverId || me.profile.serverId || '',
        region: me.region || me.profile.region || undefined
      });
    } else {
      ctx.navigate('armory');
    }
  });

  container.querySelector('[data-action="open-my-legion"]')?.addEventListener('click', () => {
    const me = ctx.state.myCharacter;
    const p = me?.profile;
    const legionName = p?.legion || me?.legion || '';
    if (!legionName) return;
    ctx.state.openLegionModal = {
      legionName,
      serverId: me?.serverId || p?.serverId || 0,
      serverName: me?.serverName || p?.server || '',
      region: me?.region || p?.region || ctx.state.settings?.defaultRegion || 'eu',
      faction: p?.faction || ''
    };
    ctx.navigate('armory', {
      characterId: p?.id || undefined,
      serverId: me?.serverId || p?.serverId || '',
      region: me?.region || p?.region || undefined
    });
  });

  container.querySelector('[data-action="refresh-me"]')?.addEventListener('click', () => {
    ctx.refreshMyCharacter?.();
  });

  container.querySelectorAll('[data-action="dash-switch-char"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const charName = btn.dataset.charName || '';
      const charId = btn.dataset.charId || '';
      const serverId = btn.dataset.serverId ? Number(btn.dataset.serverId) : undefined;
      const region = btn.dataset.region || undefined;
      if (!charName && !charId) return;
      try {
        if (typeof ctx.switchActiveCharacter === 'function') {
          await ctx.switchActiveCharacter({ id: charId || undefined, name: charName, serverId, region });
        } else if (typeof ctx.api?.switchMe === 'function') {
          const updated = await ctx.api.switchMe({ id: charId || undefined, name: charName, serverId, region, lang: getPlayNcLang() });
          if (updated) ctx.state.myCharacter = updated;
          await ctx.refreshAll?.();
        }
        renderDashboard(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || ctx.t('Charakterwechsel fehlgeschlagen', 'Failed to switch character'), 'error');
      }
    });
  });

  container.querySelectorAll('[data-action="dash-remove-char"]').forEach(btn => {
    btn.addEventListener('click', async (e) => {
      e.stopPropagation();
      const charName = (btn.dataset.charName || '').trim();
      const charId = (btn.dataset.charId || '').trim();
      const targetKey = charId || charName;
      if (!targetKey) return;

      const label = charName || charId;
      const confirmMsg = ctx.t(
        `„${label}“ wirklich aus „Meine Account-Charaktere“ entfernen?`,
        `Remove "${label}" from My Account Characters?`
      );
      if (typeof window !== 'undefined' && typeof window.confirm === 'function' && !window.confirm(confirmMsg)) {
        return;
      }

      btn.disabled = true;
      try {
        const res = await fetch(`/api/me/roster/${encodeURIComponent(targetKey)}`, {
          method: 'DELETE',
          headers: { 'Accept': 'application/json' }
        });
        if (!res.ok) throw new Error(`HTTP ${res.status}`);
        const payload = await res.json().catch(() => null);
        if (Array.isArray(payload?.roster)) {
          ctx.state.roster = payload.roster;
        } else if (Array.isArray(ctx.state.roster)) {
          const lowName = charName.toLowerCase();
          const lowId = charId.toLowerCase();
          ctx.state.roster = ctx.state.roster.filter(
            (r) => String(r.name || '').trim().toLowerCase() !== lowName && String(r.id || '').trim().toLowerCase() !== lowId
          );
        }
        if (typeof ctx.refreshAll === 'function') {
          await ctx.refreshAll();
        }
        ctx.notify?.(
          ctx.t(`🗑 ${label} aus Account-Charakteren entfernt.`, `🗑 Removed ${label} from Account Characters.`),
          'info',
          2800
        );
        renderDashboard(container, ctx);
      } catch (err) {
        btn.disabled = false;
        ctx.notify?.(err?.message || ctx.t('Charakter konnte nicht entfernt werden.', 'Failed to remove character.'), 'error');
      }
    });
  });

  container.querySelector('form[data-action="quick-bind-me"]')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const input = e.currentTarget.querySelector('input[name="charName"]');
    const name = (input?.value || '').trim();
    if (!name) return;
    try {
      ctx.notify?.(ctx.t(`Suche ${name} live bei PlayNC…`, `Looking up ${name} live on PlayNC…`), 'info');
      const updated = await ctx.api.bindMe({
        name,
        region: ctx.state.settings?.defaultRegion || 'eu'
      });
      ctx.state.myCharacter = updated;
      await ctx.refreshAll();
      ctx.notify?.(
        updated?.armorySynced
          ? ctx.t(`✨ ${updated.name} live synchronisiert!`, `✨ Synced ${updated.name} live!`)
          : (updated?.statusMessage || ctx.t('Charakter verknüpft.', 'Character linked.')),
        updated?.armorySynced ? 'success' : 'warn',
        4000
      );
    } catch (err) {
      ctx.notify?.(err?.message || ctx.t('Sync fehlgeschlagen', 'Sync failed'), 'error');
    }
  });

  container.querySelectorAll('[data-action="toggle-edit-layout"]').forEach(btn => {
    btn.addEventListener('click', () => {
      ctx.state.dashboardEditMode = !ctx.state.dashboardEditMode;
      renderDashboard(container, ctx);
    });
  });

  container.querySelector('[data-action="select-preset"]')?.addEventListener('change', async (e) => {
    const next = applyPresetToSettings(ctx.state.settings, e.target.value);
    await ctx.saveSettings(next, { silent: false, rerender: false });
    renderDashboard(container, ctx);
  });

  container.querySelectorAll('[data-action="move-widget"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const id = btn.dataset.id;
      const dir = Number(btn.dataset.dir);
      const next = structuredClone(ctx.state.settings);
      const ordered = getOrderedWidgets(next);
      const mainList = ordered.filter(w => w.id !== 'shop-tracker');
      const shopEntry = ordered.find(w => w.id === 'shop-tracker');
      const idx = mainList.findIndex(w => w.id === id);
      const swapIdx = idx + dir;
      if (idx < 0 || swapIdx < 0 || swapIdx >= mainList.length) return;
      [mainList[idx], mainList[swapIdx]] = [mainList[swapIdx], mainList[idx]];
      const merged = shopEntry ? [...mainList, shopEntry] : mainList;
      merged.forEach((w, i) => { w.order = i; });
      next.dashboardWidgets = merged;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderDashboard(container, ctx);
    });
  });

  container.querySelectorAll('[data-action="toggle-span"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const id = btn.dataset.id;
      const next = structuredClone(ctx.state.settings);
      const w = next.dashboardWidgets.find(x => x.id === id);
      if (!w) return;
      w.span = w.span === 2 ? 1 : 2;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderDashboard(container, ctx);
    });
  });

  container.querySelectorAll('[data-action="toggle-enabled"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const id = btn.dataset.id;
      const next = structuredClone(ctx.state.settings);
      const w = next.dashboardWidgets.find(x => x.id === id);
      if (!w) return;
      w.enabled = !w.enabled;
      await ctx.saveSettings(next, { silent: true, rerender: false });
      renderDashboard(container, ctx);
    });
  });

  container.querySelectorAll('[data-action="goto-dps"]').forEach(el => el.addEventListener('click', () => ctx.navigate('dps')));
  container.querySelectorAll('[data-action="goto-timers"]').forEach(el => el.addEventListener('click', () => ctx.navigate('timers')));
  container.querySelectorAll('[data-action="goto-checklists"]').forEach(el => el.addEventListener('click', () => ctx.navigate('checklists')));
  container.querySelectorAll('[data-action="goto-servers"]').forEach(el => el.addEventListener('click', () => ctx.navigate('servers')));
  container.querySelectorAll('[data-action="goto-armory"]').forEach(el => el.addEventListener('click', () => ctx.navigate('armory')));
  container.querySelectorAll('[data-action="goto-prebuilder"]').forEach(el => el.addEventListener('click', () => ctx.navigate('prebuilder')));

  container.querySelectorAll('[data-action="inspect-char"]').forEach(btn => {
    btn.addEventListener('click', () => ctx.navigate('armory', {
      characterId: btn.dataset.charId,
      serverId: btn.dataset.serverId || undefined,
      region: btn.dataset.region || undefined
    }));
  });

  container.querySelectorAll('[data-action="quick-sim"]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const running = ctx.state.combat?.mode === 'simulator' && ctx.state.combat?.active;
      try {
        if (running) {
          await ctx.api.stopSim();
          ctx.notify(ctx.t('Simulator gestoppt', 'Simulator stopped'), 'info');
        } else {
          await ctx.api.startSim();
          ctx.notify(ctx.t('Simulator gestartet', 'Simulator started'), 'success');
        }
      } catch (err) {
        ctx.notify(err.message, 'error');
      }
    });
  });

  const checklistHost = container.querySelector('[data-widget-live="checklists"]');
  if (checklistHost) {
    bindChecklistsWidgetInnerEvents(container, checklistHost, ctx);
  }

  // Shop, Odyle Energy & Limits Widget Events (in-place updates without scroll jump)
  const shopHost = container.querySelector('[data-widget-live="shop-tracker"]');
  if (shopHost) {
    bindShopTrackerInnerEvents(container, shopHost, ctx);
  }

  container.querySelector('[data-widget-id="shop-tracker"] .card-header [data-action="shop-toggle-manual"]')?.addEventListener('click', () => {
    showManualShopAdjust = !showManualShopAdjust;
    if (showManualShopAdjust && shopDrawerCollapsed) shopDrawerCollapsed = false;
    renderDashboard(container, ctx);
  });

  container.querySelector('[data-widget-id="shop-tracker"] .card-header [data-action="shop-toggle-collapse"]')?.addEventListener('click', () => {
    shopDrawerCollapsed = !shopDrawerCollapsed;
    renderDashboard(container, ctx);
  });

  container.querySelector('[data-widget-id="shop-tracker"] .card-header [data-action="shop-refresh"]')?.addEventListener('click', (e) => {
    triggerManualShopRefresh(container, ctx, e.currentTarget);
  });

  const handleShopReset = async (cadence, triggerBtn) => {
    if (triggerBtn) triggerBtn.disabled = true;
    try {
      const data = normalizeShopTracker(ctx.state.shopTracker, ctx);
      const payload = {
        characterId: data.characterId,
        cadence,
        lang: getPlayNcLang()
      };
      let updated;
      try {
        updated = await ctx.api.resetShopTracker(payload);
      } catch (firstErr) {
        if (isTransientShopError(firstErr)) {
          await new Promise(r => setTimeout(r, 700));
          updated = await ctx.api.resetShopTracker(payload);
        } else {
          throw firstErr;
        }
      }
      if (updated && (Array.isArray(updated.items) || Array.isArray(updated.entries))) {
        ctx.state.shopTracker = updated;
        ctx.state.shopTrackerStatus = 'ready';
        ctx.state.shopTrackerError = '';
      } else if (typeof ctx.refreshShopTracker === 'function') {
        await ctx.refreshShopTracker({ retries: 1 });
      }
      rerenderShopTrackerInPlace(container, ctx);
      ctx.notify?.(
        cadence === 'daily'
          ? ctx.t('↺ Daily Shop- & Odyle-Limits zurückgesetzt.', '↺ Daily Shop & Odyle limits reset.')
          : ctx.t('↺ Weekly Shop- & Odyle-Limits zurückgesetzt.', '↺ Weekly Shop & Odyle limits reset.'),
        'success',
        2600
      );
    } catch (err) {
      if (isTransientShopError(err)) {
        ctx.notify?.(
          ctx.t('Backend startet gerade neu — Reset bitte in einem Moment erneut versuchen.', 'Backend is restarting — please retry reset in a moment.'),
          'warn',
          3200
        );
      } else {
        ctx.notify?.(err?.message || ctx.t('Reset fehlgeschlagen', 'Reset failed'), 'error');
      }
    } finally {
      if (triggerBtn && triggerBtn.isConnected) triggerBtn.disabled = false;
    }
  };

  container.querySelector('[data-action="shop-reset-daily"]')?.addEventListener('click', (e) => handleShopReset('daily', e.currentTarget));
  container.querySelector('[data-action="shop-reset-weekly"]')?.addEventListener('click', (e) => handleShopReset('weekly', e.currentTarget));
}

export function updateDashboardLive(container, snapshot, ctx) {
  const dpsHost = container.querySelector('[data-widget-live="dps"]');
  if (!dpsHost) return;
  dpsHost.innerHTML = renderDpsWidgetBody(snapshot, ctx);
  dpsHost.querySelectorAll('[data-action="goto-dps"]').forEach(el => {
    el.addEventListener('click', () => ctx.navigate('dps'));
  });

  const simBtn = container.querySelector('[data-widget-id="dps-live"] [data-action="quick-sim"]');
  if (simBtn) {
    const simRunning = snapshot?.mode === 'simulator' && snapshot?.active;
    simBtn.className = `btn btn-xs ${simRunning ? 'btn-danger' : 'btn-success'}`;
    simBtn.textContent = simRunning ? '⏹ Stop' : '▶ Sim';
  }
}

export function tickDashboardTimers(container, ctx) {
  const now = new Date();
  const nowMs = now.getTime();

  const host = container.querySelector('[data-widget-live="timers"]');
  if (host) {
    const timers = ctx.state.timers || [];

    host.querySelectorAll('[data-dash-timer-id]').forEach(el => {
      const tm = timers.find(x => x.id === el.dataset.dashTimerId);
      if (!tm) return;
      const occ = ctx.computeNextOccurrence(tm, now);
      const cdEl = el.querySelector('[data-dash-timer-cd]');
      const barEl = el.querySelector('[data-dash-timer-bar]');
      if (cdEl) {
        cdEl.textContent = occ.isActive ? `LIVE · ${occ.formattedCountdown}` : occ.formattedCountdown;
        cdEl.style.color = occ.isActive ? '#4ade80' : 'var(--text-primary)';
      }
      if (barEl) {
        barEl.style.width = `${occ.progressPercent.toFixed(1)}%`;
      }
    });
  }

  // Tick Daily (07:00 UTC) & Weekly (Wed 07:00 UTC) Shop Reset countdowns live
  const dailyEl = container.querySelector('[data-shop-reset-daily]');
  const weeklyEl = container.querySelector('[data-shop-reset-weekly]');
  if (dailyEl || weeklyEl) {
    const raw = ctx.state.shopTracker;
    if (dailyEl) {
      const sec = resolveResetSeconds(raw?.nextDailyResetUtc || raw?.dailyResetUtc, computeNextDailyResetMs(nowMs), nowMs);
      dailyEl.textContent = formatCountdown(sec);
    }
    if (weeklyEl) {
      const sec = resolveResetSeconds(raw?.nextWeeklyResetUtc || raw?.weeklyResetUtc, computeNextWeeklyResetMs(nowMs), nowMs);
      weeklyEl.textContent = formatCountdown(sec);
    }
  }
}
