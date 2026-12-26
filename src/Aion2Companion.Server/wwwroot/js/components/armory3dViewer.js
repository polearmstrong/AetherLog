// AetherLog v7.12 — Experimental 3D Character Model Viewer (Beta · 3D Preview)
// Zero-CDN-failure, pure browser ES module 3D perspective mesh & lighting renderer for WebView2.
// Dynamically visualizes Aion 2 Class silhouette & 3D Weapon, Faction Daeva Wings (Elyos vs Asmodian),
// Equipped Gear Rarity Tint/Aura (Heroic Red / Unique Gold / Special Cyan), and Enchant Glow.

import { rarityInfo, renderClassIcon } from '../state.js';

const CAMERA_CACHE = new Map();
const ACTIVE_CONTROLLERS = new Set();

function esc(val) {
  return String(val ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function clamp(v, lo, hi) {
  return Math.max(lo, Math.min(hi, v));
}

function hexToRgb(hex) {
  const clean = String(hex || '#60a5fa').replace('#', '').trim();
  const full = clean.length === 3
    ? clean.split('').map((c) => c + c).join('')
    : clean.padEnd(6, '0').slice(0, 6);
  const num = parseInt(full, 16);
  if (!Number.isFinite(num)) return [96, 165, 250];
  return [(num >> 16) & 255, (num >> 8) & 255, num & 255];
}

function mixRgb(a, b, t) {
  const k = clamp(t, 0, 1);
  return [
    Math.round(a[0] + (b[0] - a[0]) * k),
    Math.round(a[1] + (b[1] - a[1]) * k),
    Math.round(a[2] + (b[2] - a[2]) * k)
  ];
}

function rgbCss(rgb, alpha = 1) {
  if (alpha >= 0.995) return `rgb(${rgb[0]},${rgb[1]},${rgb[2]})`;
  return `rgba(${rgb[0]},${rgb[1]},${rgb[2]},${alpha.toFixed(3)})`;
}

// ==================== CHARACTER VISUAL PROFILE ANALYSIS ====================

function normalizeClassKey(rawClass) {
  const s = String(rawClass || '').toLowerCase();
  if (/gladiator|검성/.test(s)) return 'Gladiator';
  if (/templar|수호성|templer/.test(s)) return 'Templar';
  if (/assassin|살성|assassine/.test(s)) return 'Assassin';
  if (/ranger|궁성|jäger|waldläufer/.test(s)) return 'Ranger';
  if (/sorcerer|마도성|zauberer/.test(s)) return 'Sorcerer';
  if (/spiritmaster|정령성|beschwörer/.test(s)) return 'Spiritmaster';
  if (/cleric|치유성|kleriker/.test(s)) return 'Cleric';
  if (/chanter|호법성|kantor/.test(s)) return 'Chanter';
  if (/brawler|격투|raufer|fighter|martial/.test(s)) return 'Brawler';
  return 'Gladiator';
}

function analyzeCharacterVisuals(char, classColorHex) {
  const classKey = normalizeClassKey(char?.className);
  const isElyos = String(char?.faction || '').toLowerCase().includes('elyos')
    || String(char?.faction || '').toLowerCase().includes('천족');
  const eq = Array.isArray(char?.equipment) ? char.equipment : [];

  const counts = { heroic: 0, unique: 0, special: 0, rare: 0, common: 0 };
  let enchantSum = 0;
  let enchantCount = 0;
  let exceedSum = 0;
  let mainWeapon = null;

  for (const item of eq) {
    if (!item) continue;
    const r = rarityInfo(item.rarity);
    if (counts[r.key] !== undefined) counts[r.key] += 1;
    const ench = Number(item.enchantLevel || 0);
    if (ench > 0) {
      enchantSum += ench;
      enchantCount += 1;
    }
    exceedSum += Number(item.exceedLevel || 0);
    if (!mainWeapon) {
      const slot = String(item.slot || '').toLowerCase();
      const pos = Number(item.slotPos || 0);
      if (pos === 1 || /main|weapon|waffe|right/i.test(slot)) {
        mainWeapon = item;
      }
    }
  }
  if (!mainWeapon && eq.length > 0) mainWeapon = eq[0];

  const avgEnchant = enchantCount > 0 ? enchantSum / enchantCount : 0;
  let dominantRarity = 'rare';
  if (counts.heroic >= 2 || (counts.heroic >= 1 && counts.heroic >= counts.unique)) {
    dominantRarity = 'heroic';
  } else if (counts.unique >= 2 || counts.unique >= counts.special) {
    dominantRarity = counts.unique > 0 ? 'unique' : (counts.special > 0 ? 'special' : 'rare');
  } else if (counts.special > 0) {
    dominantRarity = 'special';
  }

  const rarityPalette = {
    heroic: { key: 'heroic', label: 'Heroic', hex: '#ef4444', trim: '#f87171', glow: '#ff4d4d', armorTint: [78, 32, 40] },
    unique: { key: 'unique', label: 'Unique', hex: '#f59e0b', trim: '#fbbf24', glow: '#fcd34d', armorTint: [74, 58, 30] },
    special: { key: 'special', label: 'Special', hex: '#38bdf8', trim: '#7dd3fc', glow: '#38bdf8', armorTint: [28, 56, 82] },
    rare: { key: 'rare', label: 'Rare', hex: '#60a5fa', trim: '#93c5fd', glow: '#60a5fa', armorTint: [34, 48, 76] },
    common: { key: 'common', label: 'Common', hex: '#94a3b8', trim: '#cbd5e1', glow: '#94a3b8', armorTint: [48, 56, 70] }
  }[dominantRarity];

  const wingRarity = rarityInfo(char?.petWing?.wingGrade || (isElyos ? 'Unique' : 'Heroic'));
  const weaponStr = `${mainWeapon?.weaponType || ''} ${mainWeapon?.itemName || ''}`.toLowerCase();
  const prefersGreatsword = classKey === 'Gladiator' && /greatsword|großschwert|2h\s*sword|대검/i.test(weaponStr);
  const prefersTome = classKey === 'Sorcerer' && /tome|book|spellbook|buch|법서/i.test(weaponStr);

  const classRgb = hexToRgb(classColorHex || rarityPalette.hex);
  const rarityRgb = hexToRgb(rarityPalette.hex);
  const trimRgb = hexToRgb(rarityPalette.trim);

  // Armor base blends sleek dark steel/cloth with subtle rarity & class reflection
  const isCloth = classKey === 'Sorcerer' || classKey === 'Spiritmaster';
  const isLeather = classKey === 'Assassin' || classKey === 'Ranger' || classKey === 'Brawler';
  const isPlate = classKey === 'Gladiator' || classKey === 'Templar';

  const baseDark = isCloth ? [30, 28, 56] : isLeather ? [28, 34, 46] : isPlate ? [44, 52, 68] : [40, 48, 66];
  const armorPrimary = mixRgb(baseDark, rarityPalette.armorTint, 0.55);
  const armorSecondary = mixRgb(armorPrimary, classRgb, 0.28);
  const armorTrim = mixRgb(trimRgb, [248, 250, 252], 0.18);
  const auraStrength = clamp(0.45 + (avgEnchant / 20) * 0.45 + Math.min(0.25, exceedSum * 0.04), 0.45, 1.25);

  const wingPalette = isElyos
    ? {
        primary: [248, 245, 232],
        secondary: [254, 240, 138],
        tip: [245, 158, 11],
        glow: '#fde68a',
        vein: [255, 251, 235]
      }
    : {
        primary: [34, 24, 62],
        secondary: [109, 40, 217],
        tip: [192, 132, 252],
        glow: '#a855f7',
        vein: [216, 180, 254]
      };

  const ilvl = Number(char?.itemLevel || 0)
    || eq.reduce((s, e) => s + Number(e?.itemLevel || 0), 0);

  return {
    classKey,
    isElyos,
    isCloth,
    isLeather,
    isPlate,
    prefersGreatsword,
    prefersTome,
    counts,
    avgEnchant: Math.round(avgEnchant * 10) / 10,
    exceedSum,
    dominantRarity: rarityPalette,
    wingRarity,
    wingPalette,
    armorPrimary,
    armorSecondary,
    armorTrim,
    rarityRgb,
    classRgb,
    auraStrength,
    mainWeapon,
    ilvl,
    eqCount: eq.length
  };
}

// ==================== 3D GEOMETRY PRIMITIVES ====================

function makeBox(cx, cy, cz, sx, sy, sz, color, opts = {}) {
  const hx = sx / 2;
  const hy = sy / 2;
  const hz = sz / 2;
  const taperTop = opts.taperTop ?? 1;
  const taperBot = opts.taperBot ?? 1;
  const tx = hx * taperTop;
  const tz = hz * taperTop;
  const bx = hx * taperBot;
  const bz = hz * taperBot;

  const v = [
    [cx - bx, cy - hy, cz - bz], // 0: bot back left
    [cx + bx, cy - hy, cz - bz], // 1: bot back right
    [cx + bx, cy - hy, cz + bz], // 2: bot front right
    [cx - bx, cy - hy, cz + bz], // 3: bot front left
    [cx - tx, cy + hy, cz - tz], // 4: top back left
    [cx + tx, cy + hy, cz - tz], // 5: top back right
    [cx + tx, cy + hy, cz + tz], // 6: top front right
    [cx - tx, cy + hy, cz + tz]  // 7: top front left
  ];

  const faces = [
    [3, 2, 6, 7], // front (+z)
    [1, 0, 4, 5], // back (-z)
    [0, 3, 7, 4], // left (-x)
    [2, 1, 5, 6], // right (+x)
    [7, 6, 5, 4], // top (+y)
    [0, 1, 2, 3]  // bottom (-y)
  ];

  return faces.map((idx) => ({
    pts: idx.map((i) => v[i]),
    color,
    metallic: opts.metallic ?? 0.35,
    emissive: opts.emissive ?? 0,
    alpha: opts.alpha ?? 1,
    doubleSided: Boolean(opts.doubleSided),
    stroke: opts.stroke || null
  }));
}

function makeOctPrism(cx, cy, cz, rTop, rBot, h, color, opts = {}) {
  const sides = opts.sides || 8;
  const hy = h / 2;
  const top = [];
  const bot = [];
  for (let i = 0; i < sides; i++) {
    const a = (i / sides) * Math.PI * 2 + (opts.phase || 0);
    const ca = Math.cos(a);
    const sa = Math.sin(a);
    top.push([cx + ca * rTop, cy + hy, cz + sa * rTop]);
    bot.push([cx + ca * rBot, cy - hy, cz + sa * rBot]);
  }
  const out = [];
  for (let i = 0; i < sides; i++) {
    const j = (i + 1) % sides;
    out.push({
      pts: [bot[i], bot[j], top[j], top[i]],
      color,
      metallic: opts.metallic ?? 0.4,
      emissive: opts.emissive ?? 0,
      alpha: opts.alpha ?? 1,
      doubleSided: Boolean(opts.doubleSided)
    });
  }
  if (!opts.openCaps) {
    if (rTop > 0.001) {
      out.push({
        pts: [...top].reverse(),
        color,
        metallic: opts.metallic ?? 0.4,
        emissive: opts.emissive ?? 0,
        alpha: opts.alpha ?? 1,
        doubleSided: Boolean(opts.doubleSided)
      });
    }
    if (rBot > 0.001) {
      out.push({
        pts: [...bot],
        color,
        metallic: opts.metallic ?? 0.4,
        emissive: opts.emissive ?? 0,
        alpha: opts.alpha ?? 1,
        doubleSided: Boolean(opts.doubleSided)
      });
    }
  }
  return out;
}

function makeDiamond(cx, cy, cz, rx, ry, rz, color, opts = {}) {
  const top = [cx, cy + ry, cz];
  const bot = [cx, cy - ry, cz];
  const mid = [
    [cx + rx, cy, cz],
    [cx, cy, cz + rz],
    [cx - rx, cy, cz],
    [cx, cy, cz - rz]
  ];
  const out = [];
  for (let i = 0; i < 4; i++) {
    const j = (i + 1) % 4;
    out.push({
      pts: [mid[i], mid[j], top],
      color,
      metallic: opts.metallic ?? 0.65,
      emissive: opts.emissive ?? 0.35,
      alpha: opts.alpha ?? 1,
      doubleSided: Boolean(opts.doubleSided)
    });
    out.push({
      pts: [mid[j], mid[i], bot],
      color,
      metallic: opts.metallic ?? 0.65,
      emissive: opts.emissive ?? 0.35,
      alpha: opts.alpha ?? 1,
      doubleSided: Boolean(opts.doubleSided)
    });
  }
  return out;
}

function transformFaces(faces, fn) {
  for (const f of faces) {
    f.pts = f.pts.map(fn);
  }
  return faces;
}

function rotatePointX(p, a) {
  const c = Math.cos(a), s = Math.sin(a);
  return [p[0], p[1] * c - p[2] * s, p[1] * s + p[2] * c];
}
function rotatePointY(p, a) {
  const c = Math.cos(a), s = Math.sin(a);
  return [p[0] * c + p[2] * s, p[1], -p[0] * s + p[2] * c];
}
function rotatePointZ(p, a) {
  const c = Math.cos(a), s = Math.sin(a);
  return [p[0] * c - p[1] * s, p[0] * s + p[1] * c, p[2]];
}
function translatePoint(p, tx, ty, tz) {
  return [p[0] + tx, p[1] + ty, p[2] + tz];
}

// ==================== CLASS-SPECIFIC 3D WEAPON BUILDERS ====================

function buildClassWeaponFaces(vis, time, breathY) {
  const faces = [];
  const steel = [188, 202, 224];
  const darkMetal = [52, 62, 82];
  const trim = vis.armorTrim;
  const glow = vis.rarityRgb;
  const glowAmt = clamp(0.42 + (vis.avgEnchant / 25) * 0.45, 0.42, 0.92);
  const pulse = 0.85 + 0.15 * Math.sin(time * 3.1);

  if (vis.classKey === 'Gladiator') {
    if (vis.prefersGreatsword) {
      // Massive 2H Aether Greatsword angled across right side
      const gw = [
        ...makeBox(0, -0.35, 0, 0.06, 0.52, 0.06, darkMetal, { metallic: 0.6 }),
        ...makeBox(0, -0.06, 0, 0.42, 0.08, 0.11, trim, { metallic: 0.85 }),
        ...makeBox(0, 0.62, 0, 0.18, 1.32, 0.045, steel, { taperTop: 0.35, metallic: 0.92 }),
        ...makeBox(0, 0.62, 0, 0.065, 1.18, 0.06, glow, { taperTop: 0.3, emissive: glowAmt * pulse, metallic: 0.4 }),
        ...makeDiamond(0, -0.06, 0, 0.08, 0.08, 0.08, glow, { emissive: 0.85 })
      ];
      transformFaces(gw, (p) => translatePoint(rotatePointZ(rotatePointX(p, 0.15), -0.38), 0.72, 0.18 + breathY, 0.24));
      faces.push(...gw);
    } else {
      // Tall Heroic Aion 2 Polearm / Halberd
      const pa = [
        ...makeOctPrism(0, 0.08, 0, 0.036, 0.036, 2.55, darkMetal, { sides: 6, metallic: 0.7 }),
        ...makeDiamond(0, -1.22, 0, 0.065, 0.14, 0.065, trim, { metallic: 0.85, emissive: 0.2 }),
        ...makeBox(0, 1.08, 0, 0.14, 0.22, 0.12, trim, { metallic: 0.85 }),
        // Crescent Polearm Blade
        ...makeBox(0.16, 1.24, 0, 0.32, 0.62, 0.04, steel, { taperTop: 0.28, taperBot: 0.55, metallic: 0.92 }),
        ...makeBox(0.24, 1.24, 0, 0.12, 0.56, 0.055, glow, { taperTop: 0.2, taperBot: 0.4, emissive: glowAmt * pulse }),
        // Top Spear Tip
        ...makeDiamond(0, 1.62, 0, 0.085, 0.34, 0.05, steel, { metallic: 0.95, emissive: 0.25 }),
        ...makeDiamond(0, 1.12, 0, 0.085, 0.09, 0.085, glow, { emissive: 0.9 })
      ];
      transformFaces(pa, (p) => translatePoint(rotatePointZ(rotatePointX(p, 0.14), -0.22), 0.68, 0.1 + breathY, 0.26));
      faces.push(...pa);
    }
  } else if (vis.classKey === 'Templar') {
    // Broadsword (right hand)
    const sw = [
      ...makeBox(0, -0.22, 0, 0.055, 0.32, 0.055, darkMetal),
      ...makeBox(0, -0.04, 0, 0.32, 0.07, 0.09, trim, { metallic: 0.85 }),
      ...makeBox(0, 0.48, 0, 0.12, 0.96, 0.04, steel, { taperTop: 0.25, metallic: 0.92 }),
      ...makeBox(0, 0.45, 0, 0.045, 0.82, 0.052, glow, { taperTop: 0.2, emissive: glowAmt * pulse })
    ];
    transformFaces(sw, (p) => translatePoint(rotatePointZ(rotatePointX(p, 0.32), -0.35), 0.66, 0.12 + breathY, 0.34));
    faces.push(...sw);

    // Ornate Tower / Kite Shield (left arm)
    const sh = [
      ...makeBox(0, 0, 0, 0.56, 0.92, 0.08, vis.armorPrimary, { taperBot: 0.45, taperTop: 0.92, metallic: 0.72 }),
      ...makeBox(0, 0, 0.035, 0.62, 0.96, 0.04, trim, { taperBot: 0.45, taperTop: 0.92, metallic: 0.88 }),
      ...makeDiamond(0, 0.08, 0.08, 0.14, 0.24, 0.07, glow, { emissive: glowAmt * pulse })
    ];
    transformFaces(sh, (p) => translatePoint(rotatePointY(rotatePointZ(p, 0.1), -0.58), -0.66, 0.05 + breathY, 0.32));
    faces.push(...sh);
  } else if (vis.classKey === 'Assassin') {
    // Dual Reverse-Grip Aether Daggers
    for (const side of [-1, 1]) {
      const dg = [
        ...makeBox(0, 0, 0, 0.045, 0.22, 0.045, darkMetal),
        ...makeBox(0, 0.11, 0, 0.15, 0.045, 0.06, trim, { metallic: 0.8 }),
        ...makeBox(0, 0.42, 0, 0.085, 0.58, 0.03, steel, { taperTop: 0.15, metallic: 0.92 }),
        ...makeBox(0.025 * side, 0.42, 0, 0.032, 0.52, 0.04, glow, { taperTop: 0.1, emissive: glowAmt * pulse })
      ];
      transformFaces(dg, (p) =>
        translatePoint(rotatePointX(rotatePointZ(p, side * -2.25), 0.35), side * 0.62, -0.02 + breathY, 0.32)
      );
      faces.push(...dg);
    }
  } else if (vis.classKey === 'Ranger') {
    // Sculpted 3D Recurve Longbow (left hand) + Glowing Arrow
    const bow = [
      ...makeBox(0, 0, 0, 0.06, 0.34, 0.07, trim, { metallic: 0.75 }),
      ...transformFaces(makeBox(0, 0.42, 0, 0.055, 0.58, 0.05, vis.armorSecondary, { taperTop: 0.5, metallic: 0.65 }), (p) => rotatePointX(p, -0.35)),
      ...transformFaces(makeBox(0, -0.42, 0, 0.055, 0.58, 0.05, vis.armorSecondary, { taperBot: 0.5, metallic: 0.65 }), (p) => rotatePointX(p, 0.35)),
      ...makeDiamond(0, 0.72, -0.22, 0.05, 0.12, 0.05, glow, { emissive: glowAmt * pulse }),
      ...makeDiamond(0, -0.72, -0.22, 0.05, 0.12, 0.05, glow, { emissive: glowAmt * pulse }),
      // Luminous Bowstring
      ...makeBox(0, 0, -0.24, 0.016, 1.44, 0.016, [224, 242, 254], { emissive: 0.85 }),
      // Nocked Aether Arrow
      ...makeBox(0, 0.02, 0.12, 0.024, 0.024, 0.88, glow, { emissive: glowAmt * pulse }),
      ...makeDiamond(0, 0.02, 0.58, 0.048, 0.048, 0.1, [254, 240, 138], { emissive: 0.95 })
    ];
    transformFaces(bow, (p) => translatePoint(rotatePointY(rotatePointZ(p, 0.18), -0.32), -0.62, 0.16 + breathY, 0.38));
    faces.push(...bow);
  } else if (vis.classKey === 'Sorcerer' || vis.classKey === 'Spiritmaster') {
    const hoverY = 0.24 + breathY + Math.sin(time * 2.6) * 0.07;
    if (vis.classKey === 'Spiritmaster' || vis.prefersTome) {
      // Floating Open Grimoire / Spellbook
      const book = [
        ...transformFaces(makeBox(-0.16, 0, 0, 0.3, 0.36, 0.035, vis.armorPrimary, { metallic: 0.5 }), (p) => rotatePointY(p, 0.38)),
        ...transformFaces(makeBox(0.16, 0, 0, 0.3, 0.36, 0.035, vis.armorPrimary, { metallic: 0.5 }), (p) => rotatePointY(p, -0.38)),
        ...transformFaces(makeBox(-0.15, 0.01, 0.028, 0.26, 0.32, 0.018, [241, 245, 249], { emissive: 0.35 }), (p) => rotatePointY(p, 0.38)),
        ...transformFaces(makeBox(0.15, 0.01, 0.028, 0.26, 0.32, 0.018, [241, 245, 249], { emissive: 0.35 }), (p) => rotatePointY(p, -0.38)),
        ...makeDiamond(0, 0.06, 0.14, 0.09, 0.13, 0.09, glow, { emissive: 0.95 })
      ];
      transformFaces(book, (p) => translatePoint(rotatePointX(rotatePointY(p, Math.sin(time * 1.4) * 0.25), -0.35), 0.68, hoverY, 0.44));
      faces.push(...book);

      // Spiritmaster orbiting Elemental Spirit Wisp!
      if (vis.classKey === 'Spiritmaster') {
        const sx = -0.82 + Math.cos(time * 1.9) * 0.12;
        const sy = 0.84 + Math.sin(time * 2.4) * 0.1;
        const sz = 0.2 + Math.sin(time * 1.9) * 0.14;
        const wisp = [
          ...makeDiamond(0, 0, 0, 0.17, 0.25, 0.17, [56, 189, 248], { emissive: 0.92, alpha: 0.92 }),
          ...makeDiamond(0, 0, 0, 0.24, 0.09, 0.24, [167, 139, 250], { emissive: 0.78, alpha: 0.7 })
        ];
        transformFaces(wisp, (p) => translatePoint(rotatePointY(p, time * 2.2), sx, sy, sz));
        faces.push(...wisp);
      }
    } else {
      // Levitating Faceted Aether Orb + Orbiting Arcane Ring
      const orb = [
        ...makeDiamond(0, 0, 0, 0.2, 0.22, 0.2, glow, { emissive: 0.92 }),
        ...makeDiamond(0, 0, 0, 0.13, 0.14, 0.13, [255, 255, 255], { emissive: 1.0 })
      ];
      transformFaces(orb, (p) => translatePoint(rotatePointY(rotatePointX(p, time * 1.5), time * 2.1), 0.7, hoverY, 0.42));
      faces.push(...orb);

      const ring = makeOctPrism(0, 0, 0, 0.34, 0.34, 0.04, trim, { sides: 8, openCaps: true, doubleSided: true, emissive: 0.75 });
      transformFaces(ring, (p) => translatePoint(rotatePointZ(rotatePointX(p, 0.85 + Math.sin(time * 1.8) * 0.25), time * 1.6), 0.7, hoverY, 0.42));
      faces.push(...ring);
    }
  } else if (vis.classKey === 'Cleric') {
    // Sacred Flanged Battle Mace (right hand)
    const mace = [
      ...makeOctPrism(0, 0.1, 0, 0.036, 0.036, 0.92, darkMetal, { sides: 6 }),
      ...makeDiamond(0, 0.64, 0, 0.16, 0.2, 0.16, trim, { metallic: 0.9, emissive: 0.25 }),
      ...makeDiamond(0, 0.64, 0, 0.11, 0.14, 0.21, glow, { emissive: glowAmt * pulse })
    ];
    transformFaces(mace, (p) => translatePoint(rotatePointZ(rotatePointX(p, 0.26), -0.3), 0.64, 0.12 + breathY, 0.34));
    faces.push(...mace);

    // Sacred Buckler Shield (left arm)
    const sh = [
      ...makeOctPrism(0, 0, 0, 0.36, 0.36, 0.07, vis.armorSecondary, { sides: 8, metallic: 0.75 }),
      ...makeDiamond(0, 0.04, 0, 0.14, 0.14, 0.14, glow, { emissive: glowAmt * pulse })
    ];
    transformFaces(sh, (p) => translatePoint(rotatePointY(rotatePointX(p, Math.PI / 2), -0.52), -0.62, 0.12 + breathY, 0.3));
    faces.push(...sh);
  } else if (vis.classKey === 'Chanter') {
    // Tall Ornate Battle Staff with Mantra Ring
    const staff = [
      ...makeOctPrism(0, 0.08, 0, 0.038, 0.038, 2.38, darkMetal, { sides: 6, metallic: 0.7 }),
      ...makeBox(0, 1.12, 0, 0.14, 0.18, 0.14, trim, { metallic: 0.88 }),
      ...makeOctPrism(0, 1.4, 0, 0.22, 0.22, 0.05, trim, { sides: 8, openCaps: true, doubleSided: true, emissive: 0.5 }),
      ...makeDiamond(0, 1.4, 0, 0.1, 0.16, 0.1, glow, { emissive: glowAmt * pulse }),
      ...makeDiamond(0, -1.12, 0, 0.07, 0.16, 0.07, trim, { metallic: 0.85 })
    ];
    transformFaces(staff, (p) => translatePoint(rotatePointZ(rotatePointX(p, 0.12), -0.24), 0.66, 0.12 + breathY, 0.26));
    faces.push(...staff);
  } else if (vis.classKey === 'Brawler') {
    // Heavy Armored Aether Gauntlets on both fists
    for (const side of [-1, 1]) {
      const gaunt = [
        ...makeBox(0, 0, 0, 0.26, 0.34, 0.28, vis.armorPrimary, { taperTop: 0.86, metallic: 0.8 }),
        ...makeBox(0, -0.08, 0.08, 0.28, 0.14, 0.16, trim, { metallic: 0.9 }),
        ...makeDiamond(0, -0.08, 0.18, 0.11, 0.08, 0.09, glow, { emissive: glowAmt * pulse })
      ];
      transformFaces(gaunt, (p) => translatePoint(rotatePointX(p, 0.35), side * 0.56, 0.02 + breathY, 0.34));
      faces.push(...gaunt);
    }
  }

  return faces;
}

// ==================== ANIMATED 3D DAEVA WINGS BUILDER ====================

function buildDaevaWingFaces(vis, time, breathY) {
  const faces = [];
  const wp = vis.wingPalette;
  const flap = Math.sin(time * 1.85) * 0.14;
  const secondaryFlap = Math.sin(time * 1.85 - 0.55) * 0.16;
  const emissiveBase = vis.isElyos ? 0.52 : 0.34;
  const tipEmissive = vis.isElyos ? 0.82 : 0.72;

  for (const side of [-1, 1]) {
    const wingFaces = [];

    // Wing shoulder arch / pinion spar
    wingFaces.push(
      ...transformFaces(
        makeBox(side * 0.42, 0.28, -0.1, 0.74, 0.12, 0.06, wp.secondary, { taperTop: 0.8, emissive: emissiveBase, doubleSided: true }),
        (p) => rotatePointZ(p, side * 0.48)
      )
    );

    // 4 Sweeping Upper Primary Pinion Feathers
    const primaries = [
      { x: 0.98, y: 0.72, z: -0.22, len: 1.02, w: 0.2, angZ: 0.52, angY: -0.32 },
      { x: 1.06, y: 0.42, z: -0.26, len: 0.96, w: 0.19, angZ: 0.22, angY: -0.38 },
      { x: 1.02, y: 0.1, z: -0.28, len: 0.86, w: 0.18, angZ: -0.12, angY: -0.42 },
      { x: 0.86, y: -0.22, z: -0.26, len: 0.74, w: 0.16, angZ: -0.46, angY: -0.36 }
    ];

    for (let i = 0; i < primaries.length; i++) {
      const f = primaries[i];
      const fMesh = [
        // Feather quad blade (faceted diamond-like feather)
        {
          pts: [
            [0, -f.w * 0.45, 0],
            [side * f.len * 0.62, -f.w * 0.35, 0.02],
            [side * f.len, 0, -0.02],
            [side * f.len * 0.55, f.w * 0.55, 0.03]
          ],
          color: i % 2 === 0 ? wp.primary : wp.secondary,
          metallic: 0.25,
          emissive: emissiveBase + (i === 0 ? 0.15 : 0),
          alpha: 0.94,
          doubleSided: true
        },
        // Glowing Aether Tip
        {
          pts: [
            [side * f.len * 0.62, -f.w * 0.28, 0.02],
            [side * f.len * 1.18, 0.03, -0.04],
            [side * f.len * 0.58, f.w * 0.4, 0.02]
          ],
          color: wp.tip,
          metallic: 0.4,
          emissive: tipEmissive,
          alpha: 0.9,
          doubleSided: true
        }
      ];
      transformFaces(fMesh, (p) => {
        let q = rotatePointZ(p, side * f.angZ);
        q = rotatePointY(q, side * (f.angY + secondaryFlap * (0.6 + i * 0.15)));
        return translatePoint(q, side * (f.x - 0.56), f.y - 0.12, f.z);
      });
      wingFaces.push(...fMesh);
    }

    // 3 Lower Sweeping Secondary Plumes
    for (let i = 0; i < 3; i++) {
      const len = 0.64 - i * 0.1;
      const plume = [{
        pts: [
          [0, 0.08, 0],
          [side * len * 0.6, -0.08, 0.02],
          [side * len, -0.26, -0.03],
          [side * len * 0.42, -0.22, 0.01]
        ],
        color: i === 1 ? wp.tip : wp.primary,
        metallic: 0.2,
        emissive: emissiveBase + 0.12,
        alpha: 0.86,
        doubleSided: true
      }];
      transformFaces(plume, (p) => {
        let q = rotatePointZ(p, side * (-0.42 - i * 0.24));
        q = rotatePointY(q, side * (-0.34 + secondaryFlap));
        return translatePoint(q, side * (0.28 + i * 0.08), -0.18 - i * 0.14, -0.22);
      });
      wingFaces.push(...plume);
    }

    // Attach wing at upper back with live flapping pivot
    transformFaces(wingFaces, (p) => {
      let q = rotatePointY(p, side * (-0.28 + flap));
      q = rotatePointZ(q, side * (flap * 0.35));
      return translatePoint(q, side * 0.18, 0.58 + breathY, -0.24);
    });
    faces.push(...wingFaces);
  }

  return faces;
}

// ==================== FULL HERO CHARACTER & PEDESTAL SCENE BUILDER ====================

function buildCharacterSceneFaces(vis, time) {
  const faces = [];
  const breathY = Math.sin(time * 2.1) * 0.024;
  const shoulderW = vis.isPlate ? 0.56 : vis.isCloth ? 0.44 : 0.48;
  const chestW = vis.isPlate ? 0.62 : vis.isCloth ? 0.48 : 0.53;
  const waistW = vis.isPlate ? 0.44 : 0.37;

  const skinTone = vis.isElyos ? [232, 198, 178] : [206, 196, 220];
  const darkUnder = [22, 27, 42];
  const pedDark = [18, 25, 42];
  const pedTrim = vis.armorTrim;
  const glow = vis.rarityRgb;

  // 1. Ornate 3D Aether Pedestal
  faces.push(
    ...makeOctPrism(0, -1.26, 0, 1.06, 1.18, 0.14, pedDark, { sides: 8, metallic: 0.65 }),
    ...makeOctPrism(0, -1.17, 0, 0.94, 1.02, 0.06, vis.armorPrimary, { sides: 8, metallic: 0.78 }),
    ...makeOctPrism(0, -1.13, 0, 0.88, 0.88, 0.025, pedTrim, { sides: 8, openCaps: true, doubleSided: true, emissive: 0.45 })
  );
  // Slowly rotating pedestal rune ring
  const runeRing = makeOctPrism(0, -1.11, 0, 1.0, 1.0, 0.03, glow, { sides: 8, openCaps: true, doubleSided: true, emissive: 0.82, alpha: 0.78 });
  transformFaces(runeRing, (p) => rotatePointY(p, time * 0.55));
  faces.push(...runeRing);

  // 2. Boots & Armored Greaves
  for (const side of [-1, 1]) {
    const legX = side * 0.19;
    const legZ = side > 0 ? 0.04 : -0.03;
    faces.push(
      // Boot foot
      ...makeBox(legX, -1.04, legZ + 0.06, 0.17, 0.14, 0.3, darkUnder, { metallic: 0.55 }),
      ...makeBox(legX, -1.02, legZ + 0.12, 0.18, 0.08, 0.18, vis.armorPrimary, { metallic: 0.75 }),
      // Greave / Lower leg
      ...makeBox(legX, -0.74, legZ, 0.16, 0.48, 0.18, vis.armorPrimary, { taperBot: 0.82, metallic: 0.72 }),
      // Knee Guard
      ...makeDiamond(legX, -0.49, legZ + 0.1, 0.08, 0.09, 0.06, pedTrim, { metallic: 0.88, emissive: 0.18 }),
      // Thigh
      ...makeBox(legX, -0.3, legZ * 0.6, 0.19, 0.38, 0.2, vis.armorSecondary, { taperTop: 1.05, taperBot: 0.85, metallic: 0.5 })
    );
  }

  // 3. Pelvis / Belt / Tassets / Robe Skirt
  faces.push(
    ...makeBox(0, -0.07 + breathY * 0.3, 0, waistW + 0.06, 0.16, 0.28, darkUnder, { metallic: 0.4 }),
    ...makeBox(0, -0.03 + breathY * 0.3, 0, waistW + 0.1, 0.09, 0.31, pedTrim, { metallic: 0.82 }),
    ...makeDiamond(0, -0.03 + breathY * 0.3, 0.17, 0.07, 0.07, 0.05, glow, { emissive: 0.85 })
  );

  if (vis.isCloth) {
    // Flowing Mystic Robe Lower Skirt
    faces.push(
      ...makeOctPrism(0, -0.52 + breathY * 0.25, -0.01, 0.26, 0.44, 0.88, vis.armorPrimary, { sides: 8, openCaps: true, doubleSided: true, metallic: 0.25 }),
      ...makeBox(0, -0.48 + breathY * 0.25, 0.22, 0.2, 0.76, 0.04, pedTrim, { taperBot: 1.25, metallic: 0.55, doubleSided: true })
    );
  } else {
    // Armored Side Tassets & Flowing Back Cape
    for (const side of [-1, 1]) {
      faces.push(
        ...transformFaces(
          makeBox(0, -0.22, 0, 0.18, 0.36, 0.22, vis.armorPrimary, { taperBot: 1.12, metallic: 0.68 }),
          (p) => translatePoint(rotatePointZ(p, side * 0.16), side * 0.24, -0.04 + breathY * 0.3, 0)
        )
      );
    }
    // Flowing Cape
    const capeSway = Math.sin(time * 2.2) * 0.06;
    const cape = [{
      pts: [
        [-0.28, 0.62, -0.18],
        [0.28, 0.62, -0.18],
        [0.42, -0.78, -0.34 + capeSway],
        [-0.42, -0.78, -0.34 + capeSway]
      ],
      color: vis.armorSecondary,
      metallic: 0.2,
      emissive: 0.1,
      alpha: 0.9,
      doubleSided: true
    }];
    faces.push(...cape);
  }

  // 4. Sculpted Torso / Cuirass + Luminous Aether Core
  faces.push(
    ...makeBox(0, 0.34 + breathY, 0, chestW, 0.66, 0.34, vis.armorPrimary, { taperBot: waistW / chestW, taperTop: 1.04, metallic: vis.isPlate ? 0.78 : 0.45 }),
    // Chestplate bevel & collar
    ...makeBox(0, 0.44 + breathY, 0.11, chestW * 0.78, 0.38, 0.18, vis.armorSecondary, { taperBot: 0.68, metallic: 0.75 }),
    ...makeBox(0, 0.68 + breathY, 0, chestW * 0.56, 0.1, 0.24, pedTrim, { metallic: 0.85 }),
    // Glowing Aether Core Crystal on Chest
    ...makeDiamond(0, 0.46 + breathY, 0.22, 0.085, 0.12, 0.06, glow, { emissive: 0.88 })
  );

  // 5. Class-Specific Pauldrons & Arms
  for (const side of [-1, 1]) {
    const shX = side * shoulderW;
    const shY = 0.58 + breathY;
    // Pauldron armor
    if (vis.isPlate) {
      faces.push(
        ...transformFaces(
          makeBox(0, 0, 0, 0.32, 0.26, 0.34, vis.armorPrimary, { taperTop: 0.72, metallic: 0.85 }),
          (p) => translatePoint(rotatePointZ(p, side * -0.28), shX, shY, 0)
        ),
        ...transformFaces(
          makeDiamond(0, 0.18, 0, 0.09, 0.16, 0.09, pedTrim, { metallic: 0.92, emissive: 0.22 }),
          (p) => translatePoint(rotatePointZ(p, side * -0.42), shX + side * 0.05, shY + 0.04, 0)
        )
      );
    } else if (vis.isCloth) {
      faces.push(
        ...transformFaces(
          makeBox(0, 0, 0, 0.24, 0.18, 0.26, vis.armorSecondary, { taperTop: 1.2, metallic: 0.55 }),
          (p) => translatePoint(rotatePointZ(p, side * 0.25), shX, shY + 0.04, 0)
        ),
        ...makeDiamond(shX + side * 0.08, shY + 0.2, -0.02, 0.06, 0.11, 0.06, glow, { emissive: 0.85 })
      );
    } else {
      faces.push(
        ...transformFaces(
          makeBox(0, 0, 0, 0.25, 0.2, 0.26, vis.armorPrimary, { taperTop: 0.82, metallic: 0.72 }),
          (p) => translatePoint(rotatePointZ(p, side * -0.2), shX, shY, 0)
        )
      );
    }

    // Upper Arm & Forearm
    const armFwd = side > 0 ? 0.14 : (vis.classKey === 'Templar' || vis.classKey === 'Ranger' || vis.classKey === 'Cleric' || vis.classKey === 'Brawler' || vis.classKey === 'Assassin' ? 0.16 : 0.06);
    faces.push(
      ...transformFaces(
        makeBox(0, -0.18, 0, 0.14, 0.36, 0.15, darkUnder, { metallic: 0.45 }),
        (p) => translatePoint(rotatePointX(rotatePointZ(p, side * 0.12), -0.25), shX + side * 0.02, shY - 0.04, 0.02)
      ),
      ...transformFaces(
        makeBox(0, -0.16, 0, 0.15, 0.34, 0.16, vis.armorPrimary, { taperBot: 0.85, metallic: 0.75 }),
        (p) => translatePoint(rotatePointX(p, -0.68), shX + side * 0.06, shY - 0.36, armFwd)
      )
    );
  }

  // 6. Neck, Sculpted Head, Helm / Crown & Glowing Daeva Eyes
  const headY = 0.96 + breathY;
  faces.push(
    ...makeOctPrism(0, 0.76 + breathY, 0, 0.085, 0.1, 0.14, skinTone, { sides: 6, metallic: 0.1 }),
    // Face / Head core
    ...makeBox(0, headY, 0.01, 0.26, 0.3, 0.27, skinTone, { taperBot: 0.82, taperTop: 0.96, metallic: 0.15 }),
    // Helm / Hair Crest
    ...makeBox(0, headY + 0.09, -0.02, 0.29, 0.18, 0.3, vis.armorPrimary, { taperTop: 0.78, metallic: vis.isPlate ? 0.85 : 0.45 }),
    ...makeDiamond(0, headY + 0.24, 0.05, 0.06, 0.12, 0.12, pedTrim, { metallic: 0.9, emissive: 0.28 }),
    // Luminous Daeva Eyes
    ...makeBox(-0.06, headY + 0.01, 0.145, 0.045, 0.025, 0.02, glow, { emissive: 1.0 }),
    ...makeBox(0.06, headY + 0.01, 0.145, 0.045, 0.025, 0.02, glow, { emissive: 1.0 })
  );

  // 7. Animated 3D Daeva Wings
  faces.push(...buildDaevaWingFaces(vis, time, breathY));

  // 8. Class-Specific 3D Weapon(s)
  faces.push(...buildClassWeaponFaces(vis, time, breathY));

  return faces;
}

// ==================== 3D PROJECTION & SHADING RENDERER ====================

function createParticles(count) {
  const list = [];
  for (let i = 0; i < count; i++) {
    list.push({
      angle: (i / count) * Math.PI * 2 + Math.random() * 0.5,
      radius: 0.72 + Math.random() * 0.95,
      y: -1.15 + Math.random() * 2.75,
      speedY: 0.18 + Math.random() * 0.32,
      speedA: (Math.random() > 0.5 ? 1 : -1) * (0.25 + Math.random() * 0.45),
      size: 1.5 + Math.random() * 2.8,
      phase: Math.random() * Math.PI * 2
    });
  }
  return list;
}

function renderFrame(ctx2d, w, h, vis, cam, particles, time) {
  ctx2d.clearRect(0, 0, w, h);

  // Deep atmospheric backdrop glow matching faction + rarity
  const bgGrad = ctx2d.createRadialGradient(w * 0.5, h * 0.46, 16, w * 0.5, h * 0.5, Math.max(w, h) * 0.65);
  const haloRgb = mixRgb(vis.rarityRgb, vis.isElyos ? [251, 191, 36] : [139, 92, 246], 0.45);
  bgGrad.addColorStop(0, rgbCss(haloRgb, 0.24 * vis.auraStrength));
  bgGrad.addColorStop(0.45, 'rgba(13, 21, 38, 0.68)');
  bgGrad.addColorStop(1, 'rgba(5, 8, 17, 0.96)');
  ctx2d.fillStyle = bgGrad;
  ctx2d.fillRect(0, 0, w, h);

  // Subtle vertical rarity energy pillar behind pedestal
  const beamW = Math.min(w * 0.44, 170);
  const beamGrad = ctx2d.createLinearGradient(0, h * 0.12, 0, h * 0.86);
  beamGrad.addColorStop(0, 'rgba(0,0,0,0)');
  beamGrad.addColorStop(0.55, rgbCss(vis.rarityRgb, 0.11 * vis.auraStrength));
  beamGrad.addColorStop(1, rgbCss(haloRgb, 0.22 * vis.auraStrength));
  ctx2d.fillStyle = beamGrad;
  ctx2d.fillRect((w - beamW) / 2, h * 0.12, beamW, h * 0.74);

  const fov = Math.min(w, h) * 0.96 * cam.zoom;
  const camDist = 4.65;
  const centerX = w * 0.5;
  const centerY = h * 0.52;

  const cosY = Math.cos(cam.yaw);
  const sinY = Math.sin(cam.yaw);
  const cosP = Math.cos(cam.pitch);
  const sinP = Math.sin(cam.pitch);

  const toView = (p) => {
    const x1 = p[0] * cosY + p[2] * sinY;
    const z1 = -p[0] * sinY + p[2] * cosY;
    const y2 = p[1] * cosP - z1 * sinP;
    const z2 = p[1] * sinP + z1 * cosP;
    return [x1, y2, z2];
  };

  const project = (vp) => {
    const denom = Math.max(0.4, camDist - vp[2]);
    const scale = fov / denom;
    return [centerX + vp[0] * scale, centerY - vp[1] * scale, scale];
  };

  // Pedestal floor ellipse glow
  const floorCenter = project(toView([0, -1.26, 0]));
  const floorRadX = 1.28 * floorCenter[2];
  const floorRadY = Math.max(12, floorRadX * Math.max(0.22, Math.abs(Math.sin(cam.pitch + 0.34))));
  const floorGlow = ctx2d.createRadialGradient(
    floorCenter[0], floorCenter[1], 4,
    floorCenter[0], floorCenter[1], floorRadX * 1.35
  );
  floorGlow.addColorStop(0, rgbCss(vis.rarityRgb, 0.42 * vis.auraStrength));
  floorGlow.addColorStop(0.55, rgbCss(haloRgb, 0.16 * vis.auraStrength));
  floorGlow.addColorStop(1, 'rgba(0,0,0,0)');
  ctx2d.save();
  ctx2d.translate(floorCenter[0], floorCenter[1]);
  ctx2d.scale(1, floorRadY / Math.max(1, floorRadX));
  ctx2d.beginPath();
  ctx2d.arc(0, 0, floorRadX * 1.35, 0, Math.PI * 2);
  ctx2d.fillStyle = floorGlow;
  ctx2d.fill();
  ctx2d.restore();

  // Build & project 3D scene faces
  const rawFaces = buildCharacterSceneFaces(vis, time);
  const renderQueue = [];

  // Normalized key & fill light vectors in view space
  const keyLight = [0.46, 0.62, 0.64];
  const fillLight = [-0.68, 0.25, 0.68];

  for (const f of rawFaces) {
    const vpts = f.pts.map(toView);
    // Compute face normal in view space
    const a = vpts[0], b = vpts[1], c = vpts[2];
    const ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2];
    const vx = c[0] - a[0], vy = c[1] - a[1], vz = c[2] - a[2];
    let nx = uy * vz - uz * vy;
    let ny = uz * vx - ux * vz;
    let nz = ux * vy - uy * vx;
    const nLen = Math.hypot(nx, ny, nz) || 1;
    nx /= nLen; ny /= nLen; nz /= nLen;

    // Backface culling (perspective view looks toward -Z from +camDist)
    let avgX = 0, avgY = 0, avgZ = 0;
    for (const vp of vpts) {
      avgX += vp[0]; avgY += vp[1]; avgZ += vp[2];
    }
    avgX /= vpts.length; avgY /= vpts.length; avgZ /= vpts.length;
    const viewX = -avgX;
    const viewY = -avgY;
    const viewZ = camDist - avgZ;
    const facing = nx * viewX + ny * viewY + nz * viewZ;

    if (facing <= 0) {
      if (!f.doubleSided) continue;
      nx = -nx; ny = -ny; nz = -nz;
    }

    const vLen = Math.hypot(viewX, viewY, viewZ) || 1;
    const ndv = clamp((nx * viewX + ny * viewY + nz * viewZ) / vLen, 0, 1);
    const diffKey = Math.max(0, nx * keyLight[0] + ny * keyLight[1] + nz * keyLight[2]);
    const diffFill = Math.max(0, nx * fillLight[0] + ny * fillLight[1] + nz * fillLight[2]);
    const rim = Math.pow(1 - ndv, 2.4) * (0.45 + 0.35 * vis.auraStrength);

    // Blinn-Phong specular highlight
    const hx = keyLight[0] + viewX / vLen;
    const hy = keyLight[1] + viewY / vLen;
    const hz = keyLight[2] + viewZ / vLen;
    const hLen = Math.hypot(hx, hy, hz) || 1;
    const spec = Math.pow(Math.max(0, (nx * hx + ny * hy + nz * hz) / hLen), 18) * (f.metallic || 0.3) * 0.65;

    const shade = clamp(0.28 + diffKey * 0.72 + diffFill * 0.24 + (f.emissive || 0) * 0.78, 0.18, 1.45);
    const base = f.color;
    const r = clamp(Math.round(base[0] * shade + haloRgb[0] * rim * 0.52 + 255 * spec), 0, 255);
    const g = clamp(Math.round(base[1] * shade + haloRgb[1] * rim * 0.52 + 255 * spec), 0, 255);
    const bl = clamp(Math.round(base[2] * shade + haloRgb[2] * rim * 0.52 + 255 * spec), 0, 255);

    const screenPts = vpts.map(project);
    renderQueue.push({
      type: 'face',
      depth: avgZ,
      pts: screenPts,
      fill: rgbCss([r, g, bl], f.alpha ?? 1),
      emissive: f.emissive || 0,
      rimColor: rgbCss(mixRgb([r, g, bl], haloRgb, 0.35), (f.alpha ?? 1) * 0.45)
    });
  }

  // Add rising 3D Aether Particles into depth queue so they pass both behind & in front of the hero!
  for (const pt of particles) {
    const a = pt.angle + time * pt.speedA;
    const y = -1.18 + (((pt.y + 1.18 + time * pt.speedY) % 2.85) + 2.85) % 2.85;
    const vp = toView([Math.cos(a) * pt.radius, y, Math.sin(a) * pt.radius]);
    const sp = project(vp);
    const alpha = clamp(Math.sin(((y + 1.18) / 2.85) * Math.PI) * 0.85, 0, 0.9);
    renderQueue.push({
      type: 'particle',
      depth: vp[2],
      x: sp[0],
      y: sp[1],
      r: clamp(pt.size * (sp[2] / 120), 1.1, 5.2),
      alpha: alpha * (0.65 + 0.35 * Math.sin(time * 3.5 + pt.phase)),
      color: pt.phase > 3.1 ? vis.wingPalette.tip : vis.rarityRgb
    });
  }

  // Painter's depth sort (furthest Z first; in our view space +Z is toward viewer)
  renderQueue.sort((a, b) => a.depth - b.depth);

  for (const item of renderQueue) {
    if (item.type === 'particle') {
      if (item.alpha <= 0.03) continue;
      const pg = ctx2d.createRadialGradient(item.x, item.y, 0, item.x, item.y, item.r * 2.4);
      pg.addColorStop(0, rgbCss([255, 255, 255], item.alpha));
      pg.addColorStop(0.4, rgbCss(item.color, item.alpha * 0.8));
      pg.addColorStop(1, 'rgba(0,0,0,0)');
      ctx2d.fillStyle = pg;
      ctx2d.beginPath();
      ctx2d.arc(item.x, item.y, item.r * 2.4, 0, Math.PI * 2);
      ctx2d.fill();
      continue;
    }

    const pts = item.pts;
    ctx2d.beginPath();
    ctx2d.moveTo(pts[0][0], pts[0][1]);
    for (let i = 1; i < pts.length; i++) {
      ctx2d.lineTo(pts[i][0], pts[i][1]);
    }
    ctx2d.closePath();

    if (item.emissive >= 0.65) {
      ctx2d.save();
      ctx2d.shadowColor = item.fill;
      ctx2d.shadowBlur = 10 * vis.auraStrength;
      ctx2d.fillStyle = item.fill;
      ctx2d.fill();
      ctx2d.restore();
    } else {
      ctx2d.fillStyle = item.fill;
      ctx2d.fill();
    }
    ctx2d.strokeStyle = item.rimColor;
    ctx2d.lineWidth = 0.65;
    ctx2d.stroke();
  }
}

// ==================== PUBLIC MOUNT & LIFECYCLE API ====================

export function destroyAllArmory3dViewers() {
  for (const ctrl of Array.from(ACTIVE_CONTROLLERS)) {
    try { ctrl.destroy(); } catch {}
  }
  ACTIVE_CONTROLLERS.clear();
}

export function mountArmory3dViewer(hostEl, character, opts = {}) {
  if (!hostEl || !character) return null;

  // Clean up any detached/stale viewer controllers first
  for (const ctrl of Array.from(ACTIVE_CONTROLLERS)) {
    if (!ctrl.hostEl || !ctrl.hostEl.isConnected || ctrl.hostEl === hostEl) {
      try { ctrl.destroy(); } catch {}
      ACTIVE_CONTROLLERS.delete(ctrl);
    }
  }

  const t = opts.t || ((de, en) => en);
  const classColor = opts.classColor || '#60a5fa';
  const fmtNum = opts.fmtNum || ((n) => Math.round(Number(n) || 0).toLocaleString());
  const onOpenWeaponTooltip = typeof opts.onOpenWeaponTooltip === 'function' ? opts.onOpenWeaponTooltip : null;

  const vis = analyzeCharacterVisuals(character, classColor);
  const cacheKey = String(character.id || character.name || 'default');
  const savedCam = CAMERA_CACHE.get(cacheKey);
  const cam = {
    yaw: savedCam ? savedCam.yaw : -0.34,
    pitch: savedCam ? savedCam.pitch : 0.14,
    zoom: savedCam ? savedCam.zoom : 1.0,
    autoRotate: savedCam ? savedCam.autoRotate : true,
    velYaw: 0
  };
  CAMERA_CACHE.set(cacheKey, cam);

  const particleCount = clamp(Math.round(32 + vis.avgEnchant * 1.4 + vis.exceedSum * 2), 32, 62);
  const particles = createParticles(particleCount);
  const isElyos = vis.isElyos;
  const factionLabel = isElyos ? 'Elyos' : 'Asmodian';
  const wingLabel = character?.petWing?.wingName || (isElyos ? t('Elyos Daeva-Flügel', 'Elyos Daeva Wings') : t('Asmodier Daeva-Flügel', 'Asmodian Daeva Wings'));
  const weaponLabel = vis.mainWeapon?.itemName || vis.mainWeapon?.weaponType || vis.classKey;
  const weaponIdx = vis.mainWeapon && Array.isArray(character.equipment)
    ? character.equipment.indexOf(vis.mainWeapon)
    : -1;
  const portraitUrl = String(character?.profileImageUrl || '').trim();
  const betaHint = t(
    'PlayNC API liefert 2D-Icons & Stats — das 3D-Modell visualisiert Klasse, Fraktions-Flügel, Waffe & Gear-Seltenheit dynamisch.',
    "PlayNC's API provides 2D icons & stats — this 3D figurine dynamically visualizes class, faction wings, weapon & gear rarity."
  );

  hostEl.innerHTML = `
    <div class="armory-3d-stage" style="border-color:${vis.dominantRarity.hex}55;background:radial-gradient(ellipse 80% 55% at 50% 24%, ${vis.dominantRarity.hex}24, transparent 68%), radial-gradient(ellipse 70% 42% at 50% 88%, ${isElyos ? 'rgba(251,191,36,0.16)' : 'rgba(168,85,247,0.18)'}, transparent 72%), linear-gradient(180deg, rgba(13,19,34,0.98) 0%, rgba(7,10,19,0.99) 100%);">
      <!-- Top HUD Overlay: Beta Badge + Equipped Weapon/Wings Quick Badges -->
      <div class="armory-3d-hud">
        <div style="display:flex;flex-direction:column;gap:4px;max-width:64%;">
          <span class="badge" title="${esc(betaHint)}" style="background:rgba(15,23,42,0.88);color:#7dd3fc;border:1px solid rgba(56,189,248,0.45);font-size:0.66rem;padding:2px 8px;backdrop-filter:blur(6px);width:fit-content;">
            🧊 Beta · 3D Preview
          </span>
          ${vis.mainWeapon ? `
            <button type="button" data-3d-open-weapon="${weaponIdx}"
              title="${esc(t('Klicken für Waffen-Tooltip', 'Click for weapon tooltip'))}: ${esc(weaponLabel)}"
              style="display:inline-flex;align-items:center;gap:5px;padding:3px 7px;border-radius:7px;background:rgba(9,13,24,0.8);border:1px solid ${rarityInfo(vis.mainWeapon.rarity).border};color:${rarityInfo(vis.mainWeapon.rarity).textColor};font-size:0.65rem;font-weight:700;cursor:pointer;text-align:left;backdrop-filter:blur(6px);max-width:100%;">
              ${vis.mainWeapon.iconUrl ? `<img src="${esc(vis.mainWeapon.iconUrl)}" referrerpolicy="no-referrer" style="width:16px;height:16px;border-radius:3px;object-fit:cover;flex-shrink:0;" onerror="this.style.display='none';" />` : '<span>⚔</span>'}
              <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${vis.mainWeapon.enchantLevel > 0 ? `+${vis.mainWeapon.enchantLevel} ` : ''}${esc(weaponLabel)}</span>
            </button>` : ''}
          <div style="display:inline-flex;align-items:center;gap:5px;padding:2px 7px;border-radius:7px;background:rgba(9,13,24,0.72);border:1px solid ${isElyos ? 'rgba(251,191,36,0.38)' : 'rgba(168,85,247,0.42)'};color:${isElyos ? '#fde68a' : '#e9d5ff'};font-size:0.62rem;font-weight:600;backdrop-filter:blur(6px);max-width:100%;" title="${esc(wingLabel)}">
            <span>🪽</span>
            <span style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(wingLabel)}</span>
          </div>
        </div>

        <span class="badge" style="background:rgba(15,23,42,0.84);color:${vis.dominantRarity.trim};border:1px solid ${vis.dominantRarity.hex}66;font-size:0.64rem;padding:2px 8px;backdrop-filter:blur(6px);flex-shrink:0;">
          ✦ ${esc(vis.dominantRarity.label)}${vis.avgEnchant > 0 ? ` · Ø +${vis.avgEnchant}` : ''}${vis.exceedSum > 0 ? ` · ♦${vis.exceedSum}` : ''}
        </span>
      </div>

      <!-- Interactive 3D Canvas -->
      <canvas class="armory-3d-canvas" data-3d-canvas></canvas>

      <!-- Interactive Controls Bar -->
      <div class="armory-3d-controls">
        <span style="font-size:0.65rem;color:var(--text-muted);">${t('Ziehen: 360° · Rad: Zoom', 'Drag: 360° · Wheel: Zoom')}</span>
        <div style="display:flex;align-items:center;gap:4px;">
          <button type="button" class="armory-3d-btn ${cam.autoRotate ? 'active' : ''}" data-3d-autorotate
            title="${t('Automatische 360°-Drehung umschalten', 'Toggle 360° Auto-Rotate')}">
            ↻ ${t('Auto', 'Auto')}
          </button>
          <button type="button" class="armory-3d-btn" data-3d-zoom="-0.15" title="${t('Herauszoomen', 'Zoom out')}">−</button>
          <button type="button" class="armory-3d-btn" data-3d-zoom="0.15" title="${t('Hineinzoomen', 'Zoom in')}">+</button>
          <button type="button" class="armory-3d-btn" data-3d-reset title="${t('Kamera zurücksetzen', 'Reset Camera')}">
            ⌖ ${t('Reset', 'Reset')}
          </button>
        </div>
      </div>

      <!-- Pedestal Character HUD -->
      <div style="position:relative;z-index:2;padding:9px 11px;background:rgba(7,11,20,0.92);border-top:1px solid rgba(148,163,184,0.14);">
        <div style="display:flex;align-items:center;gap:9px;margin-bottom:5px;">
          <div style="position:relative;width:40px;height:40px;flex-shrink:0;">
            ${portraitUrl
              ? `<img src="${esc(portraitUrl)}" alt="${esc(character.name)}" referrerpolicy="no-referrer"
                  style="width:40px;height:40px;border-radius:50%;object-fit:cover;object-position:top center;border:2px solid ${classColor};box-shadow:0 0 12px ${classColor}66;display:block;"
                  onerror="this.style.display='none';if(this.nextElementSibling)this.nextElementSibling.style.display='grid';" />
                <div style="display:none;position:absolute;inset:0;border-radius:50%;place-items:center;background:${classColor}22;border:2px solid ${classColor};">${renderClassIcon(vis.classKey, 22)}</div>`
              : `<div style="width:40px;height:40px;border-radius:50%;display:grid;place-items:center;background:${classColor}22;border:2px solid ${classColor};">${renderClassIcon(vis.classKey, 22)}</div>`}
          </div>
          <div style="min-width:0;flex:1;">
            <div style="display:flex;align-items:center;gap:5px;flex-wrap:wrap;">
              <strong style="font-size:0.88rem;color:var(--text-primary);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${esc(character.name)}</strong>
              <span class="badge ${isElyos ? 'badge-elyos' : 'badge-asmodian'}" style="font-size:0.6rem;padding:1px 6px;">${esc(factionLabel)}</span>
            </div>
            <div style="display:flex;align-items:center;gap:4px;font-size:0.71rem;color:var(--text-secondary);margin-top:1px;">
              ${renderClassIcon(vis.classKey, 13)}
              <span style="color:${classColor};font-weight:700;">${esc(character.className || vis.classKey)}</span>
              <span>· Lv.${Number(character.level || 45)}</span>
            </div>
          </div>
          <div style="text-align:right;flex-shrink:0;">
            <div class="mono" style="font-size:0.84rem;font-weight:800;color:${classColor};line-height:1.15;">${fmtNum(character.combatPower)} <span style="font-size:0.63rem;color:var(--text-muted);font-weight:600;">CP</span></div>
            <div class="mono" style="font-size:0.74rem;font-weight:700;color:#fbbf24;line-height:1.2;">${vis.ilvl > 0 ? fmtNum(vis.ilvl) : '—'} <span style="font-size:0.63rem;color:var(--text-muted);font-weight:600;">iLvl</span></div>
          </div>
        </div>
        <div style="font-size:0.64rem;color:var(--text-muted);line-height:1.35;">
          ℹ ${esc(betaHint)}
        </div>
      </div>
    </div>
  `;

  const canvas = hostEl.querySelector('[data-3d-canvas]');
  const ctx2d = canvas?.getContext('2d');
  if (!canvas || !ctx2d) return null;

  let destroyed = false;
  let rafId = 0;
  let lastTs = performance.now();
  let animTime = 0;
  let dragging = false;
  let lastX = 0;
  let lastY = 0;
  let viewW = 340;
  let viewH = 395;

  const resizeCanvas = () => {
    if (!canvas.isConnected) return;
    const rect = canvas.getBoundingClientRect();
    const w = Math.max(220, Math.round(rect.width || hostEl.clientWidth || 340));
    const h = Math.max(320, Math.round(rect.height || 395));
    const dpr = Math.min(2, window.devicePixelRatio || 1);
    viewW = w;
    viewH = h;
    if (canvas.width !== Math.round(w * dpr) || canvas.height !== Math.round(h * dpr)) {
      canvas.width = Math.round(w * dpr);
      canvas.height = Math.round(h * dpr);
      ctx2d.setTransform(dpr, 0, 0, dpr, 0, 0);
    }
  };

  let resizeObs = null;
  if (typeof ResizeObserver !== 'undefined') {
    resizeObs = new ResizeObserver(() => resizeCanvas());
    resizeObs.observe(canvas);
  }
  resizeCanvas();

  // Interactive Pointer Drag (360° Yaw + Vertical Pitch + Inertia)
  const onPointerDown = (e) => {
    if (e.button !== 0 && e.pointerType === 'mouse') return;
    dragging = true;
    lastX = e.clientX;
    lastY = e.clientY;
    cam.velYaw = 0;
    canvas.style.cursor = 'grabbing';
    try { canvas.setPointerCapture(e.pointerId); } catch {}
  };
  const onPointerMove = (e) => {
    if (!dragging) return;
    const dx = e.clientX - lastX;
    const dy = e.clientY - lastY;
    lastX = e.clientX;
    lastY = e.clientY;
    const dYaw = dx * 0.0115;
    cam.yaw += dYaw;
    cam.velYaw = dYaw;
    cam.pitch = clamp(cam.pitch + dy * 0.0085, -0.44, 0.54);
  };
  const onPointerUp = (e) => {
    if (!dragging) return;
    dragging = false;
    canvas.style.cursor = 'grab';
    try { canvas.releasePointerCapture(e.pointerId); } catch {}
  };
  const onWheel = (e) => {
    e.preventDefault();
    const delta = e.deltaY < 0 ? 0.1 : -0.1;
    cam.zoom = clamp(Math.round((cam.zoom + delta) * 100) / 100, 0.68, 1.68);
  };

  canvas.addEventListener('pointerdown', onPointerDown);
  canvas.addEventListener('pointermove', onPointerMove);
  canvas.addEventListener('pointerup', onPointerUp);
  canvas.addEventListener('pointercancel', onPointerUp);
  canvas.addEventListener('wheel', onWheel, { passive: false });

  // Toolbar buttons
  const autoBtn = hostEl.querySelector('[data-3d-autorotate]');
  const syncAutoBtn = () => {
    if (!autoBtn) return;
    autoBtn.classList.toggle('active', cam.autoRotate);
  };
  autoBtn?.addEventListener('click', () => {
    cam.autoRotate = !cam.autoRotate;
    syncAutoBtn();
  });
  hostEl.querySelector('[data-3d-reset]')?.addEventListener('click', () => {
    cam.yaw = -0.34;
    cam.pitch = 0.14;
    cam.zoom = 1.0;
    cam.velYaw = 0;
  });
  hostEl.querySelectorAll('[data-3d-zoom]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const d = Number(btn.getAttribute('data-3d-zoom') || 0);
      cam.zoom = clamp(Math.round((cam.zoom + d) * 100) / 100, 0.68, 1.68);
    });
  });
  hostEl.querySelector('[data-3d-open-weapon]')?.addEventListener('click', (e) => {
    const idx = Number(e.currentTarget.getAttribute('data-3d-open-weapon'));
    if (idx >= 0 && onOpenWeaponTooltip) onOpenWeaponTooltip(idx);
  });

  const tick = (now) => {
    if (destroyed || !canvas.isConnected) {
      controller.destroy();
      return;
    }
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTs) / 1000));
    lastTs = now;
    animTime += dt;

    if (!dragging) {
      if (Math.abs(cam.velYaw) > 0.0006) {
        cam.yaw += cam.velYaw;
        cam.velYaw *= 0.92;
      } else if (cam.autoRotate) {
        cam.yaw += dt * 0.42;
      }
    }

    renderFrame(ctx2d, viewW, viewH, vis, cam, particles, animTime);
    rafId = requestAnimationFrame(tick);
  };

  const controller = {
    hostEl,
    destroy() {
      if (destroyed) return;
      destroyed = true;
      if (rafId) cancelAnimationFrame(rafId);
      if (resizeObs) {
        try { resizeObs.disconnect(); } catch {}
      }
      canvas.removeEventListener('pointerdown', onPointerDown);
      canvas.removeEventListener('pointermove', onPointerMove);
      canvas.removeEventListener('pointerup', onPointerUp);
      canvas.removeEventListener('pointercancel', onPointerUp);
      canvas.removeEventListener('wheel', onWheel);
      ACTIVE_CONTROLLERS.delete(controller);
    },
    resetCamera() {
      cam.yaw = -0.34;
      cam.pitch = 0.14;
      cam.zoom = 1.0;
      cam.velYaw = 0;
    },
    setAutoRotate(on) {
      cam.autoRotate = Boolean(on);
      syncAutoBtn();
    }
  };

  ACTIVE_CONTROLLERS.add(controller);
  rafId = requestAnimationFrame(tick);
  return controller;
}
