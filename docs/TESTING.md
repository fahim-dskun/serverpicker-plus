# ServerPicker+ Verification & Testing Summary

## 1. v1.1.0 release checks

| Check | Command or workflow | Coverage |
|---|---|---|
| Desktop | `dotnet test ServerPickerX.Tests.slnx` | 119 tests covering ranking, host controls, rule restoration, invite forwarding, settings and stable updates |
| Party server | `node --test party-worker/room.test.mjs` | 7 room tests covering host permissions, hibernation, pings, cooldowns and cleanup |
| Live party | `dotnet test ServerPickerX.Tests.slnx -p:DefineConstants=PARTY_LIVE --filter FullyQualifiedName~LiveParty_` | Two simulated clients test shared pings, one-click apply, both kick paths, restoration and host transfer against the deployed Worker |
| Packages | [Package and release](../.github/workflows/release.yml) | Release tests, Windows x64 installer, portable ZIP, update feed, full package, Linux x64 archive and checksums |

> Automated unit tests use mocked `IWindowsFirewallPolicyAdapter`, `IProcessService`, and simulated network probes. Passing mocked tests alone do **not** verify live OS firewall behavior.

---

## 2. Interactive Preview & Tactile Audio Status

- **Maintainer Testing (`fahim-dskun`)**: Hands-on testing of `ServerPickerPlus.Preview` confirmed the OLED black layout, custom game artwork, presets UI, spotlight effects, and real WinMM `waveOut` tactile UI audio.
- **Launch Safe Preview**:
  ```powershell
  dotnet run --project .\ServerPickerPlus.Preview\ServerPickerPlus.Preview.csproj -c Debug
  ```

---

## 3. Production Verification Status & Reported Issues

- **Resolved Production Bug (`"1 of 1 server rule failed to apply."`)**:
  - Confirmed via `%APPDATA%\ServerPickerPlus\logs\server_picker_plus_log.txt` (`Value does not fall within the expected range.` when adding Windows Firewall rules).
  - Caused by pipe (`|`) characters in `FirewallOwnershipService.BuildRuleDescription()` (`SP+|v1|...`), which violates Microsoft's `INetFwRule::put_Description` API specification.
  - Fixed by switching structured metadata to `;` (`SP+;v1;...`) with safe escaping, pre-COM validation in `WindowsFirewallPolicyAdapter`, stricter fail-closed multi-signal ownership parsing, non-empty failure diagnostics naming the log file path, accurate `Unknown` status when inspection fails, and preset apply error checking.
- **Windows Production Hands-On Check (`fahim-dskun`)**: Passed maintainer hands-on testing on Windows for V1.0 Beta 1 (`ServerPickerPlus-v1.0.0-beta.1-win-x64.zip`) after fixing the COM pipe-character defect, UI responsiveness, custom artwork, audio feedback, and reduced footprint. V1.0 Beta 2 (`1.0.0-beta.2`) extends the UI with `Block All (This Game)`, quick Presets switcher, multi-theme appearance switcher, right-click solo-server filtering, and an interactive tutorial verified via preview screenshots and automated tests. Broader hardware, ISP, and multi-environment Windows coverage remains ongoing during Beta.

---

## 4. Critical Safety Checks Before Removing Beta Tag

Conduct these checks in an isolated elevated Windows 10/11 environment (never perform unsolicited destructive resets on a primary development PC):

1. **Core Block / Unblock / Verification**:
   - Launch `ServerPickerPlus.exe` with UAC elevation, block one or more servers, verify `wf.msc` Outbound Rules contains `ServerPickerPlus_<game>_<key>_<hash>` (`Group: ServerPickerPlus`, `Description: SP+;v1;...`), then unblock cleanly.
   - Verify presets block/unblock accurately and UI status stays `Blocked` / `Unblocked` independently of ICMP reachability.
2. **Preserve Unrelated & Legacy Rules**:
   - Ensure pre-existing custom/VPN Windows Firewall rules remain untouched across **Block**, **Unblock**, **Unblock All (This Game)**, **Clean Up Rules (All Games)**, and **Reset ServerPicker+**.
   - Ensure disabled `ServerPickerPlus` rules and ambiguous `server_picker_x_*` rules are preserved cleanly.
3. **Failure & Cleanup Recovery**:
   - Verify non-elevated or unavailable firewall state surfaces clear diagnostic errors (`%APPDATA%\ServerPickerPlus\logs\server_picker_plus_log.txt`) and shows `Unknown` instead of falsely marking servers `Unblocked`.

---

## 5. Platform Compatibility Notes & Known Limitations

- **Windows (Primary Platform)**: Targets Windows 10/11 (x64), requiring Windows Defender Firewall COM (`INetFwPolicy2`) and Administrator elevation. Portable executables are unsigned; verify `SHA256SUMS.txt` before running if SmartScreen prompts.
- **Linux (Experimental)**: Built and reviewed (`SERVERPICKER_PLUS` isolated `iptables` chain; unsafe direct `INPUT` IP heuristic removed), but not yet verified across Linux desktop distributions, tray implementations (AppIndicator/SNI), or CLI audio players (`pw-play` / `paplay` / `aplay`).
- **Matchmaking**: Blocking relay regions prevents your PC from reaching those regions; the game's matchmaker still selects the final match server and ping cannot be guaranteed lower.
