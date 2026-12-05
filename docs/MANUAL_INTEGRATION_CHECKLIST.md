# Manual Privileged Integration Testing Checklist

> **Important**: All automated tests in `ServerPickerX.Tests` use fake/mocked firewall and network adapters. Real firewall rule creation, deletion, and OS network repair must be verified manually inside an authorized, disposable Windows 10/11 VM and Linux test VM before public release.

## Windows 10 / Windows 11 (Elevated Administrator VM)

1. **First-Launch & UAC Elevation**
   - [ ] Launch `ServerPickerPlus.exe` and verify UAC elevation prompt appears cleanly.
   - [ ] Verify the First-Launch Notice displays accurately, checks "Don't show this notice again", and does not reappear on subsequent launches.
   - [ ] Verify launching a second instance activates the existing window via single-instance IPC instead of spawning a conflicting window.
2. **Pre-Existing Unrelated Rules Preservation**
   - [ ] Create a custom Windows Firewall outbound rule (`Test_Unrelated_Rule`) blocking a test IP (including an IP shared by a Valve relay).
   - [ ] Block and unblock CS2, Deadlock, Marathon, and THE FINALS servers in ServerPicker+.
   - [ ] Confirm `Test_Unrelated_Rule` remains intact and untouched throughout all block/unblock/cleanup/reset operations.
3. **ServerPicker+ Ownership Metadata & Verification**
   - [ ] Open `wf.msc` (Windows Defender Firewall with Advanced Security) → Outbound Rules.
   - [ ] Confirm created rules use prefix `ServerPickerPlus_<game>_<key>_<hash>`, Group `ServerPickerPlus`, and structured `SP+|v1|...` description.
   - [ ] Verify the UI shows **Blocked** only when the actual Windows Firewall rule exists, independent of ICMP ping results.
4. **Legacy `server_picker_x_` Reconciliation**
   - [ ] Seed a legacy `server_picker_x_Frankfurt(Germany)` rule in `wf.msc`.
   - [ ] Restart ServerPicker+ and verify the startup banner surfaces the legacy rule without deleting it automatically.
   - [ ] Verify **Recovery → Reset ServerPicker+** removes it only when the legacy checkbox is checked, while preserving unrelated/ambiguous rules.
5. **Lifecycle, System Tray & Exit Cleanup**
   - [ ] Set Close Behavior to `MinimizeToTray`, close main window, verify app minimizes to tray and active firewall rules remain intact.
   - [ ] Double-click tray icon to restore; verify tray menu displays active game and rule count.
   - [ ] Switch Close Behavior back to `Exit`, close with active blocks, verify Exit Warning prompt (`Unblock and Exit`, `Keep Blocks and Exit`, `Cancel`, `Do not show again`).
   - [ ] Force-kill process (`taskkill /F`) while blocks are active; relaunch and verify startup leftover-rule banner detects them.
6. **Network Diagnostics & Safe Repair**
   - [ ] Run **Network Diagnostics** and confirm real Internet, DNS, Gateway, Steam SDR API, and Firewall checks report accurate results.
   - [ ] Run **Flush DNS Cache** and verify exit code 0.
   - [ ] Click **Open Full Network Reset...**, verify explicit warning modal appears, and confirm it opens `ms-settings:network-reset` without executing silent resets.
7. **Tactile Interface Audio & Tray Theme Verification (V1.0)**
   - [ ] Verify Windows File Explorer, Taskbar, and `Alt+Tab` icons render crisp `app-icon.ico` graphics.
   - [ ] Switch Windows Personalization **Taskbar theme** between Dark and Light; launch ServerPicker+ and verify matching `tray-dark.ico` / `tray-light.ico` contrast.
   - [ ] With speakers/headphones connected, verify `30%` default playback on **Preview Sound**, game selection, navigation, server ticks, toggles, and confirmations — and confirm muting or `0%` volume produces total silence.

## Linux (Ubuntu / Arch VM with `iptables` & `sudo`)

1. **Chain Isolation (`SERVERPICKER_PLUS`)**
   - [ ] Run `./RunServerPickerPlus.sh` on a VM with existing `UFW`/`Docker`/`INPUT` rules.
   - [ ] Block servers and verify `sudo iptables -S SERVERPICKER_PLUS` contains only `-m comment --comment "spplus:v1:..." -j DROP` rules and `INPUT` has a single jump to `SERVERPICKER_PLUS`.
   - [ ] Run **Unblock All (This Game)** and **Reset ServerPicker+**; confirm `SERVERPICKER_PLUS` is flushed/removed while all pre-existing `INPUT`/`DOCKER`/`UFW` rules remain untouched.
2. **Tray, Desktop & Audio Fallback**
   - [ ] Verify tray icon behavior on GNOME/KDE with AppIndicator, and verify graceful minimize fallback on minimal WMs without tray support.
   - [ ] Test interactive audio with `pw-play`, `paplay`, or `aplay`, and verify clean unavailability reporting when no CLI audio player exists.
