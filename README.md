<div align="center">

  <img src="docs/branding/README-banner.png" alt="ServerPicker+ banner: Your game. Your servers. Your choice." width="100%" />

  <br />
  <br />

  <a href="https://github.com/fahim-dskun/serverpicker-plus/releases/tag/v1.1.0">
    <strong>Download ServerPicker+ v1.1.0 for Windows &amp; Linux (experimental)</strong>
  </a>

  <br />
  <br />

  <a href="https://github.com/fahim-dskun/serverpicker-plus/releases/tag/v1.1.0"><img src="https://img.shields.io/github/v/release/fahim-dskun/serverpicker-plus" alt="ServerPicker+ v1.1.0" /></a>
  <img src="https://img.shields.io/badge/platforms-Windows%20%7C%20Linux-181818" alt="Supported Platforms: Windows and Linux" />
  <a href="LICENSE"><img src="https://img.shields.io/github/license/fahim-dskun/serverpicker-plus" alt="GPL-3.0 License" /></a>
  <a href=".github/workflows/build-and-test.yml"><img src="https://github.com/fahim-dskun/serverpicker-plus/actions/workflows/build-and-test.yml/badge.svg" alt="Build and Test" /></a>

</div>

# ServerPicker+

Testing [v1.2.2](https://github.com/fahim-dskun/serverpicker-plus/releases/tag/v1.2.2)? See the [routing preview](#routing-preview). Installed v1.2 and v1.2.1 users can enable **Include Beta Updates** and check for updates. The downloads below are for stable v1.1.0.

Games like Counter-Strike 2 and Deadlock don't let you pick a specific matchmaking region out of the box. That gets annoying fast when you queue late at night into faraway servers, or when you play with friends in different regions and matchmaking keeps dropping everyone on a server that only works well for one person.

ServerPicker+ lets you block or allow game relay regions on your PC from one window. It is a fork of [Server Picker X](https://github.com/FN-FAL113/server-picker-x) by [FN-FAL113](https://github.com/FN-FAL113), with an updated Avalonia interface, custom presets, latency sparklines, network diagnostics, scoped firewall cleanup, and optional UI audio.

It is free, open-source, and available for Windows, with experimental Linux support.

> ServerPicker+ works by blocking game relay IPs in your local firewall. It cannot force a matchmaker to pick one exact server or guarantee lower ping, and blocking too many nearby regions will slow down queue times.

## Screenshots

These screenshots were taken in ServerPicker+'s preview mode, which uses simulated server and firewall data.

| Choose Your Game (Spotlight Hover) | CS2 Server Dashboard |
| :---: | :---: |
| ![Four-game selection screen in ServerPicker+ showing Counter-Strike 2, Deadlock, Marathon, THE FINALS, and CS2 Perfect World](docs/screenshots/03_game_picker_hovered.png) | ![CS2 server list in ServerPicker+ showing latency, packet loss, ping history, shared relay indicator, and firewall status pills](docs/screenshots/04_dashboard_cs2.png) |

| Party overview | Optimal Server |
| :---: | :---: |
| ![Host controls and party members](docs/screenshots/20_party_overview.png) | ![Ranked servers with individual pings](docs/screenshots/21_party_optimal.png) |

| Saved Presets Editor | Network Diagnostics & Safe Repair |
| :---: | :---: |
| ![Presets view showing saved server configurations, Allow/Block toggle checkboxes, and Save Server Changes controls](docs/screenshots/07_presets_view.png) | ![Network Diagnostics showing Internet, DNS, Gateway, Steam API, Firewall status, and Safe Repair tools](docs/screenshots/10_network_diagnostics.png) |

<details>
<summary>More screenshots: Themes, Tutorial Tour, Audio, and Recovery</summary>

| Appearance & Theme Selector | Amethyst Purple Theme | Quick Start Tutorial |
| :---: | :---: | :---: |
| ![Appearance settings with 7 selectable color themes, list density, spotlight toggle, and reduced motion](docs/screenshots/08_settings_appearance.png) | ![ServerPicker+ running Amethyst Purple theme](docs/screenshots/17_appearance_purple.png) | ![ServerPicker+ Quick Start interactive tutorial welcome prompt](docs/screenshots/16_tutorial_welcome.png) |

| Light Mode Theme | Audio Settings | Safe Recovery |
| :---: | :---: | :---: |
| ![ServerPicker+ running Light Mode theme](docs/screenshots/18_appearance_light.png) | ![Audio settings with sound toggle, 30 percent default volume slider, Preview Sound button, and Restore Defaults](docs/screenshots/09_settings_audio.png) | ![Recovery screen with impact preview, scoped firewall cleanup options, and session activity log](docs/screenshots/11_recovery.png) |

</details>

## Why use ServerPicker+

### Finding a middle ground with friends
If you're on the US West Coast and your friend is on the East Coast (or in another country), matchmaking often gives one of you 20 ms ping and the other 100+ ms. Blocking the extremes on each side and leaving a central region open (such as Chicago for North America, or Frankfurt/Vienna in Europe) pushes matchmaking toward a fairer middle ground. You still choose the regions yourself. Use Party to share the selection with friends.

### Skipping bad routes and saving presets
You can check latency and packet loss to each relay cluster, block regions with bad routing, and save separate presets for solo queues, different friend groups, or different games.

### Checking network state in one place
Before changing firewall rules, **Settings -> Diagnostics** runs read-only checks on your adapter, DNS, router gateway, Steam API reachability, and active firewall rules.

## Supported games

ServerPicker+ uses the Steam Datagram Relay (SDR) definitions from Server Picker X:

| Game | Notes | Target Network |
| :--- | :--- | :--- |
| **Counter-Strike 2** | Main global relay list (`China` relays excluded by default) | Steam Datagram Relay (App ID `730`) |
| **Counter-Strike 2 (Perfect World)** | Alternative setup listing mainland China relay clusters | Steam Datagram Relay (App ID `730`) |
| **Deadlock** | Global Steam Datagram Relay locations | Steam Datagram Relay (App ID `1422450`) |
| **Marathon** | Global Steam Datagram Relay locations | Steam Datagram Relay (App ID `3065800`) |
| **THE FINALS** | Global Steam Datagram Relay locations | Steam Datagram Relay (App ID `2073850`) |

Valve's games route traffic through public SDR relay points rather than exposing game server IPs directly. Blocking a relay region stops your PC from reaching it, though SDR can still route through any unblocked relays that remain.

*ServerPicker+ is not affiliated with or endorsed by Valve Corporation, Bungie, Embark Studios, or any game publisher.*

## What changed from Server Picker X

ServerPicker+ keeps the core idea of [Server Picker X](https://github.com/FN-FAL113/server-picker-x) (cross-platform Windows/Linux blocking, ping and packet-loss checks, server clustering, presets, localization, and SDR support) and reworks the desktop interface and firewall safety layer on top of it.

- **Themes and layout**: Starts in True OLED Black with 6 extra themes (Normal Dark, Light Mode, Amethyst Purple, Cobalt Blue, Emerald Forest, and Crimson Ember) under **Settings -> Appearance**, a four-game picker at launch, a left navigation rail, and an optional 4-step Quick Start tutorial.
- **Server selection** keeps checked rows separate from applied rules. Use the bottom bar to apply them.
- **Presets and dashboard switcher**: Save selections as Allow-list or Block-list presets with a live count preview, import or export JSON backups, get warned about unsaved edits, and switch presets straight from the top-right **Presets** menu (including **Low-Ping Preset (Auto)**).
- **Server metrics**: Shows best latency, packet loss, a recent latency sparkline, **Low Ping** badges, **Shared Relay** badges when games share relay IPs, and Comfortable/Compact row density.
- **UI audio and tray behavior**: Optional synthesized PCM sound cues (`30%` default volume, mute toggle, `winmm` on Windows and `pw-play`/`paplay`/`aplay` on Linux), close-to-tray support, and startup warnings if leftover rules from an earlier session or Server Picker X are active.
- **Scoped firewall ownership and recovery**: Every rule created by ServerPicker+ is tagged (`ServerPickerPlus` / `SP+;v1;` on Windows, isolated `SERVERPICKER_PLUS` `iptables` chain on Linux). Unblocking or resetting never wipes unrelated Windows Firewall, VPN, or third-party rules. Firewall status (`Blocked`, `Unblocked`, `Partial Block`, `Unknown`) is verified against actual firewall state instead of guessed from ping failures.

## Getting started

> You do not need Git, Visual Studio, or the .NET SDK to run the app. Choose your download below.

### Windows (10 / 11, 64-bit)

**For automatic updates**, download [ServerPickerPlus-win-Setup.exe](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.1.0/ServerPickerPlus-win-Setup.exe) and run it once. If you already use the ZIP, close the portable app first. Start the installed copy from now on.

**To stay portable**, download [ServerPickerPlus-win-Portable.zip](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.1.0/ServerPickerPlus-win-Portable.zip), extract the whole folder and run `ServerPickerPlus.exe`. Keep the DLLs and `ServerDefinitions.json` beside it. Portable builds tell you when an update is available.

Windows builds are unsigned. SmartScreen may show an unknown publisher warning. Before opening either download, run `Get-FileHash .\ServerPickerPlus-win-Setup.exe` in PowerShell (substitute the ZIP filename if needed) and compare the result with [SHA256SUMS.txt](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.1.0/SHA256SUMS.txt). The app asks for administrator access to manage its Windows Firewall rules.

### Linux (64-bit, `iptables`, Experimental)

> I primarily use Windows, so I haven't been able to test the Linux build across different distributions and desktop environments. Linux support is experimental. If you run into issues on Linux, please open an issue or pull request.

1. Download [ServerPickerPlus-v1.1.0-linux-x64.tar.gz](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.1.0/ServerPickerPlus-v1.1.0-linux-x64.tar.gz).
2. Compare its `sha256sum` output with [SHA256SUMS.txt](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.1.0/SHA256SUMS.txt).
3. Extract the archive (`tar -xzf ServerPickerPlus-v*-linux-x64.tar.gz` in a directory containing one archive), keeping `ServerPickerPlus`, `libHarfBuzzSharp.so`, `libSkiaSharp.so`, `ServerDefinitions.json`, and `RunServerPickerPlus.sh` together.
4. Make the launcher script executable and run it:
   ```bash
   chmod +x RunServerPickerPlus.sh
   ./RunServerPickerPlus.sh
   ```
   `RunServerPickerPlus.sh` preserves your desktop session environment for tray icons and links while handling executable permissions and `iptables` elevation.
5. **Requirements and notes:**
   - Needs standard `iptables` with `sudo` access (`nftables`-only setups without `iptables-nft` compatibility or immutable sandboxes are not supported out of the box).
   - UI sounds are optional and use `pw-play` (PipeWire), `paplay` (PulseAudio), or `aplay` (ALSA).
   - System tray uses StatusNotifierItem / AppIndicator on GNOME and KDE; window managers without tray support minimize normally.

### Quick workflow

*Only change firewall rules on machines and networks you are authorized to manage.*

1. Pick a game on the home screen (`Counter-Strike 2`, `Deadlock`, `Marathon`, `THE FINALS`, or `CS2 Perfect World`).
2. Wait for ping and firewall checks to finish, or click **Refresh**.
3. Click rows to select them (selecting a row only checks its box; it does not touch your firewall yet).
4. Apply changes with the bottom bar, the **Presets** menu, or right-click:
   - **Use Selected** allows checked regions and blocks the rest for this game. **Toggle Selected** opens blocked rows and blocks open or partially blocked rows.
   - Right-click a checked row for **Only use selected servers (Block Others)**. On an unchecked row, the same action selects and opens just that region.
   - Select 2 or 3 preferred servers, click **+ Save as Preset**, leave **Selected servers are ALLOWED** checked, and click **Save & Apply**.
   - Click **Unblock All (This Game)** or pick **Unblock and Exit** on close to return to normal.

## Playing with a party

Pick a game and open **Party** in the sidebar. Check your display name before connecting. A name is required. It starts with your computer name unless you saved a custom one. Everyone in the room can see it. Choose **Create Party** and share the code or invite link privately. Anyone with the code can join until all 12 spots are taken.

- Paste a code like `ABC-234` or a link like `serverpickerplus://join/ABC234`. Clicking a link opens the Party panel in the running app or starts it. Choose **Join Party** to let the host change your ServerPicker+ rules.
- The host's applied blocks sync when you join. Checking rows alone changes nothing. Block, unblock, use a single server or apply a preset to share the resulting selection. Each player resolves the relay IDs locally.
- **Pause Sync** keeps you in the room and lets you edit local rules. **Resume Sync** applies the latest selection. The host can choose **Make Host** and confirm. When the host leaves, the longest-connected remaining player takes over. A lost connection gives the host 15 seconds to reconnect.
- Hosts can choose **Kick** beside a player or confirm **Kick All** to remove everyone else. Removed players disconnect without retrying.
- Leaving, being kicked, disconnecting permanently or exiting cleanly restores your pre-party rules. This also undoes edits made while paused. Minimizing to the tray keeps the session active. The snapshot lives in memory. After a crash, check **Settings > Recovery** for leftover rules.

The Windows app registers links for your account on startup. On Linux, launch the script once in your desktop session with `xdg-mime` available. If the browser or chat app blocks custom links, paste the code in **Party**.

### Finding a server together

Open **Party → Optimal Server** to see up to five choices. Players share their measured times for each relay cluster. No relay addresses or firewall commands are sent. Results refresh when someone joins or the host changes games. Anyone can select **Refresh Party Pings** once every seven seconds per room. After 12 seconds, the list uses the reports it has and names anyone still missing.

- **Best middle ground** minimizes the highest ping. Ties go to the lower average, then the smaller spread.
- **Best for majority** favors a strict majority while keeping every reporting player at or below 185 ms. With five or more reports, a **Squad pick** can take this slot if everyone except one player gets 110 ms or less and the slower player stays within 200 ms.
- The list skips timeouts and avoids pings above 200 ms. If no shared option meets that limit, the best reachable server gets a high-ping warning.

Hosts can check several picks and apply the selection together. **Use Only** opens just one. Hover over the party maximum on **Servers** for individual results. Reports include an optional list of routed cluster IDs. Older clients send only latency.

## Troubleshooting a route

Run **Settings → Diagnostics**. **Active Conflicts** shows VPNs carrying sampled internet or Valve traffic, running route optimizers, proxy settings and firewall policies that may affect the app. A running booster is a reason to check your setup, not proof that it intercepted a packet. The scan reads network settings without changing them. It reports unavailable checks separately.

A ZeroTier, Hamachi, Radmin or Tailscale interface normally appears under **Virtual networks and other information**. If a mesh network carries an exit or game route, the app moves it to Active Conflicts. ServerPicker+ split tunnels stay informational. Dormant network filters are ignored.

If a WARP request fails, open **Settings → About → Open Log Directory** and look for `[WARP]` in `server_picker_plus_log.txt`. The log includes the HTTP status, Cloudflare request ID when returned and a short error category. A 429 means you should wait before retrying. You can also import a WireGuard profile. Registration uses Cloudflare's consumer protocol and can change without notice.

The app keeps the current log and four older files, up to 5 MiB each. Check the relevant lines before sharing them. Never attach your settings, invite, account credentials or WireGuard profile to a bug report.

## Routing preview

Open **Routing → Start Monitoring** with the game selected. Windows checks UDP endpoints for the selected game's process using ETW. Linux checks refreshed UDP entries in conntrack, which cannot identify the process. Ingress is inferred from traffic to the official Valve relay list. ICMP probes may be filtered and measure relay health, not in-game packet loss. On Windows the monitor can also read new lines in an existing CS2 or Deadlock console log when the command line in the log confirms `-condebug`.

**Reroute Away From This Relay** adds a temporary outbound UDP block for the current POP. It requires clean replies from two other unblocked POPs. Without a new flow, the app releases the block after five seconds. Stopping monitoring, leaving Routing or losing the flow also releases it. Auto-reroute starts off and looks for at least ten seconds of degradation. A switch can interrupt play. Try a practice match first.

### Compare paths on Windows and Linux

1. Open **Routing → Split routes** between matches. On Windows, choose **Install WireGuard**, finish the official installation and click **Re-check**. If winget is unavailable, the button opens [WireGuard's download page](https://www.wireguard.com/install/). Linux needs `wireguard-tools`, `iproute2`, `iptables` and `conntrack`.
2. Choose **Add Free Cloudflare WARP** and review the terms before registering a public key. This experimental integration uses Cloudflare's consumer registration endpoint. It needs no WARP app or account, but Cloudflare may decline the request or change the response.
3. Alternatively, choose **Import WireGuard .conf**. Use a single-peer profile with an IPv4 address from Proton VPN, Mullvad, Surfshark, NordVPN if your plan offers a compatible export, or [your own relay](#your-own-relay). You can compare up to six profiles.
4. Click **Compare & Use Best**. The app checks for match traffic, measures each open relay cluster directly, then tries each profile in turn. On Windows it checks the handshake and route table before probing. The table shows both samples, the difference and the path in use.

A route needs to save at least 8 ms by default or reduce measured loss by at least one percentage point, without worsening either metric. Adjust **Minimum gain** to change the latency threshold. Ten ICMP probes to one relay per POP give only a rough estimate of loss. If no route qualifies, the app stays direct. Otherwise it reconnects each winning profile with just its winning relay IPs. Party members use their own measured paths as the host changes which servers are open.

### What changes on your PC

ServerPicker+ bundles no VPN driver. Windows uses the installed WireGuard client's signed command-line tools. The app builds fresh configs from selected fields and ignores imported routes, DNS and scripts. Only exact IPv4 `/32` destinations from Valve's relay list are eligible. Any app contacting one of those IPs shares its path. Other destinations keep their existing routes.

On Windows, only Administrators and SYSTEM can access the temporary config. ServerPicker+ deletes it after the handshake and protects the saved WARP profile with current-user DPAPI. **Forget WARP** removes the local copy. Linux passes keys to `wg` on standard input. Imported profiles and Linux WARP keys stay in memory for this session. Keep your original files private.

**Disconnect** removes the active tunnels. Switching games, leaving a party or exiting the app also clears them. After a crash, open **Settings → Recovery → Reset Split-Route Tunnel**. This checks ServerPicker+ services separately from your other WireGuard tunnels.

### Your own relay

Review [setup-wireguard-relay.sh](tools/setup-wireguard-relay.sh) before running it as root on a fresh Ubuntu VM. For CS2, run `sudo bash tools/setup-wireguard-relay.sh YOUR_PUBLIC_IPV4 730`. Replace 730 with 1422450 for Deadlock, 3065800 for Marathon or 2073850 for THE FINALS. The script installs packages, enables IPv4 forwarding, adjusts UDP buffers and starts a WireGuard service on UDP 51820. Allow that port from your client IP in the VM and cloud firewalls. Transfer `/root/serverpicker.conf` privately and import it in Routing. Keep one key per player. The script doesn't log traffic. System and cloud logs are separate. The allowed IP list is a snapshot, so check it when Valve changes the catalog. Stop the service with `sudo systemctl disable --now wg-quick@spprelay`.

### Party service

The desktop app connects to `wss://serverpicker-party.fahimzzmn93.workers.dev`. For local Worker development, run `npm install` and `npm run dev` in `party-worker` with Node 24. Run `npm test` and `npm run smoke` there in another terminal.

### Updates

The installed Windows app uses Velopack. Choose **Download & Restart** to install an update. Portable Windows and Linux builds show **Open Releases** so you can download and replace the files yourself.

Stable updates are the default. From v1.2 onward, turn on **Settings → General → Include Beta Updates** for GitHub pre-releases. The next check uses the new setting. After a maintainer promotes a release, it becomes eligible for stable users on their next check.

## Frequently asked questions

**Will ServerPicker+ guarantee a specific matchmaking server?**
No. Blocking relay regions stops your PC from reaching them, which narrows what the matchmaker can pick, but the game's matchmaker still makes the final call.

**Will it lower my ping?**
It can prevent matches on faraway or poorly routed relays, but it cannot speed up your internet connection or improve routing to servers that are already closest to you.

**Why does it ask for administrator or `sudo` permission?**
Editing Windows Firewall rules and Linux `iptables` rules requires elevated privileges. ServerPicker+ never touches game files and only manages its own tagged firewall rules.

**Is ServerPicker+ a VPN?**
By default the app uses your existing network. On Windows and Linux you can explicitly compare and use WireGuard profiles for Valve relay addresses.

**What if matchmaking takes too long or fails to confirm a match?**
You likely blocked too many nearby regions. Unblock one or two nearby backup regions, or click **Unblock All (This Game)**.

**What does "Unblocked" mean?**
It means ServerPicker+ has no active block rule for that region on your PC. It cannot override blocks set by your router, ISP, VPN, or school/work network.

**What if I used Server Picker X before?**
At startup, ServerPicker+ checks for older `server_picker_x_*` rules and lets you review or clear them under **Settings -> Recovery**. It can also migrate your old `settings.json` on first run while keeping a backup.

**Is it approved by Valve or other publishers?**
No. It is an independent community tool with no affiliation with Valve, Bungie, Embark Studios, or anti-cheat providers.

**Is Linux supported?**
Linux support is experimental via the `linux-x64.tar.gz` archive and `./RunServerPickerPlus.sh` for 64-bit desktops with `iptables`. Feedback and PRs from Linux users are welcome.

**How do I report a bug?**
Open an issue on the [Issues page](https://github.com/fahim-dskun/serverpicker-plus/issues) with your OS, ServerPicker+ version from Settings, steps to reproduce, and relevant non-sensitive lines from **Settings -> About -> Open Log Directory** (`logs\server_picker_plus_log.txt`).

## Troubleshooting

| Issue | Likely Cause | What to Try |
| :--- | :--- | :--- |
| **"Unable to load servers"** on launch | No internet access or Steam SDR API unreachable | Check internet/DNS in **Settings -> Diagnostics**, temporarily turn off strict VPNs, and click **Retry Connection**. |
| **Buttons do nothing / firewall errors** | App not run as Admin (`sudo`) or missing files | Run `ServerPickerPlus.exe` from the extracted folder with UAC approved on Windows, or launch `./RunServerPickerPlus.sh` on Linux. |
| **Servers show a dash or `Unreachable`** | Active block, strict VPN/router firewall, or offline relays | Unblock the region and click **Refresh**, or run **Settings -> Diagnostics**. |
| **No UI sound when clicking** | Audio off, volume at `0%`, or no Linux audio player | Check **Settings -> Audio**, verify the switch is ON and volume > 0%, or click **Restore Defaults (30%)**. |
| **"Leftover / Legacy rules detected" banner** | Previous session exited with blocks active, or old Server Picker X rules exist | Click **Clean Up Rules (All Games)** or inspect details in **Settings -> Recovery**. |

<details>
<summary>Technical details and architecture</summary>

- **Windows**: Windows 10/11 (x64), Windows Defender Firewall service (`INetFwPolicy2` COM API), Administrator elevation for live firewall edits. Ships self-contained on `.NET 10`.
- **Linux**: 64-bit Linux with `iptables` (`sudo`), X11 or Wayland, optional `pw-play` / `paplay` / `aplay` for audio, optional SNI/AppIndicator for tray icons.
- **Stack**: C# / `.NET 10`, Avalonia UI 12, `CommunityToolkit.Mvvm`, `Microsoft.Extensions.DependencyInjection`.
- **Firewall ownership**: `ServerPickerPlus` rule naming, grouping, and `SP+;v1;` metadata on Windows; isolated `SERVERPICKER_PLUS` `iptables` chain on Linux. System-wide resets (`netsh advfirewall reset` / `iptables -F`) are never run.
- **User data**: `%AppData%\ServerPickerPlus\` (Windows) or `~/.config/ServerPickerPlus/` (Linux) for `settings.json`, logs (`server_picker_plus_log.txt`), and backups.
- **Tests**: `ServerPickerX.Tests` covers mocked firewall, settings, ping, diagnostics, lifecycle, audio, and versioning layers. See [`docs/TESTING.md`](docs/TESTING.md).

</details>

<details>
<summary>Building from source</summary>

```bash
git clone https://github.com/fahim-dskun/serverpicker-plus.git
cd serverpicker-plus

# Restore & Debug Build
dotnet restore ServerPickerX.slnx
dotnet build ServerPickerX.slnx -c Debug

# Run Unit Tests (mocked firewall & network layers)
dotnet test ServerPickerX.Tests.slnx

# Run Non-Elevated UI Preview Host (simulated firewall + real interface audio)
dotnet run --project .\ServerPickerPlus.Preview\ServerPickerPlus.Preview.csproj -c Debug

# Publish Single-File Release Builds
dotnet publish ServerPickerX/ServerPickerX.csproj -c Release -r win-x64 -p:PublishTrimmed=false
dotnet publish ServerPickerX/ServerPickerX.csproj -c Release -r linux-x64 -p:PublishTrimmed=false
```

Release outputs go to `ServerPickerX/bin/Release/net10.0/<win-x64|linux-x64>/publish/`.

</details>

## Release builds

Pushes to `develop` test both platforms and build the packages. To publish a testing build, run **Tag a release** on `develop` with the tag (for example, `v1.2.2`). The workflow compares it with `1.2.2`, packs the normalized version, verifies the uploaded checksums and marks the release as a GitHub pre-release. Promotion is manual.

## Credits

ServerPicker+ is based on [Server Picker X](https://github.com/FN-FAL113/server-picker-x) by [FN-FAL113](https://github.com/FN-FAL113), which provides the core server definitions, Steam Datagram Relay handling, and firewall concepts. ServerPicker+ is maintained by [fahim-dskun](https://github.com/fahim-dskun/serverpicker-plus). AI coding tools were used to assist with parts of the UI rewrite, refactoring, documentation, and test suite.

See [`docs/ASSETS_AND_LICENSING.md`](docs/ASSETS_AND_LICENSING.md) and [`CHANGELOG.md`](CHANGELOG.md) for asset attribution and version history.

## License

Licensed under the [GNU General Public License v3.0 (GPL-3.0)](LICENSE).

This project is not affiliated with Valve Corporation, Bungie, Embark Studios, or any game publisher. All game names and trademarks belong to their respective owners. Use ServerPicker+ only on computers and networks you are authorized to manage.
