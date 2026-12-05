# ServerPicker+

<div align="center">

  <a href="https://github.com/fahim-dskun/serverpicker-plus/releases"><img src="https://img.shields.io/github/downloads/fahim-dskun/serverpicker-plus/total.svg"/></a>
  <img src="https://img.shields.io/github/license/fahim-dskun/serverpicker-plus"/>
  <img src="https://img.shields.io/github/v/release/fahim-dskun/serverpicker-plus"/>
  <img src="https://img.shields.io/github/stars/fahim-dskun/serverpicker-plus"/>

</div>

A minimalist, True OLED Black cross-platform desktop utility for managing Steam Datagram Relay (SDR) game server access on **Windows 10/11** and **Linux**.

**ServerPicker+** is a modernized fork of [Server Picker X](https://github.com/FN-FAL113/server-picker-x) by `FN-FAL113`, maintained by `fahim-dskun` and licensed under **GNU GPL v3**.

---

## Supported Games

- **Counter-Strike 2** (`cs2`, App ID `730`)
- **Counter-Strike 2 (Perfect World)** (`cs2_perfect_world`, App ID `730`)
- **Deadlock** (`deadlock`, App ID `1422450`)
- **Marathon** (`marathon`, App ID `3065800`)
- **THE FINALS** (`the_finals`, App ID `2073850`)

---

## Key Features

- **True OLED Black Identity**: Pure `#000000` canvas, restrained `#080808`–`#202020` tonal hierarchy, crisp hairline borders, `Inter` typography, and localized cursor-responsive `SpotlightBorder` perimeter lighting.
- **Application-Scoped Firewall Ownership**:
  - Uses explicit `ServerPickerPlus` rule naming, grouping, and metadata on Windows Firewall (`INetFwPolicy2`) and a dedicated `SERVERPICKER_PLUS` `iptables` chain on Linux.
  - Never runs system-wide firewall resets (`netsh advfirewall reset` or `iptables -F`). Unrelated firewall rules, VPN policies, and organizational rules remain untouched.
  - Conservative detection and optional cleanup for legacy `server_picker_x_` rules.
  - Separates actual firewall rule state from ICMP latency and packet-loss measurements.
- **Streamlined Presets**: Create Allow-list or Block-list presets with live previews, duplicate, rename, search, edit, JSON import/export, and optional restore on startup.
- **Lifecycle, System Tray & Single-Instance Protection**: Native system tray icon (with Linux fallback), configurable close behavior (`Exit` vs. `Minimize to Tray`), exit warning with active rules, and startup leftover-rule detection.
- **Tactile Interface Audio**: Subtle, volume-controlled synthesized UI feedback (18% default volume, rate-limited, disableable).
- **Network Diagnostics, Safe Repair & Complete Recovery**: Read-only connectivity/DNS/gateway/Steam API/VPN conflict diagnostics, report export, DNS cache flush, official OS network troubleshooter/reset launchers, and verified **Reset ServerPicker+** recovery with automatic backups.
- **Atomic Per-User Settings & Migration**: Stores configuration safely in `%AppData%\ServerPickerPlus\settings.json` (Windows) or `$XDG_CONFIG_HOME/ServerPickerPlus/settings.json` (Linux) with automatic migration from legacy `./settings.json`.

---

## Downloads & Releases

Download packaged builds from the fork's releases page:
- **[ServerPicker+ Releases](https://github.com/fahim-dskun/serverpicker-plus/releases)**

---

## Building from Source

```bash
git clone https://github.com/fahim-dskun/serverpicker-plus.git
cd serverpicker-plus

# Restore & Debug Build
dotnet restore ServerPickerX.slnx
dotnet build ServerPickerX.slnx -c Debug

# Run Unit Tests (mocked firewall & network services)
dotnet test ServerPickerX.Tests.slnx

# Release Single-File Publish (Windows x64)
dotnet publish ServerPickerX.slnx -c Release -r win-x64

# Release Single-File Publish (Linux x64)
dotnet publish ServerPickerX.slnx -c Release -r linux-x64
```

Release binaries are written to `ServerPickerX/bin/Release/net10.0/<win-x64|linux-x64>/publish/` (`ServerPickerPlus.exe` / `ServerPickerPlus`).

### Non-Elevated Visual Preview Host

For UI development and visual verification without triggering UAC elevation or modifying host firewall rules:

```bash
dotnet run --project ServerPickerPlus.Preview/ServerPickerPlus.Preview.csproj
```

---

## Troubleshooting & FAQ

- **Why does ServerPicker+ ask for Administrator / `sudo` permissions?**
  - Adding or removing Windows Firewall COM rules and Linux `iptables` rules requires elevated privileges. ServerPicker+ never modifies game files.
- **Why does my match sometimes still route through another region?**
  - Valve's Steam Datagram Relay architecture may dynamically re-route traffic between relays depending on availability and ISP routing. Blocking too many relays can cause match confirmation timeouts.
- **Where are logs and settings stored?**
  - Per-user config and logs live under `%AppData%\ServerPickerPlus\` on Windows or `~/.config/ServerPickerPlus/` on Linux. You can open the log directory directly from **Settings → About → Open Log Directory**.
- **Linux execution note**:
  - Run `./RunServerPickerPlus.sh` so desktop session environment variables (`xdg-open`, tray integration) remain intact while granting `iptables` permissions cleanly.

---

## Attribution & License

- **Maintainer**: [`fahim-dskun`](https://github.com/fahim-dskun/serverpicker-plus)
- **Original Upstream Project**: [Server Picker X](https://github.com/FN-FAL113/server-picker-x) by [`FN-FAL113`](https://github.com/FN-FAL113)
- **License**: [GNU General Public License v3.0 (GPL-3.0)](LICENSE)

See [docs/ASSETS_AND_LICENSING.md](docs/ASSETS_AND_LICENSING.md) for modification notices, third-party dependency credits, and game artwork redistribution notes.

## Disclaimer

This project is not affiliated with, endorsed by, or associated with Valve Corporation, Embark Studios, Bungie, or any game publisher. All game names and trademarks belong to their respective owners.
