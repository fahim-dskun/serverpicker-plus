# ServerPicker+ v1.0 Beta 2 (`1.0.0-beta.2`)

Hey everyone,

Following feedback on the first beta, **ServerPicker+ v1.0 Beta 2** adds a few quality-of-life features for blocking regions faster, switching presets from the main screen, and customizing the look of the app.

### What's new

- **Block All / Unblock All (This Game)**: Added a red **Block All (This Game)** button (with a confirmation dialog) next to the green **Unblock All (This Game)** button in the footer.
- **Presets Dropdown**: Replaced the standalone `+ Low-Ping Preset` button with a **Presets** menu at the top right so you can switch between saved presets for the active game or apply **Low-Ping Preset (Auto)**.
- **Right-Click Server Menu**: Right-click any server row to **Only use this server (block others)**, or quickly block, unblock, ping, or pin a single region.
- **7 Appearance Themes**: Choose between True OLED Black, Normal Dark, Light Mode, Amethyst Purple, Cobalt Blue, Emerald Forest, and Crimson Ember under **Settings -> Appearance**.
- **Quick Start Tutorial**: Closing the first-launch administrator notice offers a short 4-step walkthrough (**Skip Tutorial** or **Continue**), which you can also replay anytime from **Settings -> General**.

### Downloads

- **`ServerPickerPlus-v1.0.0-beta.2-win-x64.zip`**: Portable Windows 10/11 (64-bit) build. Extract all files into a folder and run `ServerPickerPlus.exe` (Administrator rights are needed to edit Windows Firewall rules).
- **`ServerPickerPlus-v1.0.0-beta.2-linux-x64.tar.gz`**: Experimental portable Linux (64-bit) build using an isolated `SERVERPICKER_PLUS` `iptables` chain. Extract all files and run `./RunServerPickerPlus.sh`.
- **`SHA256SUMS.txt`**: SHA-256 checksums for both archives.

See the [Getting started guide](https://github.com/fahim-dskun/serverpicker-plus#getting-started) for setup details and SmartScreen notes.

### Linux note

I primarily use Windows, so I haven't tested the Linux build across different distributions or desktop environments yet. Linux support is experimental, and feedback or pull requests from Linux users are welcome.

### Verification

- **Unit tests**: 81 passed, 0 failed, 0 skipped (mocked Windows/Linux firewall, ping, settings migration, presets, tutorial, themes, audio, diagnostics, recovery, and SemVer versioning).
- **UI checks**: Verified in preview mode across themes, presets, footer actions, and the tutorial walkthrough.
- **Linux build**: Compiled with `dotnet publish -r linux-x64` and covered by unit tests, not yet tested live across Linux distros.

### Credits

Thanks to [FN-FAL113](https://github.com/FN-FAL113) for creating [Server Picker X](https://github.com/FN-FAL113/server-picker-x), which this project builds on.

ServerPicker+ is an independent open-source fork licensed under GNU GPL v3.0 ([LICENSE](https://github.com/fahim-dskun/serverpicker-plus/blob/main/LICENSE)) and is not affiliated with Valve, Bungie, or Embark Studios.
