# ServerPicker+ v1.0

ServerPicker+ is now officially out of beta.

## Highlights in v1.0

- Added country flag resolution for Datapacket relays (`dfra`, `dfjr`, `dlhr`, `dvie`) and provider fallback matching across all bundled games.
- Branded the Windows Velopack installer (`ServerPickerPlus-win-Setup.exe`) with the multi-resolution ServerPicker+ icon, a True OLED Black splash image, matching progress color, and full package metadata.
- Set stable builds to skip beta updates by default while keeping the **Include Beta Updates** option available under **Settings > General**.

## Play with the same server list

- Up to 12 players can join a party. When the host blocks or unblocks a relay, each player applies the change locally. **Pause Sync** lets you make your own changes. Leaving or losing the connection for good restores your previous rules.
- Choose **Make Host** to hand over control. If the host drops offline, they have 15 seconds to reconnect before another player takes over.
- Open a `serverpickerplus://join/<CODE>` link to launch the app or bring the existing window forward. You choose **Join Party** before anything changes.

## Downloads and updates

**Installing on Windows for the first time or switching from the ZIP?** Run [ServerPickerPlus-win-Setup.exe](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.0.0/ServerPickerPlus-win-Setup.exe) once to enable automatic updates through Velopack. Use the installed copy from then on. Choose **Download & Restart** when an update appears.

The [Windows portable ZIP](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.0.0/ServerPickerPlus-win-Portable.zip) and the experimental [Linux x64 archive](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.0.0/ServerPickerPlus-v1.0.0-linux-x64.tar.gz) still get in-app update notices. Choose **Open Releases** to download the next version manually.

Windows builds are unsigned, so SmartScreen may show an unknown publisher warning. Before running a download, compare its PowerShell `Get-FileHash` result with the matching entry in [SHA256SUMS.txt](https://github.com/fahim-dskun/serverpicker-plus/releases/download/v1.0.0/SHA256SUMS.txt).
