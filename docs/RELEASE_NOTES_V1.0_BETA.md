# ServerPicker+ V1.0 Beta

- **Release Title**: `ServerPicker+ V1.0 Beta`
- **Version**: `1.0.0-beta.1`
- **Git Tag**: `v1.0.0-beta.1`
- **Release Type**: **Prerelease / Beta**
- **GitHub Repository Description**: `Take control of your preferred server regions in CS2, Deadlock, Marathon and THE FINALS. Avoid unwanted regions and aim for a better middle ground when playing with friends.`

---

**ServerPicker+ V1.0 Beta is here!**

ServerPicker+ is a modernized fork of [**Server Picker X**](https://github.com/FN-FAL113/server-picker-x), built for players who want more control over their preferred server regions — especially when playing Counter-Strike 2, Deadlock, or joining friends from different parts of the world.

This first public beta introduces a completely redesigned OLED interface, improved presets, interactive server selection, tactile audio, network diagnostics, recovery tools, and additional quality-of-life improvements.

I'm continuing to test and improve the application, so feedback and bug reports are welcome.

> **Quick reminder:** ServerPicker+ manages access to game relay regions on your PC. It helps guide matchmaking away from unwanted regions, though the game itself still chooses the final match server and blocking too many regions can increase queue times.

---

## Key Highlights

- **True OLED Black Redesign & Custom Game Icons**: Pure black `#000000` canvas, custom game artwork cards (`Counter-Strike 2`, `Deadlock`, `Marathon`, `THE FINALS`, `CS2 Perfect World`), cursor-responsive spotlight lighting, and original ServerPicker+ branding.
- **Easier Custom Presets & Region Pinning**: Allow-list / Block-list presets with live previews, unsaved-change warnings, JSON import/export, pinned favorite regions, latency history sparklines, and steady low-ping recommendations.
- **Tactile Interface Audio (`30%` Default)**: Real persistent playback across Windows (`winmm` `waveOut`) and Linux (`pw-play`, `paplay`, `aplay`), immediate muting, and **Preview Sound**.
- **Scoped Firewall Safety & Diagnostics**: Tagged `ServerPickerPlus` outbound rules on Windows (isolated `SERVERPICKER_PLUS` chain on Linux), read-only connection diagnostics, report export, and safe app-scoped recovery that leaves unrelated rules untouched.

---

## Fixes in `1.0.0-beta.1`

- **Fixed `"1 of 1 server rule failed to apply."` on Windows**: Removed prohibited `|` pipe characters from Windows Firewall rule `Description` metadata (`SP+;v1;...`), which had caused `INetFwRule::put_Description` COM `ArgumentException` failures during live blocking.
- **Hardened Ownership Verification & Error Reporting**: Required full multi-signal ownership consistency (`Name`, `Grouping`, `Description`, `Outbound/Block`, valid IPv4), fail-closed handling for disabled/colliding/ambiguous rules, accurate `Unknown` status when inspection fails, preset error propagation, and clear diagnostics referencing `%APPDATA%\ServerPickerPlus\logs\server_picker_plus_log.txt`.
- **Hardened Linux Safety & Slimmed Distribution**: Removed unsafe IP-only direct `INPUT` rule deletion on Linux, removed unused inherited packages (`Avalonia.Controls.DataGrid`, `Optris.Icons.Avalonia`), optimized game icons, and enabled single-file assembly compression.

---

## Downloads

- **`ServerPickerPlus-v1.0.0-beta.1-win-x64.zip`** — Portable Windows 10/11 (64-bit) beta build (extract all files together and run `ServerPickerPlus.exe` as Administrator).
- **`ServerPickerPlus-v1.0.0-beta.1-linux-x64.tar.gz`** — Experimental portable Linux (64-bit) build with `RunServerPickerPlus.sh`, `.desktop` file, and icons *(withheld if critical Linux checks remain pending; Linux source remains open on GitHub)*.
- **`SHA256SUMS.txt`** — SHA-256 verification checksums.

### A note for Linux users

Linux support is still experimental. The Linux version has been built successfully, but I primarily use Windows and haven't been able to thoroughly test it across different Linux distributions and desktop environments.

If you're a Linux user or developer, feedback, bug reports, and contributions are welcome. If you encounter an issue, feel free to open a GitHub issue or submit a pull request, and I'll look into it.

---

## Known Limitations

- **Beta Software & Unsigned Executables**: Portable binaries are unsigned; Windows SmartScreen may warn on first run. Verify files against `SHA256SUMS.txt`.
- **Platform Requirements**: Live blocking requires Administrator permissions on Windows (`wf.msc` COM) or `sudo` + `iptables` on Linux.
- **Localizations**: Newer ServerPicker+ interface strings use English when a non-English dictionary doesn't define them.

---

## Verification Summary

- **Automated Unit Tests**: **76 passed, 0 failed, 0 skipped** (mocked firewall, ping, settings, audio, diagnostics, recovery, and versioning).
- **Interactive Preview & Tactile Audio**: Passed maintainer hands-on evaluation in `ServerPickerPlus.Preview`.
- **Live Windows / Linux Testing**: Refer to [`docs/TESTING.md`](TESTING.md) for current verification scope and open beta evaluation notes.

---

## Credits

Built on [**Server Picker X**](https://github.com/FN-FAL113/server-picker-x) by [**FN-FAL113**](https://github.com/FN-FAL113). Maintained by **fahim-dskun** under **GNU GPL v3.0**.
