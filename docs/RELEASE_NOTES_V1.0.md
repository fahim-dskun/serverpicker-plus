# ServerPicker+ V1.0

- **Release Title**: `ServerPicker+ V1.0`
- **Git Tag**: `v1.0.0` *(pending final release gate sign-off)*
- **GitHub Repository Description**: `Choose which server regions you want to play on in CS2, Deadlock, Marathon and THE FINALS. Find a better middle ground when playing with friends, avoid unwanted regions, and manage your servers with an easy-to-use interface.`
- **Recommended GitHub Topics**: `server-picker`, `server-selector`, `matchmaking`, `gaming`, `cs2`, `counter-strike-2`, `deadlock`, `marathon`, `the-finals`, `steam`, `networking`, `avalonia`, `dotnet`, `csharp`, `windows`, `linux`, `open-source`

---

**ServerPicker+ V1.0** is here! Built on **Server Picker X**, this first official release brings a completely redesigned experience for players who want more control over which server regions their games can access—whether you're playing CS2, Deadlock, Marathon, or THE FINALS, trying to avoid distant servers, or joining friends from different locations to aim for a more playable middle ground.

> **Quick reminder:** ServerPicker+ manages access to game relay regions on your PC. It helps guide matchmaking away from unwanted regions, though the game itself still chooses the final match server and blocking too many regions can increase queue times.

---

## What's New

- **True OLED Black Redesign**: Pure black `#000000` canvas, clean surface hierarchy, crisp borders, and readable dark-room contrast.
- **Four-Game Selection Home Screen**: Jump straight into **Counter-Strike 2**, **Deadlock**, **Marathon**, **THE FINALS**, or **CS2 Perfect World**.
- **Interactive Spotlight Effects & Tactile Feel**: Cursor-following border lighting, clear selection outlines, adjustable glow intensity, optional game hover tinting (off by default), and Reduced Motion support.
- **Custom Presets Made Easy**: Save Allow-list or Block-list presets with a live preview, edit servers inline, rename, duplicate, search, import/export JSON, get unsaved-edit prompts, and optionally restore your last preset on startup.
- **Favorite Regions & Better Latency Info**: Pin favorite locations to the top, inspect latency (`ms`), packet loss (`%`), and recent ping history sparklines, filter/sort effortlessly, and highlight steady low-ping recommendations.
- **Tactile Interface Audio**: Restraint-tuned interface sounds (`30%` default) across clicks, game picks, server ticks, navigation, toggles, confirmations, and gentle error cues—with immediate muting and a **Preview Sound** button.
- **Modern Searchable Settings & System Tray**: Quickly jump to any setting, minimize to the system tray (on supported desktops), configure close-button behavior, and get helpful warnings if blocks are still active on exit.
- **Network Diagnostics**: Built-in checks for internet access, DNS resolution, default router gateway, Steam SDR API reachability, firewall state, and potential VPN/policy conflicts—plus report export and safe OS troubleshooting shortcuts.
- **Safe Application-Scoped Recovery**: Clean up ServerPicker+-owned firewall rules or reset settings cleanly with automatic backups while keeping unrelated system/VPN rules untouched.
- **Original Branding**: All-new ServerPicker+ icon, light/dark-aware taskbar tray variants, and Linux desktop integration.

---

## Improvements & Fixes

- Restored real audible tactile sound playback in Windows (`winmm` `waveOut`) and multi-player Linux environments (`pw-play`, `paplay`, `aplay`), fixing `PlaySound` buffer cutoff and interactive preview silencing.
- Synchronized selected, blocked, partial, unblocked, and unknown server counts immediately across clicks, filters, and refreshes.
- Decoupled verified firewall rule status from ICMP ping state and added clean `—` placeholders when latency or packet loss has not been measured.
- Made latency refreshes cancellation-safe so stale results never overwrite current views.
- Improved settings persistence with atomic per-user storage and safe migration from older `settings.json` files.
- Fixed bundled game-definition packaging and improved update checking with semantic versioning so older builds aren't falsely flagged as updates.
- Replaced any system-wide firewall resets with verified app-owned cleanup and conservative legacy `server_picker_x_` rule detection.

---

## Downloads

- **`ServerPickerPlus-v1.0.0-win-x64.zip`** — Portable Windows 10/11 (64-bit) build (extract all files together and run `ServerPickerPlus.exe`).
- **`ServerPickerPlus-v1.0.0-linux-x64.tar.gz`** — Portable Linux (64-bit) build with `RunServerPickerPlus.sh`, `.desktop` file, and hicolor icons.
- **`SHA256SUMS.txt`** — SHA-256 verification checksums for both archives.

> See the **[README](https://github.com/fahim-dskun/serverpicker-plus#getting-started)** for beginner-friendly installation and usage steps.

---

## Known Limitations

- **Unsigned Executables**: Portable binaries are unsigned; Windows SmartScreen may warn on first run. Verify files against `SHA256SUMS.txt`.
- **Platform & Audio Notes**: Live blocking requires Administrator permissions on Windows or `sudo` + `iptables` on Linux. Linux UI audio requires `pw-play`, `paplay`, or `aplay` to be installed.
- **Translations**: Non-English language selections fall back cleanly to English for newer ServerPicker+ views and settings.
- **Matchmaking & Ping**: Managing relay regions cannot guarantee a specific lobby server, lower ping, or shorter queue times.

---

## Credits

Built on [**Server Picker X**](https://github.com/FN-FAL113/server-picker-x) by [**FN-FAL113**](https://github.com/FN-FAL113), whose work provides the core server management foundation. Maintained by **fahim-dskun** under **GNU GPL v3.0**.

---

## Verification Status

- **Automated Unit Tests**: **67 passed, 0 failed, 0 skipped** (mocked firewall, ping, settings, audio backend, diagnostics, and versioning layers).
- **Interactive Preview & Tactile Audio**: Confirmed passed by maintainer hands-on testing of `ServerPickerPlus.Preview` (UI layout, V1.0 branding, OLED design, custom game artwork, and real Windows audio playback).
- **Privileged Live OS Integration**: Pending independent verification on elevated Windows 10/11 (`wf.msc`) and Linux (`iptables`) VMs per [`docs/MANUAL_INTEGRATION_CHECKLIST.md`](MANUAL_INTEGRATION_CHECKLIST.md).
