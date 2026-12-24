// AetherLog v6.1 — Personal Build Planner & Local Game Data / Client Importer View

import { rarityInfo } from '../state.js';

const AION2_CLASSES = [
  'Templar', 'Gladiator', 'Assassin', 'Ranger',
  'Sorcerer', 'Spiritmaster', 'Cleric', 'Chanter', 'Brawler'
];

const ROLES = ['Sanctuary Raid', 'Transcendence', 'Abyss PvP', 'Nightmare / Solo'];
const DB_CATEGORIES = ['all', 'item', 'skill', 'stigma', 'boss'];

const SAMPLE_IMPORT_JSON = JSON.stringify([
  {
    id: 'custom-ludra-orb',
    name: "Ludra's Abyssal Forge Orb",
    category: 'item',
    subCategory: 'Weapon · Orb',
    rarity: 'Heroic',
    description: 'Drop aus dem 10-Spieler Sanctuary Raid Abyssal Forge: Ludra. Kompatibel mit +15 Enhancement, Amplification & Superior Manastones.',
    stats: { 'Magic Boost': '+485', 'Crit Spell': '+190', 'PvE Potential': '+12%' },
    source: 'imported'
  }
], null, 2);

const ui = {
  subTab: 'builds', // builds | gamedata
  filterClass: 'Alle',
  filterRole: 'Alle',
  editorOpen: false,
  editingId: null,
  draft: null,
  dbLoaded: false,
  dbLoading: false,
  dbQuery: '',
  dbCategory: 'all',
  dbEntries: [],
  dbStats: null,
  importerOpen: false,
  importJson: '',
  clientPath: '',
  importBusy: false,
  importResult: null,
  importOk: true,
  importFoundFiles: []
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
  if (ctx?.classColor) return ctx.classColor(className);
  return ctx?.state?.settings?.classColors?.[className] || '#8b5cf6';
}

function getRarity(rarity) {
  return rarityInfo(rarity || 'Common');
}

function defaultBuildDraft() {
  return {
    id: '',
    name: '',
    className: 'Sorcerer',
    role: 'Sanctuary Raid',
    coreSkills: [],
    stigmas: [],
    gearWishlist: [],
    daevanionNotes: '',
    rotationNotes: '',
    pinned: false
  };
}

function parseTagList(raw) {
  return String(raw || '')
    .split(/[\n,]+/)
    .map((s) => s.trim())
    .filter(Boolean);
}

function renderTagEditorField(fieldName, label, items, placeholder) {
  const list = Array.isArray(items) ? items : [];
  return `
    <div style="margin-bottom:10px;">
      <label style="display:block;font-size:0.8em;opacity:0.75;margin-bottom:4px;">${label}</label>
      <div style="display:flex;flex-wrap:wrap;gap:6px;margin-bottom:6px;">
        ${list.map((tag, idx) => `
          <span class="pill" style="display:inline-flex;align-items:center;gap:6px;font-size:0.8em;">
            ${esc(tag)}
            <button type="button" data-remove-tag="${fieldName}|${idx}" style="background:none;border:none;color:inherit;cursor:pointer;padding:0;opacity:0.75;">✕</button>
          </span>
        `).join('')}
      </div>
      <div style="display:flex;gap:6px;">
        <input class="input" data-tag-input="${fieldName}" placeholder="${esc(placeholder)}" style="flex:1;" />
        <button type="button" class="btn btn-ghost" data-add-tag="${fieldName}">+ Add</button>
      </div>
    </div>
  `;
}

function renderBuildEditorHtml(ctx) {
  const t = ctx.t || ((de) => de);
  if (!ui.editorOpen || !ui.draft) return '';
  const d = ui.draft;

  return `
    <div class="card" style="padding:18px;margin-bottom:16px;border:1px solid var(--accent, #8b5cf6);">
      <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:12px;">
        <h3 style="margin:0;">${ui.editingId ? t('Build bearbeiten', 'Edit Build') : t('Neuen Build erstellen', 'Create New Build')}</h3>
        <button type="button" class="btn btn-ghost" data-close-build-editor style="padding:4px 10px;">✕</button>
      </div>
      <form data-build-form>
        <div class="grid-3" style="gap:12px;margin-bottom:12px;">
          <div>
            <label style="display:block;font-size:0.8em;opacity:0.75;margin-bottom:4px;">${t('Build-Name', 'Build Name')} *</label>
            <input class="input" name="name" required value="${esc(d.name)}" placeholder="${t('z.B. Burst Flame Sorcerer', 'e.g. Burst Flame Sorcerer')}" style="width:100%;" />
          </div>
          <div>
            <label style="display:block;font-size:0.8em;opacity:0.75;margin-bottom:4px;">${t('Klasse', 'Class')}</label>
            <select class="select" name="className" style="width:100%;">
              ${AION2_CLASSES.map((c) => `<option value="${c}" ${d.className === c ? 'selected' : ''}>${c}</option>`).join('')}
            </select>
          </div>
          <div>
            <label style="display:block;font-size:0.8em;opacity:0.75;margin-bottom:4px;">${t('Rolle / Einsatz', 'Role')}</label>
            <select class="select" name="role" style="width:100%;">
              ${ROLES.map((r) => `<option value="${r}" ${d.role === r ? 'selected' : ''}>${r}</option>`).join('')}
            </select>
          </div>
        </div>

        <div class="grid-3" style="gap:12px;">
          ${renderTagEditorField('coreSkills', t('Kern-Skills (Tags)', 'Core Skills (Tags)'), d.coreSkills, t('Skill eingeben & + Add...', 'Type skill & + Add...'))}
          ${renderTagEditorField('stigmas', t('Stigmas (Tags)', 'Stigmas (Tags)'), d.stigmas, t('Stigma eingeben & + Add...', 'Type stigma & + Add...'))}
          ${renderTagEditorField('gearWishlist', t('Gear Wishlist (Tags)', 'Gear Wishlist (Tags)'), d.gearWishlist, t('Item eingeben & + Add...', 'Type gear item & + Add...'))}
        </div>

        <div class="grid-2" style="gap:12px;margin-bottom:12px;">
          <div>
            <label style="display:block;font-size:0.8em;opacity:0.75;margin-bottom:4px;">${t('Daevanion-Board Notizen (Empyrean Lords)', 'Daevanion Board Notes (Empyrean Lords)')}</label>
            <textarea class="input" name="daevanionNotes" rows="3" style="width:100%;resize:vertical;" placeholder="${t('Nezekan, Zikel, Vaizel, Triniel, Azphel, Ariel Pfade...', 'Nezekan, Zikel, Vaizel, Triniel, Azphel, Ariel board priorities...')}">${esc(d.daevanionNotes)}</textarea>
          </div>
          <div>
            <label style="display:block;font-size:0.8em;opacity:0.75;margin-bottom:4px;">${t('Rotation & Spielweise', 'Rotation & Playstyle Notes')}</label>
            <textarea class="input" name="rotationNotes" rows="3" style="width:100%;resize:vertical;" placeholder="${t('Opener, Burst-Fenster, Cooldowns...', 'Opener, burst window, cooldowns...')}">${esc(d.rotationNotes)}</textarea>
          </div>
        </div>

        <div style="display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;">
          <label style="display:flex;align-items:center;gap:6px;font-size:0.88em;cursor:pointer;">
            <input type="checkbox" name="pinned" ${d.pinned ? 'checked' : ''} />
            <span>📌 ${t('Auf dem Dashboard anpinnen', 'Pin to Dashboard')}</span>
          </label>
          <div style="display:flex;gap:8px;">
            <button type="button" class="btn btn-ghost" data-close-build-editor>${t('Abbrechen', 'Cancel')}</button>
            <button type="submit" class="btn btn-primary">${t('Build speichern', 'Save Build')}</button>
          </div>
        </div>
      </form>
    </div>
  `;
}

function renderBuildsTabHtml(ctx) {
  const t = ctx.t || ((de) => de);
  const allBuilds = Array.isArray(ctx.state?.builds) ? ctx.state.builds : [];
  const filtered = allBuilds
    .filter((b) => {
      if (ui.filterClass !== 'Alle' && b.className !== ui.filterClass) return false;
      if (ui.filterRole !== 'Alle' && b.role !== ui.filterRole) return false;
      return true;
    })
    .sort((a, b) => Number(Boolean(b.pinned)) - Number(Boolean(a.pinned)));

  return `
    <div class="card" style="padding:14px 16px;margin-bottom:14px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;">
        <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap;">
          <select class="select" data-build-filter-class style="width:auto;min-width:160px;">
            <option value="Alle">${t('Alle Klassen', 'All Classes')}</option>
            ${AION2_CLASSES.map((c) => `<option value="${c}" ${ui.filterClass === c ? 'selected' : ''}>${c}</option>`).join('')}
          </select>
          <select class="select" data-build-filter-role style="width:auto;min-width:150px;">
            <option value="Alle">${t('Alle Rollen', 'All Roles')}</option>
            ${ROLES.map((r) => `<option value="${r}" ${ui.filterRole === r ? 'selected' : ''}>${r}</option>`).join('')}
          </select>
          <span class="pill">${filtered.length} / ${allBuilds.length}</span>
        </div>
        <button type="button" class="btn btn-primary" data-new-build>+ ${t('Neuer Build', 'New Build')}</button>
      </div>
    </div>

    ${renderBuildEditorHtml(ctx)}

    ${filtered.length === 0
      ? `<div class="card" style="padding:32px;text-align:center;opacity:0.72;">
           <div style="font-size:1.05em;margin-bottom:6px;">${t('Keine Builds für diesen Filter.', 'No builds match this filter.')}</div>
           <div style="font-size:0.88em;">${t('Erstelle deinen ersten Aion 2 Build mit "+ Neuer Build".', 'Create your first Aion 2 build using "+ New Build".')}</div>
         </div>`
      : `<div class="grid-2" style="gap:14px;">
          ${filtered.map((b) => {
            const color = getClassColor(ctx, b.className);
            const skills = Array.isArray(b.coreSkills) ? b.coreSkills : [];
            const stigmas = Array.isArray(b.stigmas) ? b.stigmas : [];
            const gear = Array.isArray(b.gearWishlist) ? b.gearWishlist : [];
            const updated = b.updatedAtUtc ? new Date(b.updatedAtUtc).toLocaleDateString() : '';

            return `
              <div class="card" style="padding:16px;border-top:3px solid ${color};display:flex;flex-direction:column;gap:10px;">
                <div style="display:flex;align-items:flex-start;justify-content:space-between;gap:8px;">
                  <div>
                    <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:4px;">
                      <h3 style="margin:0;font-size:1.08em;">${esc(b.name)}</h3>
                      <span class="badge" style="background:${color}22;color:${color};border:1px solid ${color}55;">${esc(b.className)}</span>
                      <span class="pill" style="font-size:0.76em;">${esc(b.role)}</span>
                    </div>
                    ${updated ? `<div style="font-size:0.75em;opacity:0.6;">${t('Aktualisiert', 'Updated')}: ${esc(updated)}</div>` : ''}
                  </div>
                  <div style="display:flex;gap:4px;flex-shrink:0;">
                    <button type="button" class="btn ${b.pinned ? 'btn-primary' : 'btn-ghost'}" data-build-pin="${esc(b.id)}" style="padding:4px 8px;font-size:0.82em;" title="${t('Dashboard Pin', 'Pin to Dashboard')}">
                      ${b.pinned ? '📌' : '📍'}
                    </button>
                    <button type="button" class="btn btn-ghost" data-build-edit="${esc(b.id)}" style="padding:4px 8px;font-size:0.82em;" title="${t('Bearbeiten', 'Edit')}">✎</button>
                    <button type="button" class="btn btn-danger" data-build-delete="${esc(b.id)}" style="padding:4px 8px;font-size:0.82em;" title="${t('Löschen', 'Delete')}">✕</button>
                  </div>
                </div>

                ${skills.length ? `
                  <div>
                    <div style="font-size:0.76em;opacity:0.68;margin-bottom:4px;">⚡ ${t('Kern-Skills', 'Core Skills')}</div>
                    <div style="display:flex;flex-wrap:wrap;gap:5px;">
                      ${skills.map((s) => `<span class="pill" style="font-size:0.78em;border-color:${color}44;">${esc(s)}</span>`).join('')}
                    </div>
                  </div>` : ''}

                ${stigmas.length ? `
                  <div>
                    <div style="font-size:0.76em;opacity:0.68;margin-bottom:4px;">✨ ${t('Stigmas', 'Stigmas')}</div>
                    <div style="display:flex;flex-wrap:wrap;gap:5px;">
                      ${stigmas.map((s) => `<span class="badge" style="background:rgba(192,132,252,0.14);color:#d8b4fe;border:1px solid rgba(192,132,252,0.38);font-size:0.76em;">${esc(s)}</span>`).join('')}
                    </div>
                  </div>` : ''}

                ${gear.length ? `
                  <div>
                    <div style="font-size:0.76em;opacity:0.68;margin-bottom:4px;">🛡 ${t('Gear Wishlist', 'Gear Wishlist')}</div>
                    <div style="display:flex;flex-wrap:wrap;gap:5px;">
                      ${gear.map((g) => `<span class="badge" style="background:rgba(251,146,60,0.12);color:#fdba74;border:1px solid rgba(251,146,60,0.38);font-size:0.76em;">${esc(g)}</span>`).join('')}
                    </div>
                  </div>` : ''}

                ${b.daevanionNotes ? `
                  <div class="panel" style="padding:8px 10px;font-size:0.84em;">
                    <div style="font-size:0.78em;opacity:0.68;margin-bottom:2px;">💠 ${t('Daevanion-Notizen', 'Daevanion Notes')}</div>
                    <div style="white-space:pre-wrap;">${esc(b.daevanionNotes)}</div>
                  </div>` : ''}

                ${b.rotationNotes ? `
                  <div class="panel" style="padding:8px 10px;font-size:0.84em;">
                    <div style="font-size:0.78em;opacity:0.68;margin-bottom:2px;">🔄 ${t('Rotation', 'Rotation')}</div>
                    <div style="white-space:pre-wrap;">${esc(b.rotationNotes)}</div>
                  </div>` : ''}
              </div>`;
          }).join('')}
        </div>`
    }
  `;
}

function renderGameDataTabHtml(ctx) {
  const t = ctx.t || ((de) => de);
  const entries = Array.isArray(ui.dbEntries) ? ui.dbEntries : [];
  const catLabel = (c) => {
    if (c === 'all') return t('Alle', 'All');
    if (c === 'item') return t('Items', 'Items');
    if (c === 'skill') return t('Skills', 'Skills');
    if (c === 'stigma') return t('Stigmas', 'Stigmas');
    if (c === 'boss') return t('Bosse', 'Bosses');
    return c;
  };

  return `
    <div class="card" style="padding:14px 16px;margin-bottom:14px;">
      <div style="display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;margin-bottom:10px;">
        <form data-db-search-form style="display:flex;gap:8px;flex:1;min-width:240px;">
          <input class="input" name="q" value="${esc(ui.dbQuery)}" placeholder="${t('Items, Skills, Stigmas oder Bosse durchsuchen...', 'Search items, skills, stigmas or bosses...')}" style="flex:1;" />
          <button type="submit" class="btn btn-primary">🔍 ${t('Suchen', 'Search')}</button>
        </form>
        <button type="button" class="btn ${ui.importerOpen ? 'btn-primary' : 'btn-ghost'}" data-toggle-importer>
          📥 ${t('Datamine / Client-Importer', 'Datamine / Client Importer')} ${ui.importerOpen ? '▲' : '▼'}
        </button>
      </div>
      <div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">
        <div class="tabs" style="margin:0;">
          ${DB_CATEGORIES.map((c) => `
            <button type="button" class="tab-btn ${ui.dbCategory === c ? 'active' : ''}" data-db-cat="${c}">
              ${catLabel(c)}
            </button>
          `).join('')}
        </div>
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
          ${ui.dbStats ? `
            <span class="badge badge-accent" style="font-variant-numeric:tabular-nums;">
              📚 ${Number(ui.dbStats.skillsCount || 0).toLocaleString()} ${t('echte Aion-2-Skills', 'real Aion 2 skills')} · ${Number(ui.dbStats.mobsCount || 0).toLocaleString()} ${t('Mobs/Bosse geladen', 'mobs/bosses loaded')}
            </span>` : ''}
          <span class="pill">${entries.length} ${t('Treffer', 'results')}</span>
        </div>
      </div>
    </div>

    ${ui.importerOpen ? `
      <div class="card" style="padding:16px;margin-bottom:14px;border:1px solid var(--accent, #8b5cf6);">
        <h3 style="margin:0 0 10px 0;">📥 ${t('Lokale Spieldaten importieren & Client scannen', 'Import Local Game Data & Scan Client')}</h3>
        <div class="grid-2" style="gap:14px;">
          <div class="panel" style="padding:12px;">
            <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:6px;gap:8px;">
              <strong>${t('1. JSON-Tabelle importieren', '1. Import JSON Array')}</strong>
              <div style="display:flex;gap:6px;">
                <button type="button" class="btn btn-ghost" data-fill-sample style="padding:3px 8px;font-size:0.78em;">${t('Beispiel einfügen', 'Insert Sample')}</button>
                <label class="btn btn-ghost" style="padding:3px 8px;font-size:0.78em;cursor:pointer;">
                  📂 .json
                  <input type="file" accept=".json,application/json" data-import-file style="display:none;" />
                </label>
              </div>
            </div>
            <textarea class="input" data-import-json rows="6" style="width:100%;font-family:monospace;font-size:0.82em;resize:vertical;margin-bottom:8px;" placeholder='[{"id":"...","name":"...","category":"item","rarity":"Heroic","stats":{}}]'>${esc(ui.importJson)}</textarea>
            <button type="button" class="btn btn-primary" data-import-json-btn ${ui.importBusy ? 'disabled' : ''}>
              ${ui.importBusy ? t('Importiere...', 'Importing...') : t('JSON importieren', 'Import JSON')}
            </button>
          </div>

          <div class="panel" style="padding:12px;display:flex;flex-direction:column;justify-content:space-between;">
            <div>
              <strong style="display:block;margin-bottom:6px;">${t('2. Lokalen Aion 2 Client-Ordner scannen', '2. Scan Local Aion 2 Install Folder')}</strong>
              <div style="font-size:0.82em;opacity:0.72;margin-bottom:10px;">
                ${t('Nur-Lese-Scan nach lokalen .pak / .json Datendateien in deinem Aion 2 Installationsverzeichnis.', 'Read-only scan for local .pak / .json data files inside your Aion 2 install folder.')}
              </div>
              <label style="display:block;font-size:0.78em;opacity:0.72;margin-bottom:4px;">${t('Aion 2 Installationspfad', 'Aion 2 Install Path')}</label>
              <input class="input" data-client-path value="${esc(ui.clientPath)}" placeholder="C:\\Program Files\\NCSOFT\\Aion2" style="width:100%;font-family:monospace;margin-bottom:10px;" />
            </div>
            <div>
              <button type="button" class="btn btn-primary" data-scan-client-btn ${ui.importBusy ? 'disabled' : ''}>
                🔍 ${t('Client-Ordner scannen', 'Scan Client Folder')}
              </button>
            </div>
          </div>
        </div>
        ${ui.importResult ? `
          <div style="margin-top:12px;padding:10px 12px;border-radius:8px;background:${ui.importOk ? 'rgba(34,197,94,0.12)' : 'rgba(245,158,11,0.12)'};border:1px solid ${ui.importOk ? 'rgba(34,197,94,0.4)' : 'rgba(245,158,11,0.45)'};font-size:0.86em;">
            <div>${esc(ui.importResult)}</div>
            ${Array.isArray(ui.importFoundFiles) && ui.importFoundFiles.length ? `
              <div style="margin-top:8px;max-height:140px;overflow-y:auto;font-family:monospace;font-size:0.82em;opacity:0.85;display:flex;flex-direction:column;gap:2px;">
                ${ui.importFoundFiles.slice(0, 30).map((f) => `<div>• ${esc(f.relativePath || f.name)} (${esc(f.sizeKb)} KB)</div>`).join('')}
              </div>` : ''}
          </div>` : ''}
      </div>` : ''}

    ${ui.dbLoading
      ? `<div class="card" style="padding:28px;text-align:center;opacity:0.7;">${t('Durchsuche lokale Datenbank...', 'Searching local database...')}</div>`
      : entries.length === 0
        ? `<div class="card" style="padding:28px;text-align:center;opacity:0.7;">${t('Keine passenden Einträge gefunden.', 'No matching game data entries found.')}</div>`
        : `<div class="grid-3" style="gap:12px;">
            ${entries.map((entry) => {
              const r = getRarity(entry.rarity);
              const stats = entry.stats && typeof entry.stats === 'object' ? Object.entries(entry.stats) : [];
              return `
                <div class="card" style="padding:14px;border:1px solid ${r.border};background:${r.bg};display:flex;flex-direction:column;gap:8px;">
                  <div style="display:flex;align-items:flex-start;justify-content:space-between;gap:8px;">
                    <strong style="color:${r.color};font-size:1em;">${esc(entry.name)}</strong>
                    <span class="badge" style="background:${r.color}24;color:${r.color};border:1px solid ${r.border};font-size:0.72em;flex-shrink:0;">${esc(entry.rarity || 'Common')}</span>
                  </div>
                  <div style="display:flex;gap:6px;flex-wrap:wrap;font-size:0.76em;">
                    <span class="pill" style="text-transform:uppercase;">${esc(entry.category)}</span>
                    ${entry.subCategory ? `<span class="pill">${esc(entry.subCategory)}</span>` : ''}
                    <span class="pill" style="opacity:0.72;">${esc(entry.source || 'builtin')}</span>
                  </div>
                  ${entry.description ? `<div style="font-size:0.84em;opacity:0.85;line-height:1.4;">${esc(entry.description)}</div>` : ''}
                  ${stats.length ? `
                    <div style="display:flex;flex-wrap:wrap;gap:5px;margin-top:auto;padding-top:4px;">
                      ${stats.map(([k, v]) => `<span class="pill" style="font-size:0.75em;"><strong>${esc(k)}:</strong> ${esc(v)}</span>`).join('')}
                    </div>` : ''}
                </div>`;
            }).join('')}
          </div>`
    }
  `;
}

async function syncBuildsState(ctx) {
  const list = ctx.api?.getBuilds
    ? await ctx.api.getBuilds()
    : await fetch('/api/builds').then((r) => r.json());
  if (ctx.state) ctx.state.builds = Array.isArray(list) ? list : [];
}

async function loadGameDataStats(ctx) {
  try {
    const stats = ctx.api?.getGameDataStats
      ? await ctx.api.getGameDataStats()
      : await fetch('/api/gamedata/stats').then((r) => r.json());
    if (stats && typeof stats === 'object') {
      ui.dbStats = stats;
    }
  } catch {
    // ignore optional stats failure
  }
}

async function loadGameData(container, ctx) {
  ui.dbLoading = true;
  draw(container, ctx);
  try {
    const [data] = await Promise.all([
      ctx.api?.getGameData
        ? ctx.api.getGameData(ui.dbQuery, ui.dbCategory)
        : fetch(`/api/gamedata?q=${encodeURIComponent(ui.dbQuery)}&category=${encodeURIComponent(ui.dbCategory)}`).then((r) => r.json()),
      loadGameDataStats(ctx)
    ]);
    ui.dbEntries = Array.isArray(data) ? data : [];
    ui.dbLoaded = true;
  } catch (err) {
    ctx.notify?.(err?.message || 'Failed to load game data', 'error');
    ui.dbEntries = [];
  } finally {
    ui.dbLoading = false;
    if (container.querySelector('[data-builds-root]')) draw(container, ctx);
  }
}

function captureDraftFieldsFromDom(container) {
  const form = container.querySelector('[data-build-form]');
  if (!form || !ui.draft) return;
  const fd = new FormData(form);
  ui.draft.name = String(fd.get('name') || '');
  ui.draft.className = String(fd.get('className') || 'Sorcerer');
  ui.draft.role = String(fd.get('role') || 'Sanctuary Raid');
  ui.draft.daevanionNotes = String(fd.get('daevanionNotes') || '');
  ui.draft.rotationNotes = String(fd.get('rotationNotes') || '');
  ui.draft.pinned = fd.get('pinned') === 'on';
}

function draw(container, ctx) {
  const t = ctx.t || ((de) => de);
  const buildCount = Array.isArray(ctx.state?.builds) ? ctx.state.builds.length : 0;

  container.innerHTML = `
    <div data-builds-root>
      <div class="tabs" style="margin-bottom:14px;">
        <button type="button" class="tab-btn ${ui.subTab === 'builds' ? 'active' : ''}" data-builds-subtab="builds">
          📘 ${t('Meine Builds & Notizen', 'My Builds & Notes')} (${buildCount})
        </button>
        <button type="button" class="tab-btn ${ui.subTab === 'gamedata' ? 'active' : ''}" data-builds-subtab="gamedata">
          🗄 ${t('Lokale Datenbank & Client-Importer', 'Local Database & Client Importer')}
        </button>
      </div>
      ${ui.subTab === 'builds' ? renderBuildsTabHtml(ctx) : renderGameDataTabHtml(ctx)}
    </div>
  `;

  wireEvents(container, ctx);
}

function wireEvents(container, ctx) {
  const t = ctx.t || ((de) => de);

  container.querySelectorAll('[data-builds-subtab]').forEach((btn) => {
    btn.onclick = () => {
      ui.subTab = btn.getAttribute('data-builds-subtab') || 'builds';
      draw(container, ctx);
      if (ui.subTab === 'gamedata' && !ui.dbLoaded) {
        loadGameData(container, ctx);
      }
    };
  });

  // Builds tab handlers
  const classFilter = container.querySelector('[data-build-filter-class]');
  if (classFilter) {
    classFilter.onchange = (e) => {
      ui.filterClass = e.target.value;
      draw(container, ctx);
    };
  }

  const roleFilter = container.querySelector('[data-build-filter-role]');
  if (roleFilter) {
    roleFilter.onchange = (e) => {
      ui.filterRole = e.target.value;
      draw(container, ctx);
    };
  }

  const newBuildBtn = container.querySelector('[data-new-build]');
  if (newBuildBtn) {
    newBuildBtn.onclick = () => {
      ui.editingId = null;
      ui.draft = defaultBuildDraft();
      ui.editorOpen = true;
      draw(container, ctx);
    };
  }

  container.querySelectorAll('[data-close-build-editor]').forEach((btn) => {
    btn.onclick = () => {
      ui.editorOpen = false;
      ui.editingId = null;
      ui.draft = null;
      draw(container, ctx);
    };
  });

  // Tag add/remove inside build editor
  container.querySelectorAll('[data-add-tag]').forEach((btn) => {
    btn.onclick = () => {
      const field = btn.getAttribute('data-add-tag');
      const input = container.querySelector(`[data-tag-input="${field}"]`);
      if (!input || !ui.draft) return;
      const tags = parseTagList(input.value);
      if (!tags.length) return;
      captureDraftFieldsFromDom(container);
      ui.draft[field] = [...(ui.draft[field] || []), ...tags];
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-tag-input]').forEach((input) => {
    input.onkeydown = (e) => {
      if (e.key === 'Enter') {
        e.preventDefault();
        const field = input.getAttribute('data-tag-input');
        const addBtn = container.querySelector(`[data-add-tag="${field}"]`);
        addBtn?.click();
      }
    };
  });

  container.querySelectorAll('[data-remove-tag]').forEach((btn) => {
    btn.onclick = () => {
      const [field, idxStr] = (btn.getAttribute('data-remove-tag') || '').split('|');
      const idx = parseInt(idxStr, 10);
      if (!ui.draft || !Array.isArray(ui.draft[field])) return;
      captureDraftFieldsFromDom(container);
      ui.draft[field] = ui.draft[field].filter((_, i) => i !== idx);
      draw(container, ctx);
    };
  });

  // Submit build form
  const buildForm = container.querySelector('[data-build-form]');
  if (buildForm) {
    buildForm.onsubmit = async (e) => {
      e.preventDefault();
      captureDraftFieldsFromDom(container);
      if (!ui.draft?.name?.trim()) return;

      // Also include any un-added text currently typed in tag inputs
      for (const field of ['coreSkills', 'stigmas', 'gearWishlist']) {
        const inp = container.querySelector(`[data-tag-input="${field}"]`);
        if (inp && inp.value.trim()) {
          ui.draft[field] = [...(ui.draft[field] || []), ...parseTagList(inp.value)];
        }
      }

      const payload = {
        ...(ui.editingId ? { id: ui.editingId } : {}),
        name: ui.draft.name.trim(),
        className: ui.draft.className,
        role: ui.draft.role,
        coreSkills: ui.draft.coreSkills || [],
        stigmas: ui.draft.stigmas || [],
        gearWishlist: ui.draft.gearWishlist || [],
        daevanionNotes: ui.draft.daevanionNotes || '',
        rotationNotes: ui.draft.rotationNotes || '',
        pinned: Boolean(ui.draft.pinned),
        updatedAtUtc: new Date().toISOString()
      };

      try {
        if (ui.editingId) {
          await ctx.api.updateBuild(ui.editingId, payload);
          ctx.notify?.(t('Build aktualisiert!', 'Build updated!'), 'success');
        } else {
          await ctx.api.createBuild(payload);
          ctx.notify?.(t('Build erstellt!', 'Build created!'), 'success');
        }
        await syncBuildsState(ctx);
        ui.editorOpen = false;
        ui.editingId = null;
        ui.draft = null;
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || 'Build save failed', 'error');
      }
    };
  }

  container.querySelectorAll('[data-build-pin]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-build-pin');
      const b = (ctx.state?.builds || []).find((x) => x.id === id);
      if (!b) return;
      try {
        await ctx.api.updateBuild(id, { ...b, pinned: !b.pinned, updatedAtUtc: new Date().toISOString() });
        await syncBuildsState(ctx);
        ctx.notify?.(
          !b.pinned ? t('Build ans Dashboard gepinnt!', 'Build pinned to Dashboard!') : t('Build entpinnt.', 'Build unpinned.'),
          'info'
        );
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || 'Pin failed', 'error');
      }
    };
  });

  container.querySelectorAll('[data-build-edit]').forEach((btn) => {
    btn.onclick = () => {
      const id = btn.getAttribute('data-build-edit');
      const b = (ctx.state?.builds || []).find((x) => x.id === id);
      if (!b) return;
      ui.editingId = b.id;
      ui.draft = {
        ...defaultBuildDraft(),
        ...b,
        coreSkills: [...(b.coreSkills || [])],
        stigmas: [...(b.stigmas || [])],
        gearWishlist: [...(b.gearWishlist || [])]
      };
      ui.editorOpen = true;
      draw(container, ctx);
    };
  });

  container.querySelectorAll('[data-build-delete]').forEach((btn) => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-build-delete');
      try {
        await ctx.api.deleteBuild(id);
        await syncBuildsState(ctx);
        ctx.notify?.(t('Build gelöscht.', 'Build deleted.'), 'info');
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || 'Delete failed', 'error');
      }
    };
  });

  // Game data tab handlers
  const dbSearchForm = container.querySelector('[data-db-search-form]');
  if (dbSearchForm) {
    const qInput = dbSearchForm.querySelector('input[name="q"]');
    if (qInput) qInput.oninput = (e) => { ui.dbQuery = e.target.value; };
    dbSearchForm.onsubmit = (e) => {
      e.preventDefault();
      loadGameData(container, ctx);
    };
  }

  container.querySelectorAll('[data-db-cat]').forEach((btn) => {
    btn.onclick = () => {
      ui.dbCategory = btn.getAttribute('data-db-cat') || 'all';
      loadGameData(container, ctx);
    };
  });

  const toggleImp = container.querySelector('[data-toggle-importer]');
  if (toggleImp) {
    toggleImp.onclick = () => {
      ui.importerOpen = !ui.importerOpen;
      draw(container, ctx);
    };
  }

  const fillSample = container.querySelector('[data-fill-sample]');
  if (fillSample) {
    fillSample.onclick = () => {
      ui.importJson = SAMPLE_IMPORT_JSON;
      draw(container, ctx);
    };
  }

  const fileInput = container.querySelector('[data-import-file]');
  if (fileInput) {
    fileInput.onchange = async (e) => {
      const file = e.target.files?.[0];
      if (!file) return;
      try {
        ui.importJson = await file.text();
        draw(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || 'File read failed', 'error');
      }
    };
  }

  const jsonArea = container.querySelector('[data-import-json]');
  if (jsonArea) jsonArea.oninput = (e) => { ui.importJson = e.target.value; };

  const clientPathInput = container.querySelector('[data-client-path]');
  if (clientPathInput) clientPathInput.oninput = (e) => { ui.clientPath = e.target.value; };

  const importJsonBtn = container.querySelector('[data-import-json-btn]');
  if (importJsonBtn) {
    importJsonBtn.onclick = async () => {
      let parsed;
      try {
        parsed = JSON.parse(ui.importJson || '[]');
        if (!Array.isArray(parsed)) parsed = [parsed];
      } catch {
        ctx.notify?.(t('Ungültiges JSON-Format.', 'Invalid JSON format.'), 'error');
        return;
      }
      ui.importBusy = true;
      ui.importResult = null;
      ui.importFoundFiles = [];
      draw(container, ctx);
      try {
        const res = await ctx.api.importGameData({ entries: parsed });
        const count = res?.importedCount ?? res?.added ?? parsed.length;
        ui.importOk = res?.ok !== false;
        ui.importResult = res?.message || t(`${count} Einträge erfolgreich importiert!`, `Successfully imported ${count} entries!`);
        ctx.notify?.(ui.importResult, ui.importOk ? 'success' : 'warn');
        await loadGameData(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || 'Import failed', 'error');
      } finally {
        ui.importBusy = false;
        if (container.querySelector('[data-builds-root]')) draw(container, ctx);
      }
    };
  }

  const scanClientBtn = container.querySelector('[data-scan-client-btn]');
  if (scanClientBtn) {
    scanClientBtn.onclick = async () => {
      if (!ui.clientPath.trim()) {
        ctx.notify?.(t('Bitte gib einen Aion 2 Ordnerpfad an.', 'Please enter an Aion 2 install folder path.'), 'warn');
        return;
      }
      ui.importBusy = true;
      ui.importResult = null;
      ui.importFoundFiles = [];
      draw(container, ctx);
      try {
        const res = await ctx.api.importGameData({ scanClientPath: ui.clientPath.trim() });
        ui.importOk = res?.ok !== false;
        ui.importFoundFiles = Array.isArray(res?.foundFiles) ? res.foundFiles : [];
        const summary = res?.message
          || (ui.importFoundFiles.length
            ? t(`Scan abgeschlossen: ${ui.importFoundFiles.length} Dateien gefunden.`, `Scan complete: ${ui.importFoundFiles.length} files found.`)
            : t('Client-Scan abgeschlossen.', 'Client scan completed.'));
        ui.importResult = summary;
        ctx.notify?.(summary, ui.importOk ? 'success' : 'warn');
        await loadGameData(container, ctx);
      } catch (err) {
        ctx.notify?.(err?.message || 'Client scan failed', 'error');
      } finally {
        ui.importBusy = false;
        if (container.querySelector('[data-builds-root]')) draw(container, ctx);
      }
    };
  }
}

export function renderBuilds(container, ctx) {
  if (!ui.clientPath && ctx.state?.settings?.gameClientPath) {
    ui.clientPath = ctx.state.settings.gameClientPath;
  }
  draw(container, ctx);
  if (ui.subTab === 'gamedata' && !ui.dbLoaded) {
    loadGameData(container, ctx);
  }
}
