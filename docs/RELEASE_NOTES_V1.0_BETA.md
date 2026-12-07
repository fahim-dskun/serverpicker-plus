# ServerPicker+ V1.0 Beta 2 (`1.0.0-beta.2`)

Hey everyone!

Following feedback on **V1.0 Beta**, **ServerPicker+ V1.0 Beta 2** (`1.0.0-beta.2`) adds several quality-of-life improvements for filtering regions faster, switching setups in one click, and customizing how the app looks and welcomes new players.

---

### What's new in V1.0 Beta 2?

- **Block All (This Game) & Unblock All (This Game)**: Added a **Block All (This Game)** action button (styled in red, with confirmation dialog) alongside a clearly styled green **Unblock All (This Game)** button in the dashboard footer.
- **Presets Dropdown on the Dashboard**: Replaced the standalone `+ Low-Ping Preset` button with a **Presets ▾** quick switcher at the top-right—choose directly from any saved preset for your active game or run the **Low-Ping Preset (Auto)** recommendation.
- **Right-Click Server Menu (`Only use this server (block others)`)**: Right-click any server row to **Only use this server (block others)** (keeps that region unblocked while blocking every other region for the active game), or quickly block, unblock, ping, or pin a single region.
- **7 Appearance Themes**: Expand **Settings → Appearance** beyond True OLED Black with **Graphite Dark**, **Crisp Light**, **Royal Purple**, **Cobalt Blue**, **Emerald Forest**, and **Crimson Ember**—all persisted automatically.
- **Guided Quick Start Tutorial**: After closing the first-launch administrator notice, new users are prompted with **Skip Tutorial** or **Continue** for a concise walkthrough (and can replay it anytime from **Settings → General**).

Everything from **V1.0 Beta 1** remains intact: pure OLED black default theme, custom game artwork, Windows Firewall COM/ownership reliability fixes, tactile UI audio (`winmm` / Linux audio), network diagnostics, and scoped recovery.

---

### Downloads

- **`ServerPickerPlus-v1.0.0-beta.2-win-x64.zip`** — Portable Windows 10/11 (64-bit) build. Extract all files into a folder and run `ServerPickerPlus.exe` (requires Administrator rights to manage its Windows Firewall rules).
- **`ServerPickerPlus-v1.0.0-beta.2-linux-x64.tar.gz`** — Experimental portable Linux (64-bit) build using an isolated `SERVERPICKER_PLUS` `iptables` chain. Extract all files and launch via `./RunServerPickerPlus.sh`.
- **`SHA256SUMS.txt`** — SHA-256 verification checksums for both archives.

> See the **[Getting started guide](https://github.com/fahim-dskun/serverpicker-plus#getting-started)** for full installation instructions and SmartScreen/firewall notes.

---

### A note about Linux

I primarily use Windows, so I haven't been able to thoroughly test the Linux version across different distributions and desktop environments.

Linux support is currently experimental. If you're a Linux user or developer and notice anything that needs improving, feel free to open an issue or contribute to the project. I'll look into the feedback as development continues.

---

### This is still a Beta

This is the second public beta release of ServerPicker+ (`1.0.0-beta.2` / `v1.0.0-beta.2`), and feedback, bug reports, and pull requests are always welcome.

ServerPicker+ helps manage available server regions on your PC, though the game itself still determines the final matchmaking server.

### Verification Snapshot

- **Automated Unit Tests**: `81 passed, 0 failed, 0 skipped` (mocked Windows/Linux firewall, ping, settings migration, presets, tutorial, appearance themes, audio, diagnostics, recovery, and SemVer versioning layers).
- **UI Preview & Visual Check**: Interactive screenshots captured across Light Mode, Royal Purple, OLED Black, Quick Preset Switcher, Footer Actions, and Tutorial Walkthrough.
- **Linux Testing**: Built cleanly (`dotnet publish -r linux-x64`) and checked at source/unit-test level; not yet verified across live Linux desktop distributions.

---

### Credits

A huge thanks to [**FN-FAL113**](https://github.com/FN-FAL113) for creating the original [**Server Picker X**](https://github.com/FN-FAL113/server-picker-x) project, which made ServerPicker+ possible.

ServerPicker+ is an unofficial, independently maintained open-source fork of Server Picker X, licensed under **GNU GPL v3.0** ([`LICENSE`](https://github.com/fahim-dskun/serverpicker-plus/blob/main/LICENSE)) and not affiliated with Valve, Bungie, or Embark Studios.
