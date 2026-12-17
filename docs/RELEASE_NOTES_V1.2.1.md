# ServerPicker+ v1.2.1

This pre-release brings split routing to Windows. Try it between matches and see whether a different path actually helps your connection.

**Already on v1.2?** Turn on **Settings → General → Include Beta Updates**, then go to **About → Check for Updates**. If you're using the portable build, run the [Windows installer](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.2.1/ServerPickerPlus-win-Setup.exe) once to get automatic updates.

### Try split routing

1. Open **Routing**. Install the official WireGuard client if prompted, then click **Re-check**.
2. Choose **Add Free Cloudflare WARP** and review the terms, or **Import WireGuard .conf**. Single-peer IPv4 profiles from Proton VPN, Mullvad, Surfshark, a compatible NordVPN export or your own VPS work here. WARP registration is experimental and Cloudflare may decline it.
3. Click **Compare & Use Best**. Compare latency and loss side by side. Only winning relay IPs use WireGuard. If your ISP wins everywhere, the tunnel disconnects.

ServerPicker+ ignores imported DNS, scripts and routes. It bundles no driver. Windows protects saved WARP keys with DPAPI. Use **Disconnect** to return to your normal routes or **Settings → Recovery** to clean up after a crash.

Windows builds are unsigned and SmartScreen may warn you. Check the download against [SHA256SUMS.txt](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.2.1/SHA256SUMS.txt) before running it. [Windows portable](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.2.1/ServerPickerPlus-win-Portable.zip) and [Linux x64](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.2.1/ServerPickerPlus-v1.2.1-linux-x64.tar.gz) are also available.
