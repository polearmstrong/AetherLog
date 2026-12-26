// AetherLog v7.18 — Dedicated Aion 2 Shop Rotation Showcase & Limits/Odyle Hub
// Authentic Winter Atelier (Skin Sets with Clickable Set Piece Inspector, Weapons/Wings/Pets,
// Single Skins, Emotes), Season 2 Event Shop, PlayNC auto-owned detection, persistent Owned /
// Sold Out / Wishlist flags, live rotation countdowns, and integrated Limits & Odyle 1-click
// checkoff with 100% verified PlayNC CDN in-game icons — 100% DE/EN.

const PLAYNC_CDN_BASE = 'https://assets.playnccdn.com/static-aion2-gamedata/resources/';

const ui = {
  activeTab: 'atelier',      // atelier | event | limits
  subCategory: 'all',        // all | skin-sets | weapons-wings-pets | single-skins | emotes
  statusFilter: 'all',       // all | not-owned | owned | wishlist | event
  searchQuery: '',
  limitsFilter: 'all',       // all | open | energy | nightmare | abyss | shugo | supply | custom
  inspectItemId: null,       // currently opened Skin Set Inspector modal itemId
  rotationData: null,
  loading: false,
  error: '',
  pendingItemIds: new Set(),
  pendingLimitIds: new Set(),
  pendingLimitCats: new Set(),
  lastLang: null
};

let countdownIntervalId = null;
let modalKeyHandler = null;

const LIMIT_CATEGORIES = [
  { id: 'energy', iconFile: 'Icon_Item_Odenergy_A_001.png', color: '#38bdf8', de: 'Odyle / Odella-Energie & Crafting', en: 'Odyle / Odella Energy & Crafting', shortDe: 'Energie', shortEn: 'Energy' },
  { id: 'nightmare', iconFile: 'Icon_Ticket_Entrance_BossChallenge_001.png', color: '#a78bfa', de: 'Nightmare Shop', en: 'Nightmare Shop', shortDe: 'Nightmare', shortEn: 'Nightmare' },
  { id: 'abyss', iconFile: 'Icon_Equip_EB_EmblemD_MI_abyssshop_L_u_003.png', color: '#f43f5e', de: 'Abyss Trade Shop', en: 'Abyss Trade Shop', shortDe: 'Abyss', shortEn: 'Abyss' },
  { id: 'shugo', iconFile: 'Icon_Currency_Treasure_Key_Legend_004.png', color: '#f59e0b', de: 'Shugo Festival & Schlüssel', en: 'Shugo Festival & Keys', shortDe: 'Shugo', shortEn: 'Shugo' },
  { id: 'supply', iconFile: 'Icon_Item_QuestScroll_A_001.png', color: '#2dd4bf', de: 'Befehle, Versorgung & Legion', en: 'Commands, Supply & Legion', shortDe: 'Versorgung', shortEn: 'Supply' },
  { id: 'custom', iconFile: 'Icon_Currency_Box_Normal_Legend_01.png', color: '#94a3b8', de: 'Eigene Limits', en: 'Custom Limits', shortDe: 'Eigene', shortEn: 'Custom' }
];

const LIMIT_ITEM_ICON_FALLBACKS = {
  'shop-energy-morph-char': 'Icon_Recipe_Conversion_001.png',
  'shop-energy-morph-server': 'Icon_Item_Odenergy_A_002.png',
  'shop-energy-wind-breeze': 'Icon_Item_Odenergy_A_001.png',
  'shop-energy-daily-cap': 'Icon_Item_Odenergy_A_001.png',
  'shop-nightmare-stigma': 'Icon_StigmaShard.png',
  'shop-nightmare-daevanion': 'Icon_Item_Usable_Potion_Skillpoint_004.png',
  'shop-nightmare-soul-codex': 'Icon_Item_Currency_Soulbind_Retry_A_001.png',
  'shop-nightmare-attempts': 'Icon_Ticket_Entrance_BossChallenge_001.png',
  'shop-abyss-stigma': 'Icon_StigmaShard.png',
  'shop-abyss-potential': 'Icon_Item_Usable_Enchant_Surpass_A_004.png',
  'shop-abyss-manastones': 'Icon_Item_Usable_Enchant_MagicStone_Abyss_A_r_001.png',
  'shop-abyss-soulstones': 'Icon_Item_Usable_Enchant_SoulStone_Abyss_A_r_001.png',
  'shop-shugo-stigma': 'Icon_StigmaShard.png',
  'shop-shugo-soul-crystals': 'Icon_Item_Soulcrystal_All.png',
  'shop-shugo-keys': 'Icon_Currency_Treasure_Key_Legend_004.png',
  'shop-shugo-dim-keys': 'Icon_Currency_Treasure_Key_Legend_002.png',
  'shop-supply-command-scrolls': 'Icon_Item_QuestScroll_A_001.png',
  'shop-supply-duty-missions': 'Icon_Item_QuestScroll_A_001.png',
  'shop-supply-requests': 'Icon_Currency_Box_AchievementGroup_step_4.png'
};

const TAB_ICON_FILES = {
  atelier: 'Icon_GM_Xmas_06_Torso.png',
  event: 'Icon_Season2.png',
  limits: 'Icon_Item_Odenergy_A_001.png'
};

function sanitizePlayNcIconUrl(url) {
  if (!url) return '';
  let s = String(url).trim();
  if (!s) return '';
  if (/fizz-download\.playnccdn\.com/i.test(s)) return '';
  s = s.replace(/\/resources\/Item\/ETC\//i, '/resources/');
  if (!s.toLowerCase().startsWith(PLAYNC_CDN_BASE.toLowerCase())) return '';
  return s;
}

function resolveLimitCategoryIconUrl(catId, data) {
  const fromApi = data?.limitsIcons?.categories?.[catId];
  const safeApi = sanitizePlayNcIconUrl(fromApi);
  if (safeApi) return safeApi;
  const found = LIMIT_CATEGORIES.find((c) => c.id === catId);
  return PLAYNC_CDN_BASE + (found?.iconFile || 'Icon_Currency_Box_Normal_Legend_01.png');
}

function resolveLimitItemIconUrl(item, catId, data) {
  const fromItem = sanitizePlayNcIconUrl(item?.iconUrl);
  if (fromItem) return fromItem;
  const fromApi = sanitizePlayNcIconUrl(data?.limitsIcons?.items?.[item?.id]);
  if (fromApi) return fromApi;
  const fallbackFile = LIMIT_ITEM_ICON_FALLBACKS[item?.id];
  if (fallbackFile) return PLAYNC_CDN_BASE + fallbackFile;
  return resolveLimitCategoryIconUrl(catId, data);
}

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function getLang(ctx) {
  const raw = (typeof window !== 'undefined' && window.__aetherLang)
    || ctx?.state?.settings?.language
    || 'de';
  return String(raw).toLowerCase().startsWith('en') ? 'en' : 'de';
}

function getT(ctx) {
  if (typeof ctx?.t === 'function') return ctx.t;
  const isEn = getLang(ctx) === 'en';
  return (de, en) => (isEn ? (en ?? de) : de);
}

function ensureScopedStyles() {
  if (typeof document === 'undefined' || document.getElementById('a2-shop-rot-styles')) return;
  const style = document.createElement('style');
  style.id = 'a2-shop-rot-styles';
  style.textContent = `
    .sr-hero-banner {
      position: relative;
      border-radius: 14px;
      padding: 1.05rem 1.2rem;
      margin-bottom: 0.9rem;
      overflow: hidden;
      border: 1px solid rgba(245, 158, 11, 0.34);
      background:
        radial-gradient(ellipse at 12% 0%, rgba(239, 68, 68, 0.16), transparent 58%),
        radial-gradient(ellipse at 88% 100%, rgba(56, 189, 248, 0.14), transparent 55%),
        linear-gradient(135deg, rgba(16, 22, 38, 0.96) 0%, rgba(10, 14, 26, 0.98) 100%);
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.08), 0 12px 30px rgba(0, 0, 0, 0.36);
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      flex-wrap: wrap;
    }
    .sr-hero-banner.is-event {
      border-color: rgba(56, 189, 248, 0.42);
      background:
        radial-gradient(ellipse at 10% 0%, rgba(245, 158, 11, 0.18), transparent 58%),
        radial-gradient(ellipse at 92% 95%, rgba(129, 140, 248, 0.18), transparent 55%),
        linear-gradient(135deg, rgba(18, 22, 40, 0.96) 0%, rgba(10, 14, 26, 0.98) 100%);
    }
    .sr-hero-left {
      display: flex;
      align-items: center;
      gap: 0.95rem;
      min-width: 240px;
      flex: 1;
    }
    .sr-hero-icon-frame {
      width: 66px;
      height: 66px;
      border-radius: 14px;
      flex-shrink: 0;
      display: grid;
      place-items: center;
      background: radial-gradient(circle at 50% 35%, rgba(245, 158, 11, 0.24), rgba(10, 14, 24, 0.95));
      border: 1px solid rgba(251, 191, 36, 0.45);
      box-shadow: 0 8px 22px rgba(0, 0, 0, 0.45);
      overflow: hidden;
    }
    .sr-hero-icon-frame img {
      width: 56px;
      height: 56px;
      object-fit: contain;
      border-radius: 10px;
    }
    .sr-hero-kicker {
      display: inline-flex;
      align-items: center;
      gap: 0.38rem;
      font-size: 0.67rem;
      font-weight: 800;
      letter-spacing: 0.08em;
      text-transform: uppercase;
      color: #fde68a;
      margin-bottom: 0.2rem;
    }
    .sr-hero-title {
      font-size: 1.12rem;
      font-weight: 800;
      color: var(--text-primary);
      line-height: 1.22;
      margin: 0;
    }
    .sr-hero-sub {
      font-size: 0.78rem;
      color: var(--text-secondary);
      margin-top: 0.22rem;
    }
    .sr-hero-right {
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      gap: 0.48rem;
    }
    .sr-tabs-bar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.65rem;
      flex-wrap: wrap;
      margin-bottom: 0.72rem;
      padding: 0.36rem;
      border-radius: 12px;
      background: rgba(var(--surface-rgb), 0.85);
      border: 1px solid var(--border-subtle);
    }
    .sr-tab-group {
      display: flex;
      align-items: center;
      gap: 0.35rem;
      flex-wrap: wrap;
    }
    .sr-tab-btn {
      display: inline-flex;
      align-items: center;
      gap: 0.42rem;
      padding: 0.46rem 0.88rem;
      border-radius: 9px;
      border: 1px solid transparent;
      background: transparent;
      color: var(--text-secondary);
      font-size: 0.82rem;
      font-weight: 700;
      cursor: pointer;
      transition: all 0.16s ease;
    }
    .sr-tab-btn:hover {
      color: var(--text-primary);
      background: rgba(148, 163, 184, 0.09);
    }
    .sr-tab-btn.active {
      color: #fff;
      background: rgba(var(--accent-rgb), 0.2);
      border-color: rgba(var(--accent-rgb), 0.55);
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.12);
    }
    .sr-tab-count {
      font-family: var(--font-mono);
      font-size: 0.69rem;
      padding: 1px 6px;
      border-radius: 999px;
      background: rgba(148, 163, 184, 0.14);
      color: var(--text-primary);
    }
    .sr-tab-count.is-free {
      background: rgba(34, 197, 94, 0.22);
      color: #86efac;
      border: 1px solid rgba(34, 197, 94, 0.45);
    }
    .sr-controls-bar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.6rem;
      flex-wrap: wrap;
      margin-bottom: 0.8rem;
    }
    .sr-pill-row {
      display: flex;
      align-items: center;
      gap: 0.32rem;
      flex-wrap: wrap;
    }
    .sr-pill {
      display: inline-flex;
      align-items: center;
      gap: 0.32rem;
      padding: 0.3rem 0.66rem;
      border-radius: 999px;
      border: 1px solid var(--border-subtle);
      background: rgba(var(--surface-2-rgb), 0.72);
      color: var(--text-secondary);
      font-size: 0.75rem;
      font-weight: 600;
      cursor: pointer;
      transition: all 0.15s ease;
    }
    .sr-pill:hover {
      color: var(--text-primary);
      border-color: rgba(var(--accent-rgb), 0.45);
    }
    .sr-pill.active {
      color: #fff;
      background: rgba(var(--accent-rgb), 0.22);
      border-color: rgba(var(--accent-rgb), 0.6);
    }
    .sr-search-input {
      min-width: 220px;
      flex: 0 1 280px;
      padding: 0.38rem 0.72rem;
      border-radius: 9px;
      border: 1px solid var(--border-subtle);
      background: rgba(7, 10, 18, 0.8);
      color: var(--text-primary);
      font-size: 0.79rem;
      outline: none;
      transition: border-color 0.15s ease;
    }
    .sr-search-input:focus {
      border-color: rgba(var(--accent-rgb), 0.65);
    }
    .sr-card-rarity-dot {
      position: absolute;
      top: 9px;
      left: 9px;
      z-index: 3;
      padding: 2px 7px;
      border-radius: 999px;
      font-size: 0.63rem;
      font-weight: 800;
      letter-spacing: 0.04em;
      text-transform: uppercase;
      background: rgba(7, 10, 18, 0.76);
      backdrop-filter: blur(6px);
      border: 1px solid rgba(148, 163, 184, 0.26);
      color: var(--text-secondary);
    }
    .sr-card-rarity-dot.r-heroic { color: #fca5a5; border-color: rgba(239, 68, 68, 0.55); background: rgba(239, 68, 68, 0.16); }
    .sr-card-rarity-dot.r-unique { color: #fde68a; border-color: rgba(245, 158, 11, 0.55); background: rgba(245, 158, 11, 0.15); }
    .sr-card-rarity-dot.r-special { color: #7dd3fc; border-color: rgba(56, 189, 248, 0.52); background: rgba(56, 189, 248, 0.14); }
    .sr-card-rarity-dot.r-rare { color: #93c5fd; border-color: rgba(96, 165, 250, 0.48); background: rgba(96, 165, 250, 0.14); }
    .sr-art-emblem {
      width: 64px;
      height: 64px;
      border-radius: 14px;
      display: grid;
      place-items: center;
      border: 1px solid rgba(148, 163, 184, 0.24);
      background: radial-gradient(circle at 50% 30%, rgba(var(--accent-rgb), 0.22), rgba(9, 13, 22, 0.92));
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.09), 0 6px 18px rgba(0, 0, 0, 0.45);
      transition: transform 0.22s ease;
    }
    .a2-shop-card:hover .sr-art-emblem {
      transform: scale(1.07);
    }
    .sr-art-emblem.r-heroic { border-color: rgba(239, 68, 68, 0.52); background: radial-gradient(circle at 50% 30%, rgba(239, 68, 68, 0.24), rgba(14, 10, 18, 0.95)); }
    .sr-art-emblem.r-unique { border-color: rgba(245, 158, 11, 0.52); background: radial-gradient(circle at 50% 30%, rgba(245, 158, 11, 0.22), rgba(16, 14, 10, 0.95)); }
    .sr-art-emblem.r-special { border-color: rgba(56, 189, 248, 0.5); background: radial-gradient(circle at 50% 30%, rgba(56, 189, 248, 0.22), rgba(10, 16, 26, 0.95)); }
    .sr-art-emblem.r-rare { border-color: rgba(96, 165, 250, 0.46); background: radial-gradient(circle at 50% 30%, rgba(96, 165, 250, 0.2), rgba(10, 15, 26, 0.95)); }
    .sr-item-name {
      font-size: 0.84rem;
      font-weight: 750;
      color: var(--text-primary);
      line-height: 1.28;
      display: -webkit-box;
      -webkit-line-clamp: 2;
      -webkit-box-orient: vertical;
      overflow: hidden;
      min-height: 2.15em;
    }
    .sr-meta-row {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.35rem;
      flex-wrap: wrap;
      font-size: 0.7rem;
      color: var(--text-secondary);
    }
    .sr-limit-chip {
      font-family: var(--font-mono);
      font-size: 0.67rem;
      padding: 1px 6px;
      border-radius: 6px;
      background: rgba(148, 163, 184, 0.1);
      border: 1px solid rgba(148, 163, 184, 0.18);
      color: var(--text-secondary);
    }
    .sr-price-row {
      display: flex;
      align-items: baseline;
      justify-content: space-between;
      gap: 0.4rem;
      margin-top: auto;
      padding-top: 0.25rem;
    }
    .sr-price-quna { color: #7dd3fc !important; }
    .sr-price-free { color: #4ade80 !important; }
    .sr-earned-tag {
      font-family: var(--font-mono);
      font-size: 0.68rem;
      color: var(--text-muted);
    }
    .sr-card-actions {
      display: grid;
      grid-template-columns: 1fr 1fr auto;
      gap: 0.3rem;
      padding-top: 0.45rem;
      border-top: 1px solid rgba(148, 163, 184, 0.11);
    }
    .sr-act-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      gap: 0.25rem;
      padding: 0.32rem 0.42rem;
      border-radius: 7px;
      border: 1px solid var(--border-subtle);
      background: rgba(15, 23, 42, 0.68);
      color: var(--text-secondary);
      font-size: 0.7rem;
      font-weight: 700;
      cursor: pointer;
      transition: all 0.14s ease;
    }
    .sr-act-btn:hover {
      color: var(--text-primary);
      border-color: rgba(148, 163, 184, 0.35);
      background: rgba(30, 41, 59, 0.85);
    }
    .sr-act-btn.is-owned-active {
      background: rgba(20, 184, 166, 0.22);
      border-color: rgba(45, 212, 191, 0.62);
      color: #5eead4;
    }
    .sr-act-btn.is-soldout-active {
      background: rgba(239, 68, 68, 0.22);
      border-color: rgba(248, 113, 113, 0.62);
      color: #fca5a5;
    }
    .sr-act-btn.is-wish-active {
      background: rgba(245, 158, 11, 0.22);
      border-color: rgba(251, 191, 36, 0.65);
      color: #fde68a;
    }
    .sr-sync-banner {
      display: flex;
      align-items: flex-start;
      gap: 0.65rem;
      padding: 0.72rem 0.9rem;
      border-radius: 11px;
      background: rgba(56, 189, 248, 0.08);
      border: 1px solid rgba(56, 189, 248, 0.28);
      color: var(--text-secondary);
      font-size: 0.77rem;
      line-height: 1.45;
      margin-bottom: 0.82rem;
    }
    .sr-limits-cat {
      border-radius: 12px;
      background: rgba(var(--surface-rgb), 0.82);
      border: 1px solid var(--border-subtle);
      padding: 0.72rem 0.82rem;
      margin-bottom: 0.72rem;
    }
    .sr-limits-cat-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.6rem;
      flex-wrap: wrap;
      margin-bottom: 0.55rem;
      padding-bottom: 0.42rem;
      border-bottom: 1px solid rgba(148, 163, 184, 0.1);
    }
    .sr-limits-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(270px, 1fr));
      gap: 0.55rem;
    }
    .sr-limit-card {
      display: flex;
      flex-direction: column;
      gap: 0.36rem;
      padding: 0.6rem 0.7rem;
      border-radius: 10px;
      background: rgba(var(--surface-2-rgb), 0.78);
      border: 1px solid var(--border-subtle);
      transition: border-color 0.15s ease, opacity 0.15s ease;
    }
    .sr-limit-card.is-done {
      border-color: rgba(34, 197, 94, 0.42);
      background: rgba(20, 83, 45, 0.14);
    }
    .sr-limit-bar {
      height: 5px;
      border-radius: 999px;
      background: rgba(148, 163, 184, 0.15);
      overflow: hidden;
    }
    .sr-limit-bar-fill {
      height: 100%;
      border-radius: 999px;
      transition: width 0.2s ease;
    }
    .sr-ribbon-stack {
      position: absolute;
      top: 9px;
      right: 9px;
      z-index: 3;
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      gap: 4px;
    }
    .sr-ribbon-stack .a2-shop-ribbon {
      position: static;
    }
    .sr-tab-icon {
      width: 18px;
      height: 18px;
      object-fit: contain;
      border-radius: 4px;
      flex-shrink: 0;
    }
    .sr-pill-icon {
      width: 16px;
      height: 16px;
      object-fit: contain;
      border-radius: 4px;
      flex-shrink: 0;
    }
    .sr-cat-icon-frame {
      width: 30px;
      height: 30px;
      border-radius: 8px;
      display: grid;
      place-items: center;
      flex-shrink: 0;
      background: rgba(9, 13, 24, 0.9);
      border: 1px solid rgba(148, 163, 184, 0.25);
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.08);
      overflow: hidden;
    }
    .sr-cat-icon-frame img {
      width: 24px;
      height: 24px;
      object-fit: contain;
    }
    .sr-limit-row-head {
      display: flex;
      align-items: flex-start;
      gap: 0.58rem;
    }
    .sr-limit-icon-frame {
      width: 38px;
      height: 38px;
      border-radius: 9px;
      flex-shrink: 0;
      display: grid;
      place-items: center;
      background: radial-gradient(circle at 50% 30%, rgba(56, 189, 248, 0.16), rgba(9, 13, 24, 0.96));
      border: 1px solid rgba(148, 163, 184, 0.26);
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.08), 0 4px 10px rgba(0, 0, 0, 0.35);
      overflow: hidden;
    }
    .sr-limit-icon-frame img {
      width: 32px;
      height: 32px;
      object-fit: contain;
      border-radius: 6px;
    }
    .sr-card-inspectable {
      cursor: pointer;
    }
    .sr-card-inspectable:hover {
      border-color: rgba(251, 191, 36, 0.62);
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.12), 0 14px 34px rgba(0, 0, 0, 0.48), 0 0 0 1px rgba(251, 191, 36, 0.2);
    }
    .sr-inspect-badge {
      position: absolute;
      left: 9px;
      bottom: 8px;
      z-index: 3;
      display: inline-flex;
      align-items: center;
      gap: 0.28rem;
      padding: 2px 8px;
      border-radius: 999px;
      font-size: 0.64rem;
      font-weight: 750;
      color: #fde68a;
      background: rgba(15, 23, 42, 0.86);
      border: 1px solid rgba(251, 191, 36, 0.46);
      backdrop-filter: blur(6px);
      transition: background 0.15s ease, transform 0.15s ease;
    }
    .sr-card-inspectable:hover .sr-inspect-badge {
      background: rgba(245, 158, 11, 0.26);
      transform: translateY(-1px);
    }
    .a2-shop-card.is-emote .a2-shop-card-art {
      background:
        radial-gradient(circle at 50% 42%, rgba(45, 212, 191, 0.22), rgba(15, 28, 36, 0.94) 68%),
        linear-gradient(180deg, rgba(16, 26, 36, 0.98) 0%, rgba(9, 15, 24, 0.99) 100%);
    }
    .a2-shop-card.is-emote .a2-shop-card-art img {
      width: 92px;
      height: 92px;
      object-fit: contain;
      filter: drop-shadow(0 6px 14px rgba(0, 0, 0, 0.5));
    }
    .sr-modal-backdrop {
      position: fixed;
      inset: 0;
      z-index: 9999;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 1.1rem;
      background: rgba(4, 7, 15, 0.78);
      backdrop-filter: blur(8px);
      animation: srModalFadeIn 0.16s ease-out;
    }
    @keyframes srModalFadeIn {
      from { opacity: 0; }
      to { opacity: 1; }
    }
    .sr-modal-dialog {
      width: min(860px, 100%);
      max-height: 88vh;
      overflow-y: auto;
      border-radius: 16px;
      border: 1px solid rgba(251, 191, 36, 0.36);
      background:
        radial-gradient(ellipse at 12% 0%, rgba(239, 68, 68, 0.14), transparent 52%),
        radial-gradient(ellipse at 92% 0%, rgba(56, 189, 248, 0.14), transparent 52%),
        linear-gradient(180deg, rgba(16, 22, 38, 0.99) 0%, rgba(9, 13, 24, 0.99) 100%);
      box-shadow: 0 28px 80px rgba(0, 0, 0, 0.72), inset 0 1px 0 rgba(255, 255, 255, 0.08);
      color: var(--text-primary);
    }
    .sr-modal-banner {
      display: flex;
      align-items: flex-start;
      justify-content: space-between;
      gap: 1rem;
      flex-wrap: wrap;
      padding: 1.1rem 1.25rem;
      border-bottom: 1px solid rgba(148, 163, 184, 0.15);
      background: rgba(10, 14, 26, 0.55);
    }
    .sr-modal-hero {
      display: flex;
      align-items: center;
      gap: 0.9rem;
      flex: 1;
      min-width: 240px;
    }
    .sr-modal-hero-icon {
      width: 72px;
      height: 72px;
      border-radius: 14px;
      flex-shrink: 0;
      display: grid;
      place-items: center;
      background: radial-gradient(circle at 50% 30%, rgba(239, 68, 68, 0.24), rgba(10, 14, 24, 0.95));
      border: 1px solid rgba(251, 191, 36, 0.5);
      box-shadow: 0 8px 24px rgba(0, 0, 0, 0.45);
      overflow: hidden;
    }
    .sr-modal-hero-icon.r-unique {
      background: radial-gradient(circle at 50% 30%, rgba(245, 158, 11, 0.24), rgba(10, 14, 24, 0.95));
      border-color: rgba(245, 158, 11, 0.55);
    }
    .sr-modal-hero-icon img {
      width: 60px;
      height: 60px;
      object-fit: contain;
      border-radius: 10px;
    }
    .sr-modal-close {
      width: 34px;
      height: 34px;
      border-radius: 9px;
      border: 1px solid rgba(148, 163, 184, 0.26);
      background: rgba(15, 23, 42, 0.8);
      color: var(--text-secondary);
      font-size: 1rem;
      font-weight: 700;
      cursor: pointer;
      display: grid;
      place-items: center;
      transition: all 0.14s ease;
    }
    .sr-modal-close:hover {
      color: #fff;
      border-color: rgba(248, 113, 113, 0.55);
      background: rgba(239, 68, 68, 0.22);
    }
    .sr-modal-body {
      padding: 1.05rem 1.25rem 1.25rem;
    }
    .sr-modal-section-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.6rem;
      flex-wrap: wrap;
      margin-bottom: 0.78rem;
    }
    .sr-modal-pieces-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(245px, 1fr));
      gap: 0.68rem;
    }
    .sr-modal-pieces-grid.is-single {
      grid-template-columns: 1fr;
    }
    .sr-piece-card {
      display: flex;
      align-items: flex-start;
      gap: 0.72rem;
      padding: 0.72rem 0.8rem;
      border-radius: 12px;
      background: rgba(15, 23, 42, 0.72);
      border: 1px solid rgba(148, 163, 184, 0.22);
      transition: border-color 0.15s ease, transform 0.15s ease;
    }
    .sr-piece-card:hover {
      transform: translateY(-1px);
    }
    .sr-piece-card.r-heroic {
      border-color: rgba(239, 68, 68, 0.45);
      background: linear-gradient(135deg, rgba(239, 68, 68, 0.1), rgba(15, 23, 42, 0.84));
    }
    .sr-piece-card.r-unique {
      border-color: rgba(245, 158, 11, 0.45);
      background: linear-gradient(135deg, rgba(245, 158, 11, 0.1), rgba(15, 23, 42, 0.84));
    }
    .sr-piece-card.r-special {
      border-color: rgba(56, 189, 248, 0.45);
      background: linear-gradient(135deg, rgba(56, 189, 248, 0.1), rgba(15, 23, 42, 0.84));
    }
    .sr-piece-card.is-owned {
      box-shadow: inset 0 0 0 1px rgba(45, 212, 191, 0.42);
    }
    .sr-piece-icon {
      width: 54px;
      height: 54px;
      border-radius: 11px;
      flex-shrink: 0;
      display: grid;
      place-items: center;
      background: rgba(7, 10, 18, 0.92);
      border: 1px solid rgba(148, 163, 184, 0.28);
      overflow: hidden;
    }
    .sr-piece-card.r-heroic .sr-piece-icon { border-color: rgba(239, 68, 68, 0.58); }
    .sr-piece-card.r-unique .sr-piece-icon { border-color: rgba(245, 158, 11, 0.58); }
    .sr-piece-card.r-special .sr-piece-icon { border-color: rgba(56, 189, 248, 0.58); }
    .sr-piece-icon img {
      width: 46px;
      height: 46px;
      object-fit: contain;
      border-radius: 8px;
    }
    .sr-piece-slot-badge {
      display: inline-flex;
      align-items: center;
      padding: 1px 7px;
      border-radius: 6px;
      font-size: 0.66rem;
      font-weight: 700;
      background: rgba(148, 163, 184, 0.14);
      border: 1px solid rgba(148, 163, 184, 0.24);
      color: #e2e8f0;
    }
  `;
  document.head.appendChild(style);
}

function getSlotSvg(slotKey, rarity) {
  const colorMap = {
    heroic: '#f87171',
    unique: '#fbbf24',
    special: '#7dd3fc',
    rare: '#93c5fd',
    common: '#cbd5e1'
  };
  const stroke = colorMap[String(rarity || 'special').toLowerCase()] || '#7dd3fc';
  switch (slotKey) {
    case 'set':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><path d="M8 4 5 7l2 3 1-1v11h8V9l1 1 2-3-3-3-2 2h-4L8 4Z"/><path d="M12 6v14"/><path d="M9 11h6"/></svg>`;
    case 'weapon':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><path d="M14.5 17.5 3 6V3h3l11.5 11.5"/><path d="M13 19l6-6"/><path d="M16 16l4 4"/><path d="M19 21l2-2"/></svg>`;
    case 'wings':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><path d="M12 12C9.5 7 5 5 2 6c1 4.5 3 7.5 6 8.5-1.5 1-3 1.5-4.5 1.5 2 2.5 5 3 8.5 1"/><path d="M12 12c2.5-5 7-7 10-6-1 4.5-3 7.5-6 8.5 1.5 1 3 1.5 4.5 1.5-2 2.5-5 3-8.5 1"/></svg>`;
    case 'pet':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="8" r="3.5"/><circle cx="12" cy="16" r="5"/><path d="M9 5h6"/><path d="M10 3h4v2h-4z"/><circle cx="11" cy="7.5" r=".5" fill="${stroke}"/><circle cx="13" cy="7.5" r=".5" fill="${stroke}"/><path d="M8.5 11.5h7"/></svg>`;
    case 'necklace':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><path d="M6 4c0 5 2.7 9 6 9s6-4 6-9"/><path d="m12 13 3 4-3 4-3-4 3-4Z"/></svg>`;
    case 'earrings':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><circle cx="8" cy="7" r="2.2"/><path d="m8 9.5 2.2 4.5L8 18.5 5.8 14 8 9.5Z"/><circle cx="16" cy="7" r="2.2"/><path d="m16 9.5 2.2 4.5L16 18.5 13.8 14 16 9.5Z"/></svg>`;
    case 'helm':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><path d="M5 16a7 7 0 0 1 14 0"/><rect x="3.5" y="16" width="17" height="3" rx="1.5"/><circle cx="12" cy="6.5" r="2"/></svg>`;
    case 'emote':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><path d="m12 3 1.8 4.7L18.5 9.5l-4.7 1.8L12 16l-1.8-4.7L5.5 9.5l4.7-1.8L12 3Z"/><path d="M19 15l.9 2.1L22 18l-2.1.9L19 21l-.9-2.1L16 18l2.1-.9L19 15Z"/><path d="M5 15l.7 1.6L7.3 17.3l-1.6.7L5 19.6l-.7-1.6-1.6-.7 1.6-.7L5 15Z"/></svg>`;
    case 'starter':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="8" width="18" height="12" rx="2"/><path d="M12 8v12"/><path d="M3 12h18"/><path d="M12 8c-1.5-2.5-4.5-3-5.2-1.4-.6 1.3.7 2.4 5.2 1.4Z"/><path d="M12 8c1.5-2.5 4.5-3 5.2-1.4.6 1.3-.7 2.4-5.2 1.4Z"/></svg>`;
    case 'coin':
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="8.5"/><circle cx="12" cy="12" r="5.5"/><path d="m12 8.5 1.1 2.4 2.4 1.1-2.4 1.1-1.1 2.4-1.1-2.4-2.4-1.1 2.4-1.1L12 8.5Z"/></svg>`;
    default:
      return `<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="1.65"><rect x="4" y="4" width="16" height="16" rx="4"/><path d="M12 8v8M8 12h8"/></svg>`;
  }
}

function formatCountdown(targetIso) {
  if (!targetIso) return '--:--:--';
  const targetMs = Date.parse(targetIso);
  if (!Number.isFinite(targetMs)) return '--:--:--';
  const sec = Math.max(0, Math.floor((targetMs - Date.now()) / 1000));
  const d = Math.floor(sec / 86400);
  const h = Math.floor((sec % 86400) / 3600);
  const m = Math.floor((sec % 3600) / 60);
  const s = sec % 60;
  if (d > 0) {
    return `${d}d ${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
  }
  return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
}

async function fetchRotationApi(ctx, lang) {
  if (typeof ctx?.api?.getShopRotation === 'function') {
    return await ctx.api.getShopRotation({ lang });
  }
  const res = await fetch(`/api/shop-rotation?lang=${encodeURIComponent(lang)}`);
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return await res.json();
}

async function toggleRotationApi(ctx, payload) {
  if (typeof ctx?.api?.toggleShopRotationItem === 'function') {
    return await ctx.api.toggleShopRotationItem(payload);
  }
  const res = await fetch('/api/shop-rotation/toggle', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return await res.json();
}

async function completeLimitsCategoryApi(ctx, payload) {
  if (typeof ctx?.api?.completeShopTrackerCategory === 'function') {
    return await ctx.api.completeShopTrackerCategory(payload);
  }
  const res = await fetch('/api/shop-tracker/category-complete', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return await res.json();
}

function startCountdownLoop(container) {
  if (countdownIntervalId) {
    clearInterval(countdownIntervalId);
    countdownIntervalId = null;
  }
  countdownIntervalId = setInterval(() => {
    if (!container || !container.isConnected) {
      clearInterval(countdownIntervalId);
      countdownIntervalId = null;
      return;
    }
    container.querySelectorAll('[data-rot-countdown]').forEach((el) => {
      const iso = el.getAttribute('data-rot-countdown');
      if (iso) el.textContent = formatCountdown(iso);
    });
  }, 1000);
}

function renderItemVisual(item) {
  const rSlug = String(item.rarity || 'special').toLowerCase();
  const svg = getSlotSvg(item.slotKey, item.rarity);
  const safeUrl = sanitizePlayNcIconUrl(item.iconUrl);
  if (safeUrl) {
    return `
      <img src="${esc(safeUrl)}" alt="${esc(item.name)}"
           onerror="this.style.display='none'; if(this.nextElementSibling) this.nextElementSibling.style.display='grid';" />
      <div class="sr-art-emblem r-${esc(rSlug)}" style="display:none;">${svg}</div>
    `;
  }
  return `<div class="sr-art-emblem r-${esc(rSlug)}">${svg}</div>`;
}

function renderFeaturedBanner(data, ctx) {
  const t = getT(ctx);
  if (ui.activeTab === 'limits') return '';
  const items = Array.isArray(data?.items) ? data.items : [];
  const featuredItem = ui.activeTab === 'event'
    ? (items.find((x) => x.tab === 'event' && x.featured) || items.find((x) => x.tab === 'event'))
    : (items.find((x) => x.tab === 'atelier' && x.featured) || items[0]);

  if (!featuredItem) return '';

  const isEvent = ui.activeTab === 'event';
  const endsIso = isEvent ? data?.timers?.eventRotationEndsUtc : data?.timers?.atelierRotationEndsUtc;
  const busy = ui.pendingItemIds.has(featuredItem.id);
  const safeHeroIcon = sanitizePlayNcIconUrl(featuredItem.iconUrl);
  const inspectable = Array.isArray(featuredItem.pieces) && featuredItem.pieces.length > 0;

  return `
    <div class="sr-hero-banner ${isEvent ? 'is-event' : ''}">
      <div class="sr-hero-left" ${inspectable ? `data-inspect-set="${esc(featuredItem.id)}" style="cursor:pointer;"` : ''}>
        <div class="sr-hero-icon-frame">
          ${safeHeroIcon
            ? `<img src="${esc(safeHeroIcon)}" alt="${esc(featuredItem.name)}" onerror="this.style.display='none'; this.nextElementSibling.style.display='grid';" /><span style="display:none;place-items:center;">${getSlotSvg(featuredItem.slotKey, featuredItem.rarity)}</span>`
            : getSlotSvg(featuredItem.slotKey, featuredItem.rarity)}
        </div>
        <div>
          <div class="sr-hero-kicker">
            <span>${isEvent ? t('SAISON 2 EVENT-HIGHLIGHT', 'SEASON 2 EVENT FEATURED') : t('AKTUELLES ATELIER-HIGHLIGHT', 'CURRENT ATELIER FEATURED')}</span>
            ${featuredItem.owned ? `<span class="a2-shop-ribbon a2-shop-ribbon--owned" style="position:static; padding:1px 7px;">✓ ${t('Im Besitz', 'Owned')}</span>` : ''}
            ${featuredItem.soldOut ? `<span class="a2-shop-ribbon a2-shop-ribbon--soldout" style="position:static; padding:1px 7px;">${t('Ausverkauft', 'Sold Out')}</span>` : ''}
          </div>
          <h2 class="sr-hero-title">${esc(featuredItem.name)}</h2>
          <div class="sr-hero-sub">
            ${esc(featuredItem.notes || '')}
            ${featuredItem.limitLabel ? ` · <span class="mono" style="color:var(--text-primary);">${esc(featuredItem.limitLabel)}</span>` : ''}
          </div>
        </div>
      </div>

      <div class="sr-hero-right">
        <div class="flex gap-sm flex-wrap" style="align-items:center; justify-content:flex-end;">
          <span class="a2-shop-price ${featuredItem.isComplimentary ? 'sr-price-free' : featuredItem.priceQuna > 0 ? 'sr-price-quna' : ''}" style="font-size:1.05rem;">
            ${esc(featuredItem.priceDisplay)}
          </span>
          ${featuredItem.earnedDisplay ? `<span class="pill mono" style="font-size:0.7rem; padding:2px 8px;">${esc(featuredItem.earnedDisplay)}</span>` : ''}
          <span class="pill mono" style="font-size:0.72rem; padding:2px 8px; border-color:rgba(245,158,11,0.4);">
            ⏳ ${t('Rotation endet in', 'Rotation ends in')} <strong data-rot-countdown="${esc(endsIso || '')}" style="color:#fde68a; margin-left:4px;">${formatCountdown(endsIso)}</strong>
          </span>
        </div>
        <div class="flex gap-sm flex-wrap">
          ${inspectable ? `
            <button type="button" class="sr-act-btn" style="border-color:rgba(251,191,36,0.55); color:#fde68a;"
                    data-inspect-set="${esc(featuredItem.id)}">
              🔍 ${t('Set-Inhalt anzeigen', 'Inspect Set Pieces')}
            </button>
          ` : ''}
          <button type="button" class="sr-act-btn ${featuredItem.owned ? 'is-owned-active' : ''}"
                  data-rot-toggle="owned" data-item-id="${esc(featuredItem.id)}" ${busy ? 'disabled' : ''}>
            ✓ ${featuredItem.owned ? t('Im Besitz', 'Owned') : t('Als im Besitz markieren', 'Mark Owned')}
          </button>
          <button type="button" class="sr-act-btn ${featuredItem.soldOut ? 'is-soldout-active' : ''}"
                  data-rot-toggle="sold_out" data-item-id="${esc(featuredItem.id)}" ${busy ? 'disabled' : ''}>
            ✕ ${featuredItem.soldOut ? t('Ausverkauft', 'Sold Out') : t('Als Ausverkauft markieren', 'Mark Sold Out')}
          </button>
          <button type="button" class="sr-act-btn ${featuredItem.wishlist ? 'is-wish-active' : ''}"
                  data-rot-toggle="wishlist" data-item-id="${esc(featuredItem.id)}" ${busy ? 'disabled' : ''}>
            ${featuredItem.wishlist ? '★' : '☆'} ${t('Wunschliste', 'Wishlist')}
          </button>
        </div>
      </div>
    </div>
  `;
}

function renderShowcaseCard(item, ctx) {
  const t = getT(ctx);
  const rSlug = String(item.rarity || 'special').toLowerCase();
  const busy = ui.pendingItemIds.has(item.id);
  const pieces = Array.isArray(item.pieces) ? item.pieces : [];
  const inspectable = pieces.length > 0;
  const isBundleOnly = inspectable && pieces.length === 1 && pieces[0]?.isBundleRecord;
  const priceClass = item.isComplimentary
    ? 'sr-price-free'
    : (item.priceQuna > 0 ? 'sr-price-quna' : '');

  const cardClasses = [
    'a2-shop-card',
    item.owned ? 'is-owned' : '',
    item.soldOut ? 'is-soldout' : '',
    item.slotKey === 'emote' || item.subCategory === 'emotes' ? 'is-emote' : '',
    inspectable ? 'sr-card-inspectable' : ''
  ].filter(Boolean).join(' ');

  const ribbons = [];
  if (item.owned) {
    ribbons.push(`<span class="a2-shop-ribbon a2-shop-ribbon--owned" title="${esc(item.ownershipSource || '')}">✓ ${t('Im Besitz', 'Owned')}${item.autoDetectedOwned ? ' · Sync' : ''}</span>`);
  }
  if (item.soldOut) {
    ribbons.push(`<span class="a2-shop-ribbon a2-shop-ribbon--soldout">${t('Ausverkauft', 'Sold Out')}</span>`);
  }
  if (item.wishlist && !item.owned) {
    ribbons.push(`<span class="a2-shop-ribbon a2-shop-ribbon--wishlist">★ ${t('Wunsch', 'Wish')}</span>`);
  }
  if (item.tab === 'event' && item.isComplimentary && !item.owned && !item.soldOut) {
    ribbons.push(`<span class="a2-shop-ribbon a2-shop-ribbon--event">${t('GRATIS', 'FREE')}</span>`);
  }

  const inspectLabel = isBundleOnly
    ? t('Set-Details anzeigen', 'Inspect Set Details')
    : t(`Set-Inhalt anzeigen (${pieces.length})`, `Inspect Set Pieces (${pieces.length})`);

  return `
    <article class="${cardClasses}" data-shop-card="${esc(item.id)}" ${inspectable ? `data-inspect-set="${esc(item.id)}" title="${esc(inspectLabel)}"` : ''}>
      <div class="a2-shop-card-art">
        <span class="sr-card-rarity-dot r-${esc(rSlug)}">${esc(item.itemType || item.rarity)}</span>
        ${ribbons.length > 0 ? `<div class="sr-ribbon-stack">${ribbons.join('')}</div>` : ''}
        ${renderItemVisual(item)}
        ${inspectable ? `<span class="sr-inspect-badge">🔍 ${esc(inspectLabel)}</span>` : ''}
      </div>
      <div class="a2-shop-card-body">
        <div class="sr-item-name" title="${esc(item.name)}">${esc(item.name)}</div>
        <div class="sr-meta-row">
          <span class="sr-limit-chip">${esc(item.limitLabel || '')}</span>
          ${item.autoDetectedOwned
            ? `<span style="color:#5eead4; font-weight:700; font-size:0.67rem;" title="${esc(item.ownershipSource)}">● PlayNC</span>`
            : `<span class="mono" style="opacity:0.55; font-size:0.65rem;">#${esc(item.catalogItemId)}</span>`}
        </div>
        <div class="sr-price-row">
          <span class="a2-shop-price ${priceClass}">${esc(item.priceDisplay)}</span>
          ${item.earnedDisplay ? `<span class="sr-earned-tag">${esc(item.earnedDisplay)}</span>` : ''}
        </div>
        <div class="sr-card-actions">
          <button type="button" class="sr-act-btn ${item.owned ? 'is-owned-active' : ''}"
                  data-rot-toggle="owned" data-item-id="${esc(item.id)}" ${busy ? 'disabled' : ''}
                  title="${t('Im Besitz umschalten', 'Toggle Owned')}">
            ✓ ${t('Besitz', 'Owned')}
          </button>
          <button type="button" class="sr-act-btn ${item.soldOut ? 'is-soldout-active' : ''}"
                  data-rot-toggle="sold_out" data-item-id="${esc(item.id)}" ${busy ? 'disabled' : ''}
                  title="${t('Als Ausverkauft markieren', 'Toggle Sold Out')}">
            ✕ ${t('Ausv.', 'Sold Out')}
          </button>
          <button type="button" class="sr-act-btn ${item.wishlist ? 'is-wish-active' : ''}"
                  data-rot-toggle="wishlist" data-item-id="${esc(item.id)}" ${busy ? 'disabled' : ''}
                  title="${t('Zur Wunschliste hinzufügen', 'Toggle Wishlist')}">
            ${item.wishlist ? '★' : '☆'}
          </button>
        </div>
      </div>
    </article>
  `;
}

function renderSetInspectorModal(data, ctx) {
  if (!ui.inspectItemId) return '';
  const allItems = Array.isArray(data?.items) ? data.items : [];
  const item = allItems.find((x) => x.id === ui.inspectItemId);
  if (!item || !Array.isArray(item.pieces) || item.pieces.length === 0) return '';

  const t = getT(ctx);
  const isEn = getLang(ctx) === 'en';
  const rSlug = String(item.rarity || 'heroic').toLowerCase();
  const busy = ui.pendingItemIds.has(item.id);
  const endsIso = item.tab === 'event' ? data?.timers?.eventRotationEndsUtc : data?.timers?.atelierRotationEndsUtc;
  const safeSetIcon = sanitizePlayNcIconUrl(item.iconUrl);
  const pieces = item.pieces;
  const isBundleOnly = pieces.length === 1 && pieces[0]?.isBundleRecord;
  const altName = isEn ? item.nameDe : item.nameEn;

  return `
    <div class="sr-modal-backdrop" data-modal-backdrop>
      <div class="sr-modal-dialog" role="dialog" aria-modal="true" aria-label="${esc(item.name)}">
        <div class="sr-modal-banner">
          <div class="sr-modal-hero">
            <div class="sr-modal-hero-icon r-${esc(rSlug)}">
              ${safeSetIcon
                ? `<img src="${esc(safeSetIcon)}" alt="${esc(item.name)}" onerror="this.style.display='none'; this.nextElementSibling.style.display='grid';" /><span style="display:none;place-items:center;">${getSlotSvg(item.slotKey, item.rarity)}</span>`
                : getSlotSvg(item.slotKey, item.rarity)}
            </div>
            <div style="min-width:0; flex:1;">
              <div class="flex gap-sm flex-wrap" style="align-items:center; margin-bottom:0.25rem;">
                <span class="sr-card-rarity-dot r-${esc(rSlug)}" style="position:static;">${esc(item.itemType || item.rarity)}</span>
                <span class="sr-limit-chip mono">#${esc(item.catalogItemId)}</span>
                ${item.owned ? `<span class="a2-shop-ribbon a2-shop-ribbon--owned" style="position:static; padding:1px 8px;">✓ ${t('Im Besitz', 'Owned')}</span>` : ''}
                ${item.soldOut ? `<span class="a2-shop-ribbon a2-shop-ribbon--soldout" style="position:static; padding:1px 8px;">${t('Ausverkauft', 'Sold Out')}</span>` : ''}
              </div>
              <h2 style="margin:0; font-size:1.12rem; font-weight:800; line-height:1.25;">${esc(item.name)}</h2>
              ${altName && altName !== item.name ? `<div class="muted" style="font-size:0.76rem; margin-top:2px;">${esc(altName)}</div>` : ''}
              <div class="flex gap-sm flex-wrap" style="align-items:center; margin-top:0.45rem;">
                <span class="a2-shop-price ${item.isComplimentary ? 'sr-price-free' : item.priceQuna > 0 ? 'sr-price-quna' : ''}" style="font-size:0.98rem;">
                  ${esc(item.priceDisplay)}
                </span>
                ${item.earnedDisplay ? `<span class="pill mono" style="font-size:0.69rem; padding:1px 7px;">${esc(item.earnedDisplay)}</span>` : ''}
                <span class="pill mono" style="font-size:0.7rem; padding:2px 8px; border-color:rgba(245,158,11,0.4);">
                  ⏳ <strong data-rot-countdown="${esc(endsIso || '')}" style="color:#fde68a; margin-left:3px;">${formatCountdown(endsIso)}</strong>
                </span>
              </div>
            </div>
          </div>

          <div style="display:flex; flex-direction:column; align-items:flex-end; gap:0.5rem;">
            <button type="button" class="sr-modal-close" data-modal-close title="${t('Schließen (Esc)', 'Close (Esc)')}" aria-label="${t('Schließen', 'Close')}">✕</button>
            <div class="flex gap-sm flex-wrap" style="justify-content:flex-end;">
              <button type="button" class="sr-act-btn ${item.owned ? 'is-owned-active' : ''}"
                      data-rot-toggle="owned" data-item-id="${esc(item.id)}" ${busy ? 'disabled' : ''}>
                ✓ ${item.owned ? t('Im Besitz', 'Owned') : t('Besitz', 'Owned')}
              </button>
              <button type="button" class="sr-act-btn ${item.soldOut ? 'is-soldout-active' : ''}"
                      data-rot-toggle="sold_out" data-item-id="${esc(item.id)}" ${busy ? 'disabled' : ''}>
                ✕ ${t('Ausverkauft', 'Sold Out')}
              </button>
              <button type="button" class="sr-act-btn ${item.wishlist ? 'is-wish-active' : ''}"
                      data-rot-toggle="wishlist" data-item-id="${esc(item.id)}" ${busy ? 'disabled' : ''}>
                ${item.wishlist ? '★' : '☆'} ${t('Wunsch', 'Wish')}
              </button>
            </div>
          </div>
        </div>

        <div class="sr-modal-body">
          <div class="sr-modal-section-head">
            <div style="font-size:0.86rem; font-weight:800; color:var(--text-primary);">
              ${isBundleOnly
                ? t('Verifizierter Aion 2 Client-Katalogeintrag', 'Verified Aion 2 Client Catalog Entry')
                : t(`Enthaltene Set-Teile (${pieces.length} verifizierte Katalog-Items)`, `Included Set Pieces (${pieces.length} verified catalog items)`)}
            </div>
            <span class="muted" style="font-size:0.73rem;">
              ${t('100% echte Aion 2 Client-IDs & PlayNC-Icons', '100% genuine Aion 2 client IDs & PlayNC icons')}
            </span>
          </div>

          <div class="sr-modal-pieces-grid ${isBundleOnly ? 'is-single' : ''}">
            ${pieces.map((p) => {
              const pName = isEn ? (p.name || p.nameDe) : (p.nameDe || p.name);
              const pSlot = isEn ? (p.slot || p.slotDe) : (p.slotDe || p.slot);
              const pDesc = isEn ? (p.description || p.descriptionDe) : (p.descriptionDe || p.description);
              const pRarity = String(p.rarity || item.rarity || 'heroic').toLowerCase();
              const pIcon = sanitizePlayNcIconUrl(p.iconUrl);
              return `
                <div class="sr-piece-card r-${esc(pRarity)} ${p.owned ? 'is-owned' : ''}">
                  <div class="sr-piece-icon">
                    ${pIcon
                      ? `<img src="${esc(pIcon)}" alt="${esc(pName)}" onerror="this.style.display='none'; this.nextElementSibling.style.display='grid';" /><span style="display:none;place-items:center;">${getSlotSvg(item.slotKey, p.rarity)}</span>`
                      : getSlotSvg(item.slotKey, p.rarity)}
                  </div>
                  <div style="min-width:0; flex:1;">
                    <div class="flex gap-sm flex-wrap" style="align-items:center; margin-bottom:0.22rem;">
                      <span class="sr-piece-slot-badge">${esc(pSlot)}</span>
                      ${p.catalogItemId ? `<span class="mono muted" style="font-size:0.67rem;">#${esc(p.catalogItemId)}</span>` : ''}
                      ${p.owned ? `<span style="color:#5eead4; font-size:0.67rem; font-weight:800;">✓ ${t('Im Besitz', 'Owned')}</span>` : ''}
                    </div>
                    <div style="font-size:0.82rem; font-weight:750; color:var(--text-primary); line-height:1.25;">
                      ${esc(pName)}
                    </div>
                    ${pDesc ? `<div style="font-size:0.72rem; color:var(--text-secondary); line-height:1.38; margin-top:0.25rem;">${esc(pDesc)}</div>` : ''}
                  </div>
                </div>
              `;
            }).join('')}
          </div>
        </div>
      </div>
    </div>
  `;
}

function renderCatalogSection(data, ctx) {
  const t = getT(ctx);
  const allItems = Array.isArray(data?.items) ? data.items : [];
  const subCategories = Array.isArray(data?.subCategories) ? data.subCategories : [];

  const q = ui.searchQuery.trim().toLowerCase();
  const filtered = allItems.filter((item) => {
    // Status filter 'event' shows Event tab items directly across filters
    if (ui.statusFilter === 'event') {
      if (item.tab !== 'event') return false;
    } else {
      if (ui.activeTab === 'atelier' && item.tab !== 'atelier') return false;
      if (ui.activeTab === 'event' && item.tab !== 'event') return false;
      if (ui.activeTab === 'atelier' && ui.subCategory !== 'all' && item.subCategory !== ui.subCategory) return false;
    }

    if (ui.statusFilter === 'owned' && !item.owned) return false;
    if (ui.statusFilter === 'not-owned' && (item.owned || item.soldOut)) return false;
    if (ui.statusFilter === 'wishlist' && !item.wishlist) return false;

    if (q) {
      const hay = `${item.name} ${item.nameEn} ${item.nameDe} ${item.itemType} ${item.notes} ${item.catalogItemId}`.toLowerCase();
      if (!hay.includes(q)) return false;
    }
    return true;
  });

  const atelierTotal = allItems.filter((x) => x.tab === 'atelier').length;

  return `
    <div class="sr-controls-bar">
      ${ui.activeTab === 'atelier' ? `
        <div class="sr-pill-row">
          <button type="button" class="sr-pill ${ui.subCategory === 'all' ? 'active' : ''}" data-rot-sub="all">
            ${t('Alle Atelier', 'All Atelier')} <span class="mono" style="opacity:0.75;">(${atelierTotal})</span>
          </button>
          ${subCategories.map((sc) => `
            <button type="button" class="sr-pill ${ui.subCategory === sc.id ? 'active' : ''}" data-rot-sub="${esc(sc.id)}">
              ${esc(sc.label)} <span class="mono" style="opacity:0.75;">(${sc.count})</span>
            </button>
          `).join('')}
        </div>
      ` : `
        <div class="sr-pill-row">
          <span class="pill" style="font-size:0.74rem; color:#86efac; border-color:rgba(34,197,94,0.38); background:rgba(34,197,94,0.1);">
            🎁 ${t('Saison 2 Starter & kostenlose Event-Münzen (Pro Account 1/1)', 'Season 2 Starter & Complimentary Event Coins (Per Account 1/1)')}
          </span>
        </div>
      `}

      <div class="sr-pill-row" style="margin-left:auto;">
        <input type="search" class="sr-search-input" data-rot-search
               value="${esc(ui.searchQuery)}"
               placeholder="${t('Skins, Flügel, Emotes, Münzen suchen…', 'Search skins, wings, emotes, coins…')}" />
      </div>
    </div>

    <div class="sr-pill-row" style="margin-bottom:0.82rem;">
      ${[
        { id: 'all', de: 'Alle', en: 'All' },
        { id: 'not-owned', de: 'Nicht im Besitz', en: 'Not Owned' },
        { id: 'owned', de: '✓ Im Besitz', en: '✓ Owned' },
        { id: 'wishlist', de: '★ Wunschliste', en: '★ Wishlist' },
        { id: 'event', de: '🎁 Event', en: '🎁 Event' }
      ].map((f) => `
        <button type="button" class="sr-pill ${ui.statusFilter === f.id ? 'active' : ''}" data-rot-status="${f.id}">
          ${t(f.de, f.en)}
        </button>
      `).join('')}
      <span class="muted mono" style="font-size:0.72rem; margin-left:auto;">
        ${t(`${filtered.length} Artikel angezeigt`, `${filtered.length} items shown`)}
      </span>
    </div>

    ${filtered.length === 0 ? `
      <div class="empty-state" style="padding:1.6rem;">
        <div style="font-size:0.9rem; font-weight:700; margin-bottom:0.35rem;">
          ${t('Keine Shop-Artikel für diesen Filter gefunden.', 'No shop items match this filter.')}
        </div>
        <button type="button" class="btn btn-sm btn-ghost" data-rot-reset-filters>
          ↺ ${t('Filter zurücksetzen', 'Reset Filters')}
        </button>
      </div>
    ` : `
      <div class="a2-shop-grid">
        ${filtered.map((item) => renderShowcaseCard(item, ctx)).join('')}
      </div>
    `}
  `;
}

function renderLimitsSection(data, ctx) {
  const t = getT(ctx);
  const tracker = ctx?.state?.shopTracker;
  const tooltipText = data?.syncTooltip
    || t(
      'Live Npcap erfasst neue Käufe, Substanzumwandlungen & Dungeon-Clears automatisch solange AetherLog läuft. PlayNC sendet beim bloßen Öffnen bereits ausverkaufter In-Game-Shops keine TCP-Bestandsdaten — bereits vorher gekaufte Artikel kannst du mit 1 Klick als Ausverkauft/Erledigt abhaken (Auto-Reset täglich 07:00 UTC / wöchentlich Mi 07:00 UTC).',
      'Live Npcap automatically tracks new purchases, Substance Morphs & dungeon clears while AetherLog is running. PlayNC does not send TCP stock packets when opening already-sold-out in-game shops — check off earlier purchases in 1 click as Sold Out / Done (auto-resets Daily at 07:00 UTC / Weekly Wed 07:00 UTC).'
    );

  if (!tracker || !Array.isArray(tracker.items)) {
    return `
      <div class="sr-sync-banner">
        <span style="font-size:1.05rem;">ℹ</span>
        <div>${esc(tooltipText)}</div>
      </div>
      <div class="empty-state" style="padding:1.4rem;">
        <div style="margin-bottom:0.5rem;">${t('Lade Shop-, Odyle-Energie & Limit-Tracker…', 'Loading Shop, Odyle Energy & Limits tracker…')}</div>
        <button type="button" class="btn btn-sm btn-primary" data-rot-refresh>↻ ${t('Jetzt laden', 'Load Now')}</button>
      </div>
    `;
  }

  const items = tracker.items || [];
  const filtered = items.filter((it) => {
    if (ui.limitsFilter === 'open') return !it.completed;
    if (ui.limitsFilter !== 'all') return String(it.category || '').toLowerCase() === ui.limitsFilter;
    return true;
  });

  const groups = LIMIT_CATEGORIES
    .map((cat) => ({
      cat,
      items: filtered.filter((it) => String(it.category || '').toLowerCase() === cat.id)
    }))
    .filter((g) => g.items.length > 0);

  return `
    <div class="sr-sync-banner" title="${esc(tooltipText)}">
      <span style="font-size:1.1rem; line-height:1; color:#7dd3fc;">ℹ</span>
      <div style="flex:1;">
        <div style="font-weight:700; color:var(--text-primary); margin-bottom:2px;">
          ${t('Live Npcap Auto-Tracking & 1-Klick-Abgleich', 'Live Npcap Auto-Tracking & 1-Click Checkoff')}
        </div>
        <div>${esc(tooltipText)}</div>
      </div>
      <div class="flex gap-sm flex-wrap" style="align-items:center;">
        <button type="button" class="btn btn-xs btn-ghost" data-limit-reset="daily">↺ ${t('Daily Reset', 'Reset Daily')}</button>
        <button type="button" class="btn btn-xs btn-ghost" data-limit-reset="weekly">↺ ${t('Weekly Reset', 'Reset Weekly')}</button>
      </div>
    </div>

    <div class="sr-controls-bar">
      <div class="sr-pill-row">
        <button type="button" class="sr-pill ${ui.limitsFilter === 'all' ? 'active' : ''}" data-limit-filter="all">
          ${t('Alle', 'All')} <span class="mono">(${items.length})</span>
        </button>
        <button type="button" class="sr-pill ${ui.limitsFilter === 'open' ? 'active' : ''}" data-limit-filter="open">
          ${t('Offen', 'Open')} <span class="mono">(${tracker.openItems ?? items.filter((x) => !x.completed).length})</span>
        </button>
        ${LIMIT_CATEGORIES.filter((c) => items.some((x) => String(x.category).toLowerCase() === c.id)).map((c) => {
          const catOpen = items.filter((x) => String(x.category).toLowerCase() === c.id && !x.completed).length;
          const catIconUrl = resolveLimitCategoryIconUrl(c.id, data);
          return `
            <button type="button" class="sr-pill ${ui.limitsFilter === c.id ? 'active' : ''}" data-limit-filter="${c.id}">
              <img class="sr-pill-icon" src="${esc(catIconUrl)}" alt="" />
              <span>${t(c.shortDe, c.shortEn)}</span>
              <span class="mono">(${catOpen})</span>
            </button>
          `;
        }).join('')}
      </div>
      <div class="mono muted" style="font-size:0.73rem;">
        👤 ${esc(tracker.characterName || '')}${tracker.serverName ? ` · ${esc(tracker.serverName)}` : ''}
        · <strong style="color:#4ade80;">${tracker.completedItems ?? 0}/${tracker.totalItems ?? items.length}</strong> ${t('erledigt', 'done')}
      </div>
    </div>

    ${groups.length === 0 ? `
      <div class="empty-state" style="padding:1.4rem;">
        ${t('Alle gefilterten Shop- & Odyle-Limits sind bereits erledigt!', 'All filtered Shop & Odyle limits are completed!')}
      </div>
    ` : groups.map(({ cat, items: catItems }) => {
      const doneCount = catItems.filter((x) => x.completed).length;
      const allDone = doneCount === catItems.length && catItems.length > 0;
      const catBusy = ui.pendingLimitCats.has(cat.id);
      const catIconUrl = resolveLimitCategoryIconUrl(cat.id, data);
      return `
        <section class="sr-limits-cat">
          <div class="sr-limits-cat-head">
            <div class="flex gap-sm" style="align-items:center;">
              <span class="sr-cat-icon-frame" style="border-color:${cat.color}55;">
                <img src="${esc(catIconUrl)}" alt="${esc(t(cat.de, cat.en))}" />
              </span>
              <strong style="color:${cat.color}; font-size:0.88rem;">${t(cat.de, cat.en)}</strong>
              <span class="mono muted" style="font-size:0.72rem;">${doneCount}/${catItems.length} ${t('erledigt', 'done')}</span>
            </div>
            <button type="button"
                    class="btn btn-xs ${allDone ? 'btn-ghost' : 'btn-success'}"
                    data-limit-cat-complete="${esc(cat.id)}"
                    data-target-done="${allDone ? 'false' : 'true'}"
                    ${catBusy ? 'disabled' : ''}>
              ${allDone
                ? `↺ ${t('Kategorie öffnen', 'Reopen Category')}`
                : `✓ ${t('Kategorie Ausverkauft / Erledigt', 'Mark Category Sold Out / Done')}`}
            </button>
          </div>

          <div class="sr-limits-grid">
            ${catItems.map((it) => {
              const cur = Number(it.currentCount ?? 0);
              const max = Math.max(1, Number(it.maxCount ?? 1));
              const pct = Math.min(100, Math.round((cur / max) * 100));
              const done = Boolean(it.completed);
              const busy = ui.pendingLimitIds.has(it.id);
              const itemIconUrl = resolveLimitItemIconUrl(it, cat.id, data);
              return `
                <div class="sr-limit-card ${done ? 'is-done' : ''}">
                  <div class="sr-limit-row-head">
                    <span class="sr-limit-icon-frame" style="border-color:${done ? 'rgba(34,197,94,0.5)' : `${cat.color}55`};">
                      <img src="${esc(itemIconUrl)}" alt="${esc(it.name)}" />
                    </span>
                    <div style="min-width:0; flex:1;">
                      <div class="flex-between" style="gap:0.4rem; align-items:flex-start;">
                        <div style="font-weight:700; font-size:0.81rem; color:var(--text-primary); line-height:1.25;">
                          ${esc(it.name)}
                        </div>
                        <span class="mono" style="font-size:0.75rem; font-weight:800; color:${done ? '#4ade80' : '#fde68a'}; white-space:nowrap;">
                          ${cur}/${max}
                        </span>
                      </div>
                      <div class="flex gap-sm flex-wrap" style="font-size:0.68rem; color:var(--text-secondary); margin-top:0.2rem;">
                        <span>${esc(it.shopName || '')}</span>
                        ${it.currency ? `<span>· ${esc(it.currency)}</span>` : ''}
                        <span class="sr-limit-chip">${it.cadence === 'daily' ? t('Täglich', 'Daily') : t('Wöchentlich', 'Weekly')}</span>
                        <span class="sr-limit-chip">${it.scope === 'server' ? t('Server', 'Server') : t('Char', 'Char')}</span>
                        ${it.autoTracked ? `<span class="sr-limit-chip" style="color:#5eead4; border-color:rgba(45,212,191,0.4);">● Npcap</span>` : ''}
                      </div>
                    </div>
                  </div>
                  <div class="sr-limit-bar">
                    <div class="sr-limit-bar-fill" style="width:${pct}%; background:${done ? '#22c55e' : cat.color};"></div>
                  </div>
                  <div class="flex-between" style="gap:0.35rem; margin-top:0.15rem;">
                    <div class="flex gap-sm">
                      <button type="button" class="btn btn-xs btn-ghost" data-limit-step="-1" data-item-id="${esc(it.id)}" ${busy || cur <= 0 ? 'disabled' : ''}>−1</button>
                      <button type="button" class="btn btn-xs btn-ghost" data-limit-step="1" data-item-id="${esc(it.id)}" ${busy || cur >= max ? 'disabled' : ''}>+1</button>
                    </div>
                    <button type="button"
                            class="btn btn-xs ${done ? 'btn-ghost' : 'btn-primary'}"
                            data-limit-toggle-done="${esc(it.id)}"
                            data-max="${max}"
                            data-done="${done ? 'true' : 'false'}"
                            ${busy ? 'disabled' : ''}>
                      ${done ? `↺ ${t('Zurücksetzen', 'Undo')}` : `✓ ${t('Ausverkauft / Erledigt', 'Mark Sold Out')}`}
                    </button>
                  </div>
                </div>
              `;
            }).join('')}
          </div>
        </section>
      `;
    }).join('')}
  `;
}

function renderBody(container, ctx) {
  const t = getT(ctx);
  const data = ui.rotationData;
  const summary = data?.summary || {};
  const timers = data?.timers || {};
  const ch = data?.character || {};
  const lim = ctx?.state?.shopTracker || data?.limitsSummary || {};
  const openLimits = lim.openItems ?? 0;

  if (ui.loading && !data) {
    container.innerHTML = `
      <div class="view-header">
        <div>
          <h1 class="view-title">🛍 ${t('Shop-Rotation', 'Shop Rotation')}</h1>
          <p class="view-subtitle">${t('Lade aktuelles Aion 2 Atelier, Event-Shop & Limits…', 'Loading current Aion 2 Atelier, Event Shop & Limits…')}</p>
        </div>
      </div>
      <div class="card" style="padding:2rem; text-align:center;">
        <span class="muted">${t('Synchronisiere Katalog & PlayNC-Skins…', 'Syncing catalog & PlayNC skins…')}</span>
      </div>
    `;
    return;
  }

  if (ui.error && !data) {
    container.innerHTML = `
      <div class="view-header">
        <div>
          <h1 class="view-title">🛍 ${t('Shop-Rotation', 'Shop Rotation')}</h1>
          <p class="view-subtitle">${t('Atelier, Event-Shop & Odyle-Limits', 'Atelier, Event Shop & Odyle Limits')}</p>
        </div>
        <button type="button" class="btn btn-sm btn-primary" data-rot-refresh>↻ ${t('Erneut versuchen', 'Retry')}</button>
      </div>
      <div class="alert-banner" style="border-color:rgba(239,68,68,0.45); background:rgba(239,68,68,0.1);">
        <span>⚠</span>
        <span>${esc(ui.error)}</span>
      </div>
    `;
    bindEvents(container, ctx);
    return;
  }

  container.innerHTML = `
    <div class="view-header">
      <div>
        <h1 class="view-title">🛍 ${t('Shop-Rotation', 'Shop Rotation')}</h1>
        <p class="view-subtitle">
          ${esc(data?.seasonTitle || t('Winter-Atelier & Saison 2 Event-Shop', 'Winter Atelier & Season 2 Event Shop'))}
          ${ch.detected ? ` · <strong style="color:var(--text-primary);">${esc(ch.name)}</strong> (${esc(ch.serverName || '')} · ${ch.skinsSyncedCount || 0} ${t('PlayNC-Skins geprüft', 'PlayNC skins checked')})` : ''}
        </p>
      </div>
      <div class="flex gap-sm flex-wrap" style="align-items:center;">
        <span class="pill mono" style="font-size:0.72rem; padding:3px 9px;" title="${t('Täglicher Global-Reset um 07:00 UTC', 'Daily Global reset at 07:00 UTC')}">
          ☀ ${t('Daily', 'Daily')} <strong data-rot-countdown="${esc(timers.nextDailyResetUtc || '')}" style="color:#7dd3fc; margin-left:4px;">${formatCountdown(timers.nextDailyResetUtc)}</strong>
        </span>
        <span class="pill mono" style="font-size:0.72rem; padding:3px 9px;" title="${t('Wöchentlicher Reset jeden Mittwoch um 07:00 UTC', 'Weekly reset every Wednesday at 07:00 UTC')}">
          📅 ${t('Weekly (Mi)', 'Weekly (Wed)')} <strong data-rot-countdown="${esc(timers.nextWeeklyResetUtc || '')}" style="color:#c4b5fd; margin-left:4px;">${formatCountdown(timers.nextWeeklyResetUtc)}</strong>
        </span>
        <button type="button" class="btn btn-sm btn-ghost" data-rot-refresh ${ui.loading ? 'disabled' : ''}>
          ↻ ${ui.loading ? t('Lädt…', 'Loading…') : t('Aktualisieren', 'Refresh')}
        </button>
      </div>
    </div>

    ${renderFeaturedBanner(data, ctx)}

    <div class="sr-tabs-bar">
      <div class="sr-tab-group">
        <button type="button" class="sr-tab-btn ${ui.activeTab === 'atelier' ? 'active' : ''}" data-rot-tab="atelier">
          <img class="sr-tab-icon" src="${esc(PLAYNC_CDN_BASE + TAB_ICON_FILES.atelier)}" alt="" />
          <span>${t('Atelier', 'Atelier')}</span>
          <span class="sr-tab-count">${summary.atelierCount ?? 26}</span>
        </button>
        <button type="button" class="sr-tab-btn ${ui.activeTab === 'event' ? 'active' : ''}" data-rot-tab="event">
          <img class="sr-tab-icon" src="${esc(PLAYNC_CDN_BASE + TAB_ICON_FILES.event)}" alt="" />
          <span>${t('Event', 'Event')}</span>
          <span class="sr-tab-count ${(summary.unclaimedFreeEventCount ?? 0) > 0 ? 'is-free' : ''}">
            ${(summary.unclaimedFreeEventCount ?? 0) > 0
              ? `${summary.unclaimedFreeEventCount} ${t('Gratis', 'Free')}`
              : (summary.eventCount ?? 4)}
          </span>
        </button>
        <button type="button" class="sr-tab-btn ${ui.activeTab === 'limits' ? 'active' : ''}" data-rot-tab="limits">
          <img class="sr-tab-icon" src="${esc(PLAYNC_CDN_BASE + TAB_ICON_FILES.limits)}" alt="" />
          <span>${t('Limits & Odyle', 'Limits & Odyle')}</span>
          <span class="sr-tab-count">${openLimits} ${t('offen', 'open')}</span>
        </button>
      </div>

      <div class="flex gap-sm flex-wrap" style="align-items:center; font-size:0.73rem;">
        <span class="pill" style="padding:2px 8px; color:#5eead4; border-color:rgba(45,212,191,0.35); background:rgba(20,184,166,0.1);">
          ✓ ${summary.ownedCount ?? 0} ${t('Im Besitz', 'Owned')}
        </span>
        <span class="pill" style="padding:2px 8px; color:#fde68a; border-color:rgba(251,191,36,0.35); background:rgba(245,158,11,0.1);">
          ★ ${summary.wishlistCount ?? 0} ${t('Wunschliste', 'Wishlist')}
        </span>
        <span class="pill" style="padding:2px 8px; color:#fca5a5; border-color:rgba(248,113,113,0.35); background:rgba(239,68,68,0.1);">
          ✕ ${summary.soldOutCount ?? 0} ${t('Ausverkauft', 'Sold Out')}
        </span>
      </div>
    </div>

    ${ui.activeTab === 'limits'
      ? renderLimitsSection(data, ctx)
      : renderCatalogSection(data, ctx)}

    ${renderSetInspectorModal(data, ctx)}
  `;

  bindEvents(container, ctx);
  startCountdownLoop(container);
}

function bindEvents(container, ctx) {
  const t = getT(ctx);

  container.querySelectorAll('[data-rot-tab]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const nextTab = btn.dataset.rotTab;
      if (!nextTab || ui.activeTab === nextTab) return;
      ui.activeTab = nextTab;
      if (nextTab === 'event' && ui.statusFilter === 'event') ui.statusFilter = 'all';
      if (nextTab === 'limits' && !ctx?.state?.shopTracker && typeof ctx?.refreshShopTracker === 'function') {
        await ctx.refreshShopTracker({ retries: 1 });
      }
      renderBody(container, ctx);
    });
  });

  container.querySelectorAll('[data-rot-sub]').forEach((btn) => {
    btn.addEventListener('click', () => {
      ui.subCategory = btn.dataset.rotSub || 'all';
      renderBody(container, ctx);
    });
  });

  container.querySelectorAll('[data-rot-status]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const next = btn.dataset.rotStatus || 'all';
      ui.statusFilter = next;
      if (next === 'event') ui.activeTab = 'event';
      renderBody(container, ctx);
    });
  });

  const searchInput = container.querySelector('[data-rot-search]');
  if (searchInput) {
    searchInput.addEventListener('input', (e) => {
      ui.searchQuery = e.target.value || '';
      const pos = e.target.selectionStart;
      renderBody(container, ctx);
      const nextInput = container.querySelector('[data-rot-search]');
      if (nextInput) {
        nextInput.focus();
        if (typeof pos === 'number') {
          try { nextInput.setSelectionRange(pos, pos); } catch {}
        }
      }
    });
  }

  container.querySelector('[data-rot-reset-filters]')?.addEventListener('click', () => {
    ui.subCategory = 'all';
    ui.statusFilter = 'all';
    ui.searchQuery = '';
    renderBody(container, ctx);
  });

  container.querySelectorAll('[data-rot-refresh]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      await loadData(container, ctx, true);
      ctx?.notify?.(t('Shop-Rotation & Limits aktualisiert', 'Shop Rotation & Limits refreshed'), 'info', 2000);
    });
  });

  // Toggle Owned / Sold Out / Wishlist on any Shop Rotation item
  container.querySelectorAll('[data-rot-toggle]').forEach((btn) => {
    btn.addEventListener('click', async (e) => {
      e.stopPropagation();
      const itemId = btn.dataset.itemId;
      const status = btn.dataset.rotToggle;
      if (!itemId || !status || ui.pendingItemIds.has(itemId)) return;

      ui.pendingItemIds.add(itemId);
      btn.disabled = true;
      try {
        const updated = await toggleRotationApi(ctx, {
          itemId,
          status,
          lang: getLang(ctx)
        });
        if (updated && Array.isArray(updated.items)) {
          ui.rotationData = updated;
        }
      } catch (err) {
        ctx?.notify?.(err?.message || t('Status konnte nicht gespeichert werden.', 'Could not save status.'), 'error');
      } finally {
        ui.pendingItemIds.delete(itemId);
        renderBody(container, ctx);
      }
    });
  });

  // Open Skin Set Inspector Modal when clicking any inspectable Skin Set card or button
  container.querySelectorAll('[data-inspect-set]').forEach((el) => {
    el.addEventListener('click', (e) => {
      if (e.target && e.target.closest && e.target.closest('[data-rot-toggle]')) return;
      const setId = el.getAttribute('data-inspect-set');
      if (!setId) return;
      ui.inspectItemId = setId;
      renderBody(container, ctx);
    });
  });

  // Close Skin Set Inspector Modal via close button, backdrop click, or Escape key
  const closeModal = () => {
    if (!ui.inspectItemId) return;
    ui.inspectItemId = null;
    renderBody(container, ctx);
  };

  container.querySelector('[data-modal-close]')?.addEventListener('click', closeModal);
  const backdrop = container.querySelector('[data-modal-backdrop]');
  if (backdrop) {
    backdrop.addEventListener('click', (e) => {
      if (e.target === backdrop) closeModal();
    });
  }

  if (typeof document !== 'undefined') {
    if (modalKeyHandler) {
      document.removeEventListener('keydown', modalKeyHandler);
      modalKeyHandler = null;
    }
    if (ui.inspectItemId) {
      modalKeyHandler = (e) => {
        if (!container.isConnected) {
          document.removeEventListener('keydown', modalKeyHandler);
          modalKeyHandler = null;
          return;
        }
        if (e.key === 'Escape') {
          closeModal();
        }
      };
      document.addEventListener('keydown', modalKeyHandler);
    }
  }

  // Limits & Odyle tab interactions
  container.querySelectorAll('[data-limit-filter]').forEach((btn) => {
    btn.addEventListener('click', () => {
      ui.limitsFilter = btn.dataset.limitFilter || 'all';
      renderBody(container, ctx);
    });
  });

  container.querySelectorAll('[data-limit-step]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const itemId = btn.dataset.itemId;
      const delta = Number(btn.dataset.limitStep || 0);
      if (!itemId || !delta || ui.pendingLimitIds.has(itemId)) return;

      ui.pendingLimitIds.add(itemId);
      btn.disabled = true;
      try {
        const updated = await ctx.api.updateShopTracker({
          characterId: ctx?.state?.shopTracker?.characterId || '',
          itemId,
          delta,
          lang: getLang(ctx)
        });
        if (updated) ctx.state.shopTracker = updated;
      } catch (err) {
        ctx?.notify?.(err?.message || t('Limit-Update fehlgeschlagen', 'Limit update failed'), 'error');
      } finally {
        ui.pendingLimitIds.delete(itemId);
        renderBody(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-limit-toggle-done]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const itemId = btn.dataset.limitToggleDone;
      const max = Math.max(1, Number(btn.dataset.max || 1));
      const isDone = btn.dataset.done === 'true';
      if (!itemId || ui.pendingLimitIds.has(itemId)) return;

      ui.pendingLimitIds.add(itemId);
      btn.disabled = true;
      try {
        const updated = await ctx.api.updateShopTracker({
          characterId: ctx?.state?.shopTracker?.characterId || '',
          itemId,
          setCount: isDone ? 0 : max,
          lang: getLang(ctx)
        });
        if (updated) ctx.state.shopTracker = updated;
      } catch (err) {
        ctx?.notify?.(err?.message || t('Limit-Update fehlgeschlagen', 'Limit update failed'), 'error');
      } finally {
        ui.pendingLimitIds.delete(itemId);
        renderBody(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-limit-cat-complete]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const category = btn.dataset.limitCatComplete;
      const completed = btn.dataset.targetDone === 'true';
      if (!category || ui.pendingLimitCats.has(category)) return;

      ui.pendingLimitCats.add(category);
      btn.disabled = true;
      try {
        const updated = await completeLimitsCategoryApi(ctx, {
          characterId: ctx?.state?.shopTracker?.characterId || '',
          category,
          completed,
          lang: getLang(ctx)
        });
        if (updated) ctx.state.shopTracker = updated;
        ctx?.notify?.(
          completed
            ? t('Kategorie als Ausverkauft / Erledigt markiert', 'Category marked Sold Out / Done')
            : t('Kategorie zurückgesetzt', 'Category reopened'),
          'info',
          1800
        );
      } catch (err) {
        ctx?.notify?.(err?.message || t('Kategorie-Update fehlgeschlagen', 'Category update failed'), 'error');
      } finally {
        ui.pendingLimitCats.delete(category);
        renderBody(container, ctx);
      }
    });
  });

  container.querySelectorAll('[data-limit-reset]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const cadence = btn.dataset.limitReset;
      if (!cadence) return;
      btn.disabled = true;
      try {
        const updated = await ctx.api.resetShopTracker({
          characterId: ctx?.state?.shopTracker?.characterId || '',
          cadence,
          lang: getLang(ctx)
        });
        if (updated) ctx.state.shopTracker = updated;
        ctx?.notify?.(
          cadence === 'daily'
            ? t('Daily-Limits zurückgesetzt', 'Daily limits reset')
            : t('Weekly-Limits zurückgesetzt', 'Weekly limits reset'),
          'info',
          1800
        );
      } catch (err) {
        ctx?.notify?.(err?.message || t('Reset fehlgeschlagen', 'Reset failed'), 'error');
      } finally {
        renderBody(container, ctx);
      }
    });
  });
}

async function loadData(container, ctx, force = false) {
  const lang = getLang(ctx);
  if (!force && ui.rotationData && ui.lastLang === lang) {
    renderBody(container, ctx);
    return;
  }

  ui.loading = true;
  ui.error = '';
  renderBody(container, ctx);

  try {
    const [rotRes] = await Promise.all([
      fetchRotationApi(ctx, lang),
      (force || !ctx?.state?.shopTracker) && typeof ctx?.refreshShopTracker === 'function'
        ? ctx.refreshShopTracker({ retries: 1 }).catch(() => null)
        : Promise.resolve(null)
    ]);
    ui.rotationData = rotRes;
    ui.lastLang = lang;
    ui.error = '';
  } catch (err) {
    ui.error = err?.message || 'Failed to load Shop Rotation.';
  } finally {
    ui.loading = false;
    renderBody(container, ctx);
  }
}

export async function renderShopRotation(container, ctx) {
  if (!container) return;
  ensureScopedStyles();
  await loadData(container, ctx, false);
}
