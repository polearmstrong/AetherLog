# AetherLog — Aion 2 Desktop Companion & HUD Overlay

A standalone, local-first Windows desktop companion application and native WPF in-game HUD overlay built exclusively for **Aion 2** (`.NET 10`, zero cloud dependency).

## Features

- **Native Flicker-Free WPF In-Game HUD Overlay**
  - 35 modular widgets (Damage Meter, Boss HP, Action Bars, Class Stacks, Party Frames, PvP/Abyss HUD, Live Timers, Loot Tracker, Ping, Hidden Cubes, and more).
  - True transparent click-through Play Mode (`Alt+E` / `Ctrl+Shift+L` for Edit Mode, `Ctrl+Shift+O` to toggle visibility).
  - Independent widget box sizing & font scaling, inline per-widget `⚙` settings popovers, snap-to-grid, style presets, and customizable Auto-Hide modes (`Off`, `Minimized Only`, `Fade`, `Hide`).
- **Live Passive DPS Meter & Combat Telemetry**
  - Passive Npcap packet capture (`wpcap.dll`) with zero memory reading and zero client injection.
  - Real-time DPS, HPS, Crit%, Multi-Hit%, Skill Breakdown with official icons, Combat History, and Training Dummy support.
- **PlayNC Live Armory, Soul Binding & Pre-Builder**
  - Fast two-phase character lookup across EU / NA / KR / TW with Gear, Equipped Skins, Arcanas, Titles, Stigma tiers (`+5/+10/+15/+20`), and local Skill Specialty tracking.
  - Interactive constellation **Daevanion Board** viewer & **Pre-Builder** with live vs. planned diffs and Soul Binding Rate analysis.
  - Clickable **Legion Roster** viewer with manual scan control.
- **Event & Boss Timers, Voice Alerts & Multi-Character Checklists**
  - Live World Boss, Field Boss, and Event countdowns with faction filtering and queued Text-to-Speech voice alerts.
  - Multi-character Daily & Weekly endgame checklists + Shop & Odyle Energy limit tracking with automatic UTC reset schedules.
- **PvP & Abyss Tracker**
  - Automatic Abyss session tracking (Kills, Deaths, AP, Loot Kinah) and Arena of Solitude match logging.
- **100% Local Data & JSON Backup**
  - All settings, layouts, checklists, builds, and specialty picks are stored locally in `data/` with full JSON export/import backup support.

## Requirements

- **Windows 10 / 11 (x64)**
- **[.NET 10 SDK](https://dotnet.microsoft.com/)** (to build from source)
- **Microsoft Edge WebView2 Runtime** (pre-installed on Windows 11)
- **[Npcap](https://npcap.com/)** (optional, required only for live passive DPS & packet telemetry)

## Build & Run

```powershell
git clone https://github.com/polearmstrong/AetherLog.git
cd AetherLog
.\start.ps1 -Rebuild
```

Or build directly with the .NET CLI:

```powershell
dotnet build src/Aion2Companion.Desktop/Aion2Companion.Desktop.csproj -c Release
```

To publish a standalone folder:

```powershell
dotnet publish src/Aion2Companion.Desktop/Aion2Companion.Desktop.csproj -c Release -o dist/AetherLog
```

## Default Overlay Hotkeys

| Hotkey | Action |
|---|---|
| `Alt + E` | Toggle Overlay Edit Mode & floating controls menu |
| `Ctrl + Shift + L` | Toggle Click-Through Lock |
| `Ctrl + Shift + O` | Show / Hide Overlay |
| `Esc` | Close active widget popover / Exit Edit Mode |

## Disclaimer

AetherLog is an unofficial community companion tool for Aion 2. It uses strictly passive network packet inspection (Npcap) and public PlayNC web APIs — it does **not** read game memory, modify client files, or inject into the game process.
