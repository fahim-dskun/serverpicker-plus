# ServerPicker+ v1.2.2

This pre-release fixes three issues reported during Windows testing.

- **WARP registration** now handles the extra activation step Cloudflare can require. We verified registration and activation against the live service. If a request fails, the app shows the HTTP status and logs the Cloudflare request ID when available.
- **Diagnostics** no longer mistakes a disconnected NordVPN filter for an active VPN. It checks routes, running boosters such as ExitLag and GearUP, proxy settings and firewall policy. Mesh networks and ServerPicker+ tunnels appear separately.
- **Logs** now include firewall actions, Party events, route comparisons, diagnostics and update checks. Open **Settings → About → Open Log Directory** to find the latest entries. The app keeps five files and redacts credentials.

### Update from v1.2.1

Turn on **Settings → General → Include Beta Updates**, then choose **About → Check for Updates → Download & Restart**.

For automatic updates on Windows, use the [installer](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.2.2/ServerPickerPlus-win-Setup.exe). The portable ZIP and Linux archive are below. Windows builds are unsigned. If SmartScreen warns you, verify your download against [SHA256SUMS.txt](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.2.2/SHA256SUMS.txt) before running it.
