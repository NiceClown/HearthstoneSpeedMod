# SpeedMod — Hearthstone Speed Mod & Battlegrounds Assistant

An independent, open-source animation speed mod and Battlegrounds overlay for Hearthstone on Windows — built from scratch with **no third-party license checks, no telemetry, and no Battle.net platform spoofing**.

---

## Screenshots

### Launcher — Overview
![SpeedMod Launcher Overview](docs/screenshots/launcher_overview_en.png)

### Launcher — Overlay & Keys
![SpeedMod Launcher Overlay & Keys](docs/screenshots/launcher_overlay_en.png)

### In-Game Speed Capsule & Ping Pill
![In-Game Speed Capsule & Ping Pill](docs/screenshots/capsule_en.png)

---

## Features

### 1. Tavern Launcher, Animation Speed & Fast Reconnect
- **Tavern Launcher**: Midnight-blue panels, brass trim and a snowy tavern illustration in a borderless window with sidebar navigation (`4` tabs: Overview, Overlay & Keys, BG Reference, Diagnostics), sapphire **Play** button, quick speed presets (`x1`, `x2`, `x3`, `x5`, `MAX`), system tray minimize support, and live top-bar `AUTO` status + Reconnect action.
- **Adjustable Speed (`x1` – `x10`)**: Speeds up combat, tavern animations, and card resolution cleanly via `TimeScaleMgr`.
- **Smart Phase Auto-Speed**: Automatically switches speed by game phase (`Menu` / `Shop` / `Combat` + **Long Combat Ramp** after sustained combat); manual speed changes hold as a temporary override until the next phase transition, controllable from the in-game `AUTO` pill or the Launcher's **Auto-Speed** controls.
- **In-Game Speed Capsule** (draggable): A compact brass-framed bar with a speed readout and blue action buttons.
  - **Mouse wheel** over the speed capsule adjusts speed in smooth `±0.25` increments.
  - **`−` / `+`** buttons change speed by the configured step.
  - **Speed readout (`xN`)** toggles between `x1` and your remembered speed.
  - **`MAX`** pill jumps straight to your configured maximum (`x10` by default).
  - **`AUTO`** pill toggles Smart Phase Auto-Speed with live phase toast feedback.
  - **Reconnect** button triggers an instant fast reconnect (`ReconnectToGame()`) while preserving scanned BG opponent boards and combat memory across `F5`.
  - **BG Assistant** button toggles the Battlegrounds Assistant overlay (`F6`).
- **Server Ping Indicator**: Compact floating pill with live signal bars measuring TCP latency (`ms`) to the connected Hearthstone server (`EU` / `US` / `AP`).
- **Overlay Customization**: Adjust overlay scale (`75%–140%`), opacity (`35%–100%`), lock overlay drag position, and reset saved overlay positions in one click.
- **Configurable Hotkeys** (`SpeedMod.json` or GUI):
  - `F1`: Slower · `F2`: Faster · `F3`: Reset / Toggle `x1` · `F4`: Max Speed · `F5`: Reconnect · `F6`: Toggle BG Panel.

### 2. Free Battlegrounds Assistant Overlay (No Subscription Required)
- **Apple-Styled Overlay, Quick Filter Chips & Hover-Scrollable Tooltips**: Translucent dark-glass BG Helper panels (`F6`) with rounded in-game card/hero portraits across all BG tabs (Heroes, Comps, Comp Detail, Timewarped, Unique, Boards, History), interactive quick filter chips (Comps tier/lobby, Timewarp minor/major/type/lobby, Unique categories, Heroes `S`/`A`/`B`/`C-D`), and mouse-hover scrollable tooltips.
- **Hero Picker Helper**: Shows Firestone tier (`S/A/B/C/D`), average placement, pick rate, armor, curve advice, and tribe impact right above the hero selection screen.
- **Opponent Memory & Hover Boards with Real Combat Stats**: Displays last combat damage badges (`+N` / `-N` / `0`) right on leaderboard tiles and in the **Boards** tab; hover over any player on the leaderboard to inspect their last seen warband with card portraits, minion names, Golden badges, and **real buffed combat stats** (rather than stock base tavern stats), preserved cleanly even after `F5` reconnects and independently toggleable via **Hover opponent board popup** (`ShowHoverBoards`) in Overlay & Keys.
- **Meta Comps & Dedicated Comp Detail View**: Firestone + HSReplay tier-listed comps filtered live by active lobby tribes, featuring a dedicated **Comp Detail** portrait view with Core/Addon cards and strategy guides.
- **Season 15: Warped Empire — Timewarped Tavern**: Browse Minor (Turn 6) and Major (Turn 9) Timewarped cards (minions, spells, and 2nd Hero Power spells) with Chronum costs, Patch 37.2 new-card indicators, active lobby-tribe filtering, and Firestone average placement stats.
- **Unique & Season 15 Keyword Cards**: Searchable reference for Tier 7 minions, Hero Buddies, Darkmoon Prizes, Quest Rewards, and Season 15 **Resilient**, **Mission**, and **Elemental Invocation** cards.
- **Match History**: Automatically records your placements, hero, turns, and final warband locally.

### 3. Localization, Free RU Meta Translation & GitHub Auto-Updater
- **Auto Language Detection (`Auto / EN / RU`)**: Detects Windows OS UI language automatically (`en` or `ru`), or lets you switch manually in the launcher — syncing both the launcher UI and in-game overlay + HearthstoneJSON card database (`enUS` / `ruRU`).
- **Free Zero-API-Key Automatic Russian Translation**: Automatically translates BG meta guides into Russian without any API key, preserving official localized Hearthstone card names and caching results locally by content hash.
- **No-VPN Daily BG Database Mirrors & Offline Fallback**: Battlegrounds database updates pull from RU-accessible daily GitHub/jsDelivr mirrors (automated via GitHub Actions) with an embedded offline fallback snapshot, so users in Russia need no VPN.
- **Automatic launcher updates (v2.6.1+)**: On startup and hourly, the launcher checks the latest stable GitHub release. It waits for Hearthstone to close and for pending settings to be saved. It verifies the download size, GitHub SHA-256 digest and embedded version before replacing itself and restarting. If a download fails, the existing launcher keeps working. Retry from the sidebar or wait for the next check. The launcher folder must be writable. On v2.6.0, click **Update** once to upgrade to v2.6.1.

### 4. Local CASC Verification & Recovery
- Verifies `Assembly-CSharp.dll` MD5 against Hearthstone's local CASC storage and checks all 5 runtime hooks before patching.
- Recovers a clean vanilla `Assembly-CSharp.dll` from local CASC / Blizzard CDN if an older mod or corrupted file is present.

---

## Quick Start

1. Download **`SpeedModLauncher.exe`** from [Releases](https://github.com/NiceClown/HearthstoneSpeedMod/releases).
   - `SpeedModLauncher.exe` is **single-file portable** — `SpeedMod.dll`, `Mono.Cecil.dll`, and resources are embedded inside.
2. Close Hearthstone.
3. Run `SpeedModLauncher.exe` and click **Install** (or simply click **Launch Game**, which installs/updates automatically when needed).
4. Once Hearthstone updates to a new patch, launch `SpeedModLauncher.exe` to re-apply the patch cleanly.

---

## CLI Usage (`SpeedModPatcher.exe`)

```bat
SpeedModPatcher.exe install [gamePath] [--force]
SpeedModPatcher.exe restore [gamePath]
SpeedModPatcher.exe status  [gamePath]
SpeedModPatcher.exe verify  [gamePath]
SpeedModPatcher.exe recover [gamePath]
SpeedModPatcher.exe bg-update [gamePath]
SpeedModPatcher.exe check-update
```

- Configuration file: `Hearthstone_Data\Managed\SpeedMod.json`
- Battlegrounds cache: `Hearthstone_Data\Managed\SpeedMod.bgdata.json`
- Match history: `Hearthstone_Data\Managed\SpeedMod.bghistory.json`
- Clean backup created automatically: `Assembly-CSharp.dll.speedmod.bak`

---

## Building from Source

Requires Windows with `.NET Framework 4.x` (`csc.exe` — built into Windows 10/11), PowerShell, and Hearthstone installed (for Managed reference assemblies):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Outputs are generated in `dist\`:
- `dist\SpeedMod.dll` (also audited via `Mono.Cecil` against Hearthstone's `Managed\` DLLs — `0 missing references`)
- `dist\SpeedModPatcher.exe`
- `dist\SpeedModLauncher.exe`

---

## Disclaimer & Safety Notes

- Modifies `Assembly-CSharp.dll` purely by injecting a single hook call (`SpeedMod.ModEntry.Tick()`) into `UniversalInputManager.Update()`, keeping a clean backup (`.speedmod.bak`) and allowing full one-click restoration via **Restore Original**.
- Uses local UI/time-scale hooks and public Battlegrounds statistics APIs (`HearthstoneJSON`, `Firestone`, `HSReplay`); does not spoof battle.net accounts or inspect server packets.
- Use at your own risk in accordance with Hearthstone's terms of service.

## License

MIT License — see [LICENSE](LICENSE).
