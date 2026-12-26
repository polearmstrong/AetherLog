// AetherLog v7.18.0 — In-App Patch Changelog View & Modal
// Sleek release timeline with Latest badge, version filter pills, category tags
// (New / Neu, Improved / Verbessert, Fixed / Behoben), release date & GitHub Releases link.

import { escapeHtml, getActiveLanguage } from '../state.js';

export const CHANGELOG_VERSION = '7.18.0';
export const SEEN_CHANGELOG_STORAGE_KEY = 'aetherlog.seenChangelogVersion';
const GITHUB_RELEASES_URL = 'https://github.com/polearmstrong/AetherLog/releases';

const ui = {
  lang: '',
  data: null,
  loading: false,
  error: '',
  selectedVersion: 'all',
  selectedCategory: 'all',
  modalOpen: false,
  langListenerAttached: false,
  activeContainer: null,
  activeCtx: null
};

function isEnglish(ctx) {
  const lang = ctx?.state?.settings?.language || getActiveLanguage();
  return String(lang).toLowerCase().startsWith('en');
}

function tr(ctx, de, en) {
  return isEnglish(ctx) ? en : de;
}

export function markChangelogSeen(version = CHANGELOG_VERSION) {
  try {
    window.localStorage?.setItem(SEEN_CHANGELOG_STORAGE_KEY, String(version || CHANGELOG_VERSION));
  } catch {
    // ignore storage errors
  }
  const bannerRoot = document.getElementById('changelog-banner-root');
  if (bannerRoot) bannerRoot.innerHTML = '';
}

function formatReleaseDate(isoDate, isEn) {
  const raw = String(isoDate || '').trim();
  if (!raw) return '';
  const dt = new Date(raw.includes('T') ? raw : `${raw}T12:00:00Z`);
  if (Number.isNaN(dt.getTime())) return raw;
  try {
    return dt.toLocaleDateString(isEn ? 'en-US' : 'de-DE', {
      year: 'numeric',
      month: 'short',
      day: '2-digit'
    });
  } catch {
    return raw;
  }
}

function getFallbackChangelogData(isEn) {
  return {
    currentVersion: CHANGELOG_VERSION,
    language: isEn ? 'en' : 'de',
    githubReleasesUrl: GITHUB_RELEASES_URL,
    githubSynced: false,
    releases: [
      {
        version: '7.18.0',
        tag: 'v7.18.0',
        isLatest: true,
        releaseDate: '2026-04-12',
        title: isEn
          ? 'Global Multi-Region Armory, Movable Spawn Pop-ups & Authentic Assets'
          : 'Globale Multi-Region Armory, verschiebbare Spawn-Pop-ups & echte Spiel-Assets',
        summary: isEn
          ? 'Global 5-region Armory (EU, NAE, NAW, LA, AS + KR/TW), movable & scalable Overlay Timer Spawn Pop-ups, direct Rankings→Armory jumps, authentic in-game title banners, Abyss Rank emblems, Favorite Legions & full PlayNC CDN icon audit.'
          : 'Globale 5-Regionen-Armory (EU, NAE, NAW, LA, AS + KR/TW), verschiebbare & skalierbare Overlay-Timer-Spawn-Pop-ups, direkte Rankings→Armory-Öffnung, authentische In-Game-Titelbanner, Abyss-Rang-Embleme, Favoriten-Legionen & PlayNC-CDN-Icon-Audit.',
        releaseUrl: `${GITHUB_RELEASES_URL}/tag/v7.18.0`,
        source: 'curated',
        features: isEn
          ? [
              'True Global Multi-Region Armory (EU, NA East, NA West, Latin America, Asia + KR/TW) with aion2index.com fallback.',
              'Direct Rankings → Armory profile inspection & full Brawler class support.',
              'Movable & scalable Overlay Timer Spawn Pop-ups + Favorite Legions quick bar.'
            ]
          : [
              'Globale Multi-Region-Armory (EU, NA East, NA West, Latin America, Asia + KR/TW) mit aion2index.com-Fallback.',
              'Direkte Rankings → Armory-Profilöffnung & volle Brawler-Unterstützung.',
              'Verschiebbare & skalierbare Overlay-Timer-Spawn-Pop-ups + Favoriten-Legionen-Leiste.'
            ],
        uiAssets: isEn
          ? [
              'Complete PlayNC CDN icon audit for Wiki, Field Bosses, Event Alerts & Shop Rotation + clickable Skin Sets.',
              'All 5 authentic in-game title styles + Abyss Rank emblem insignia.'
            ]
          : [
              'PlayNC-CDN-Icon-Audit für Wiki, Fieldbosse, Event-Alerts & Shop-Rotation + klickbare Skin-Sets.',
              'Alle 5 authentischen In-Game-Titelstile + Abyss-Rang-Emblem.'
            ],
        fixes: isEn
          ? [
              'Removed manual boss kill/edit timer controls so server timers stay authoritative.',
              'Fixed Checklists Account Matrix auto-sync with Dashboard Odyle Energy & alt characters.'
            ]
          : [
              'Manuelle Timer-Manipulation entfernt, damit Server-Timer unverfälscht bleiben.',
              'Auto-Sync der Checklisten Account-Matrix mit Dashboard Odyle-Energie & Twinks korrigiert.'
            ]
      }
    ]
  };
}

async function fetchChangelogData(ctx, { force = false } = {}) {
  const langShort = isEnglish(ctx) ? 'en' : 'de';
  if (!force && ui.data && ui.lang === langShort) {
    return ui.data;
  }

  ui.loading = true;
  ui.error = '';
  try {
    let payload = null;
    if (ctx?.api?.getChangelog) {
      payload = await ctx.api.getChangelog(langShort);
    } else {
      const res = await fetch(`/api/changelog?lang=${encodeURIComponent(langShort)}`, {
        headers: { Accept: 'application/json' }
      });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      payload = await res.json();
    }
    if (payload && Array.isArray(payload.releases) && payload.releases.length > 0) {
      ui.data = payload;
      ui.lang = langShort;
      if (ctx?.state) ctx.state.changelog = payload;
      return ui.data;
    }
    ui.data = getFallbackChangelogData(langShort === 'en');
    ui.lang = langShort;
  } catch (err) {
    ui.error = err?.message || '';
    if (!ui.data || ui.lang !== langShort) {
      ui.data = getFallbackChangelogData(langShort === 'en');
      ui.lang = langShort;
    }
  } finally {
    ui.loading = false;
  }
  return ui.data;
}

function getNormalizedGroups(rel) {
  const features = Array.isArray(rel?.features) ? rel.features.filter(Boolean) : [];
  const uiAssets = Array.isArray(rel?.uiAssets) ? rel.uiAssets.filter(Boolean) : [];
  const fixes = Array.isArray(rel?.fixes) ? rel.fixes.filter(Boolean) : [];

  if (features.length > 0 || uiAssets.length > 0 || fixes.length > 0) {
    return { features, uiAssets, fixes };
  }

  const changes = Array.isArray(rel?.changes) ? rel.changes : [];
  return {
    features: changes.filter((c) => c?.category === 'features' || c?.tag === 'new').map((c) => c.text).filter(Boolean),
    uiAssets: changes.filter((c) => c?.category === 'ui' || c?.tag === 'improved').map((c) => c.text).filter(Boolean),
    fixes: changes.filter((c) => c?.category === 'fixes' || c?.tag === 'fixed').map((c) => c.text).filter(Boolean)
  };
}

function renderReleaseSectionHtml(items, tagKey, label, icon) {
  if (!items || items.length === 0) return '';
  return `
    <div class="a2-changelog-section">
      <div class="a2-changelog-section-head">
        <span class="a2-changelog-tag a2-changelog-tag--${tagKey}">${icon} ${escapeHtml(label)}</span>
        <span class="mono muted" style="font-size:0.7rem;">${items.length}</span>
      </div>
      <ul class="a2-changelog-list">
        ${items.map((line) => `<li>${escapeHtml(line)}</li>`).join('')}
      </ul>
    </div>
  `;
}

function renderReleaseCardHtml(rel, ctx, isModal = false) {
  const isEn = isEnglish(ctx);
  const { features, uiAssets, fixes } = getNormalizedGroups(rel);
  const catFilter = ui.selectedCategory || 'all';

  const showFeatures = (catFilter === 'all' || catFilter === 'features') && features.length > 0;
  const showUi = (catFilter === 'all' || catFilter === 'ui') && uiAssets.length > 0;
  const showFixes = (catFilter === 'all' || catFilter === 'fixes') && fixes.length > 0;

  if (!showFeatures && !showUi && !showFixes) return '';

  const tagLabel = rel.tag || (rel.version ? `v${rel.version}` : 'Release');
  const dateLabel = formatReleaseDate(rel.releaseDate, isEn);
  const releaseUrl = rel.releaseUrl || `${GITHUB_RELEASES_URL}/tag/${encodeURIComponent(tagLabel)}`;

  return `
    <article class="a2-changelog-card ${rel.isLatest ? 'is-latest' : ''} ${isModal ? 'is-compact' : ''}">
      <div class="a2-changelog-node" aria-hidden="true"></div>
      <div class="a2-changelog-card-head">
        <div class="a2-changelog-ver-group">
          <span class="a2-changelog-ver-pill mono">${escapeHtml(tagLabel)}</span>
          ${rel.isLatest ? `<span class="a2-changelog-latest-badge">✦ ${tr(ctx, 'Aktuell', 'Latest')}</span>` : ''}
          ${dateLabel ? `<span class="a2-changelog-date mono">📅 ${escapeHtml(dateLabel)}</span>` : ''}
          ${rel.source === 'curated+github' || rel.source === 'github'
            ? `<span class="a2-changelog-sync-pill" title="GitHub Releases">✓ GitHub</span>`
            : ''}
        </div>
        <a class="btn btn-xs" href="${escapeHtml(releaseUrl)}" target="_blank" rel="noopener noreferrer">
          ↗ GitHub Release
        </a>
      </div>

      ${rel.title ? `<h3 class="a2-changelog-title">${escapeHtml(rel.title)}</h3>` : ''}
      ${rel.summary ? `<p class="a2-changelog-summary">${escapeHtml(rel.summary)}</p>` : ''}

      <div class="a2-changelog-sections">
        ${showFeatures ? renderReleaseSectionHtml(features, 'new', tr(ctx, 'Neu · Features', 'New · Features'), '✨') : ''}
        ${showUi ? renderReleaseSectionHtml(uiAssets, 'improved', tr(ctx, 'Verbessert · UI & Assets', 'Improved · UI & Assets'), '🎨') : ''}
        ${showFixes ? renderReleaseSectionHtml(fixes, 'fixed', tr(ctx, 'Behoben · Fixes', 'Fixed · Fixes'), '🛠') : ''}
      </div>
    </article>
  `;
}

function renderChangelogBodyHtml(ctx, { isModal = false } = {}) {
  const data = ui.data;
  const releases = Array.isArray(data?.releases) ? data.releases : [];
  const filteredByVer = ui.selectedVersion === 'all'
    ? releases
    : releases.filter((r) => r.tag === ui.selectedVersion || r.version === ui.selectedVersion);

  const cardsHtml = filteredByVer
    .map((rel) => renderReleaseCardHtml(rel, ctx, isModal))
    .filter(Boolean)
    .join('');

  const catOptions = [
    { id: 'all', label: tr(ctx, 'Alle Änderungen', 'All Changes') },
    { id: 'features', label: `✨ ${tr(ctx, 'Neu', 'New')}` },
    { id: 'ui', label: `🎨 ${tr(ctx, 'Verbessert', 'Improved')}` },
    { id: 'fixes', label: `🛠 ${tr(ctx, 'Behoben', 'Fixed')}` }
  ];

  return `
    <div class="a2-changelog-controls">
      <div class="a2-changelog-pills" role="tablist" aria-label="${tr(ctx, 'Version filtern', 'Filter version')}">
        <button type="button" class="a2-changelog-pill ${ui.selectedVersion === 'all' ? 'active' : ''}" data-cl-ver="all">
          ${tr(ctx, 'Alle Versionen', 'All Versions')} <span class="mono" style="opacity:0.7;">(${releases.length})</span>
        </button>
        ${releases.map((r) => `
          <button type="button" class="a2-changelog-pill mono ${ui.selectedVersion === r.tag ? 'active' : ''}" data-cl-ver="${escapeHtml(r.tag)}">
            ${escapeHtml(r.tag)}${r.isLatest ? ' ✦' : ''}
          </button>
        `).join('')}
      </div>

      <div class="a2-changelog-cat-pills">
        ${catOptions.map((c) => `
          <button type="button" class="a2-changelog-cat-btn ${ui.selectedCategory === c.id ? 'active' : ''}" data-cl-cat="${c.id}">
            ${escapeHtml(c.label)}
          </button>
        `).join('')}
      </div>
    </div>

    ${ui.loading && releases.length === 0 ? `
      <div class="a2-changelog-timeline">
        <div class="card skeleton-shimmer" style="height:180px;"></div>
        <div class="card skeleton-shimmer" style="height:150px;"></div>
      </div>
    ` : cardsHtml ? `
      <div class="a2-changelog-timeline">
        ${cardsHtml}
      </div>
    ` : `
      <div class="card" style="text-align:center;padding:2rem 1rem;">
        <div style="font-size:1.4rem;margin-bottom:0.35rem;">📋</div>
        <div style="font-weight:700;">${tr(ctx, 'Keine Einträge für diesen Filter', 'No entries for this filter')}</div>
      </div>
    `}
  `;
}

function wireChangelogFilterEvents(root, ctx, rerenderFn) {
  root.querySelectorAll('[data-cl-ver]').forEach((btn) => {
    btn.addEventListener('click', () => {
      ui.selectedVersion = btn.dataset.clVer || 'all';
      rerenderFn();
    });
  });

  root.querySelectorAll('[data-cl-cat]').forEach((btn) => {
    btn.addEventListener('click', () => {
      ui.selectedCategory = btn.dataset.clCat || 'all';
      rerenderFn();
    });
  });

  root.querySelector('[data-cl-refresh]')?.addEventListener('click', async () => {
    await fetchChangelogData(ctx, { force: true });
    rerenderFn();
  });

  root.querySelector('[data-cl-open-patcher]')?.addEventListener('click', () => {
    closeChangelogModal();
    ctx?.openPatcherModal?.();
  });
}

function paintPage(container, ctx) {
  if (!container) return;
  const curVer = ui.data?.currentVersion || ctx?.state?.health?.version || CHANGELOG_VERSION;
  const releasesUrl = ui.data?.githubReleasesUrl || GITHUB_RELEASES_URL;

  container.innerHTML = `
    <div class="a2-changelog-page" data-changelog-root>
      <div class="a2-changelog-hero">
        <div class="a2-changelog-hero-left">
          <div class="a2-changelog-kicker">
            <span>📋</span>
            <span>${tr(ctx, 'AetherLog Patch Notes & Verlauf', 'AetherLog Patch Notes & History')}</span>
            <span class="mono">· v${escapeHtml(curVer)}</span>
          </div>
          <h1 class="a2-changelog-hero-title">${tr(ctx, 'Was ist neu in AetherLog?', "What's New in AetherLog?")}</h1>
          <p class="a2-changelog-hero-sub">
            ${tr(
              ctx,
              'Vollständiger Release-Verlauf mit allen neuen Features, Bugfixes sowie PlayNC-UI- & Asset-Upgrades — automatisch synchronisiert mit GitHub Releases.',
              'Complete release history covering every new feature, bug fix, and PlayNC UI & asset upgrade — automatically synced with GitHub Releases.'
            )}
          </p>
        </div>
        <div class="a2-changelog-hero-actions">
          <button type="button" class="btn btn-sm" data-cl-refresh ${ui.loading ? 'disabled' : ''}>
            ↻ ${tr(ctx, 'Aktualisieren', 'Refresh')}
          </button>
          <button type="button" class="btn btn-sm" data-cl-open-patcher>
            ⬇ ${tr(ctx, 'Patcher öffnen', 'Open Patcher')}
          </button>
          <a class="btn btn-sm btn-primary" href="${escapeHtml(releasesUrl)}" target="_blank" rel="noopener noreferrer">
            ↗ GitHub Releases
          </a>
        </div>
      </div>

      ${renderChangelogBodyHtml(ctx, { isModal: false })}
    </div>
  `;

  wireChangelogFilterEvents(container, ctx, () => paintPage(container, ctx));
}

function closeChangelogModal() {
  ui.modalOpen = false;
  const root = document.getElementById('changelog-modal-root');
  if (root) {
    root.innerHTML = '';
    root.setAttribute('aria-hidden', 'true');
  }
}

function paintModal(ctx) {
  const root = document.getElementById('changelog-modal-root');
  if (!root || !ui.modalOpen) return;
  root.setAttribute('aria-hidden', 'false');

  const curVer = ui.data?.currentVersion || ctx?.state?.health?.version || CHANGELOG_VERSION;
  const releasesUrl = ui.data?.githubReleasesUrl || GITHUB_RELEASES_URL;

  root.innerHTML = `
    <div class="a2-changelog-modal-backdrop" data-cl-modal-close>
      <div class="a2-changelog-modal" role="dialog" aria-modal="true" aria-label="AetherLog Changelog">
        <div class="a2-changelog-modal-header">
          <div class="flex gap-sm" style="align-items:center;">
            <div class="brand-emblem" style="width:34px;height:34px;font-size:0.88rem;">📋</div>
            <div>
              <h2 style="margin:0;font-size:1.05rem;font-weight:800;color:#f8fafc;">
                ${tr(ctx, 'AetherLog Changelog', 'AetherLog Changelog')}
                <span class="a2-changelog-ver-pill mono" style="margin-left:6px;font-size:0.72rem;">v${escapeHtml(curVer)}</span>
              </h2>
              <div class="muted" style="font-size:0.73rem;">polearmstrong/AetherLog · ${tr(ctx, 'Patch Notes & Releases', 'Patch Notes & Releases')}</div>
            </div>
          </div>
          <div class="flex gap-sm" style="align-items:center;">
            <button type="button" class="btn btn-xs" data-cl-open-full>
              ⤢ ${tr(ctx, 'Vollansicht', 'Full View')}
            </button>
            <a class="btn btn-xs" href="${escapeHtml(releasesUrl)}" target="_blank" rel="noopener noreferrer">
              ↗ GitHub
            </a>
            <button type="button" class="btn btn-xs" data-cl-modal-close-btn title="${tr(ctx, 'Schließen', 'Close')}">✕</button>
          </div>
        </div>
        <div class="a2-changelog-modal-body">
          ${renderChangelogBodyHtml(ctx, { isModal: true })}
        </div>
      </div>
    </div>
  `;

  root.querySelector('[data-cl-modal-close]')?.addEventListener('click', (e) => {
    if (e.target === e.currentTarget) closeChangelogModal();
  });
  root.querySelector('[data-cl-modal-close-btn]')?.addEventListener('click', closeChangelogModal);
  root.querySelector('[data-cl-open-full]')?.addEventListener('click', () => {
    closeChangelogModal();
    ctx?.navigate?.('changelog');
  });

  wireChangelogFilterEvents(root, ctx, () => paintModal(ctx));
}

function attachGlobalListenersOnce() {
  if (ui.langListenerAttached || typeof window === 'undefined') return;
  ui.langListenerAttached = true;

  window.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && ui.modalOpen) {
      closeChangelogModal();
    }
  });

  window.addEventListener('aetherlog:language-changed', () => {
    ui.data = null;
    ui.lang = '';
    if (ui.activeContainer && ui.activeCtx && ui.activeContainer.querySelector('[data-changelog-root]')) {
      void renderChangelog(ui.activeContainer, ui.activeCtx);
    }
    if (ui.modalOpen && ui.activeCtx) {
      void openChangelogModal(ui.activeCtx);
    }
  });
}

export async function renderChangelog(container, ctx) {
  attachGlobalListenersOnce();
  ui.activeContainer = container;
  ui.activeCtx = ctx;
  markChangelogSeen(CHANGELOG_VERSION);

  paintPage(container, ctx);
  await fetchChangelogData(ctx);
  if (!container.querySelector('[data-changelog-root]')) return;
  paintPage(container, ctx);
}

export async function openChangelogModal(ctx) {
  attachGlobalListenersOnce();
  ui.activeCtx = ctx;
  ui.modalOpen = true;
  markChangelogSeen(CHANGELOG_VERSION);

  paintModal(ctx);
  await fetchChangelogData(ctx);
  if (ui.modalOpen) {
    paintModal(ctx);
  }
}
