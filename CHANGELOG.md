# Changelog

All notable changes to **ServerPicker+** are documented in this file.

This project is a modified fork of [Server Picker X](https://github.com/FN-FAL113/server-picker-x) by `FN-FAL113`, licensed under GPL v3.

## [v1.2.2] - 2026-12-17 · Pre-release

- Fixed WARP registration on Windows. The app now activates new devices when Cloudflare returns them disabled, handles IPv4-only responses and keeps the endpoint port intact. Failed requests show the HTTP status.
- Diagnostics checks which interface Windows or Linux actually selects for internet and Valve relay traffic. Dormant filter bindings no longer count as VPNs. Virtual LANs and ServerPicker+ tunnels have their own section.
- Added checks for running game boosters, proxies and firewall policies. The scan tells you when it can't verify a setting.
- The log now records app, firewall, preset, Party, routing, recovery and updater events. It flushes after each write and keeps five files of up to 5 MiB each. Credentials and invite links are redacted.

## [v1.2.1] - 2026-12-17 · Pre-release

- Windows can now compare direct and WireGuard paths for each Valve relay cluster. The app checks for match traffic first, verifies the handshake and keeps only the routes that improve latency or loss.
- Add a free Cloudflare WARP profile or import a single-peer WireGuard config on Windows or Linux. If Cloudflare declines registration, file import still works.
- See the active path and ping difference on Servers. Party recommendations use each player's own path.
- Windows saves WARP keys with DPAPI and removes temporary configs after startup. Recovery can clear leftover ServerPicker+ tunnel services after a crash.

## [v1.2] - 2026-12-16 · Pre-release

- **Use Selected** keeps all checked servers open. **Toggle Selected** flips individual rows. Right-click a checked row to use the whole selection.
- Party hosts can apply several recommended servers together. Ping reports can show which clusters use a split route.
- The new **Routing** view monitors Valve relay traffic, estimates jitter and loss and can temporarily block a degraded relay. Automatic failover is off by default.
- Linux builds can compare single-peer WireGuard profiles. Windows tunneling and automatic WARP switching remain disabled.
- **Include Beta Updates** follows GitHub's pre-release flag. The updater treats `v1.2` and `v1.2.0` as the same version.

## [1.1.0] - 2026-12-16

### Added

- **Party → Optimal Server** compares up to five servers using the group's live pings. See the best middle ground, a majority pick and any high-ping trade-offs. Hosts can apply a pick in one click.
- **Servers** shows the party's highest ping for each region. Hover over it to see each player's result. Pings refresh on joins, game changes and manual requests.
- Hosts can kick one player or confirm **Kick All**. Removed players leave immediately and recover their pre-party firewall rules.

### Changed

- Party names are required. The app fills in your computer name unless you've saved a custom one.
- Updates follow stable releases. The desktop app always connects to the built-in party service.
- General and About have fewer controls. The project link, fork credit, logs and update checks remain available.

## [1.0.0] - 2026-12-14 (`ServerPicker+ v1.0`)

### Added

- Resolved country flags for Datapacket relays (`dfra`, `dfjr`, `dlhr`, `dvie`) and added fallback resolution (`ServerFlagResolver`) across all server definitions and cluster keywords.
- Added a custom `640x360` OLED splash screen (`docs/branding/installer-splash.png`), `#E5E5E5` progress bar color, and full `vpk pack` title/author metadata for the Windows installer.

### Changed

- Graduated ServerPicker+ out of beta to stable `1.0.0` (`v1.0.0`), with stable builds opting out of prerelease update feeds by default while keeping the **Include Beta Updates** toggle available.

## [1.0.0-beta.3] - 2026-12-14 (`ServerPicker+ V1.0 Beta 3`)

### Added

- **Party mode** keeps up to 12 players on the same server list. When the host blocks or unblocks relays, each app updates its own firewall rules. **Pause Sync** lets you make local changes. Leaving the party or disconnecting permanently restores the rules you had before joining.
- **Make Host** hands control to another player. If the host loses their connection, they have 15 seconds to reconnect before the longest-connected player takes over.
- Invite links (`serverpickerplus://join/<CODE>`) launch ServerPicker+ or forward the invite to the running window. You still have to choose **Join Party**.
- The Windows installer (`ServerPickerPlus-win-Setup.exe`) enables automatic updates through Velopack. Portable Windows and Linux builds show an in-app notice and link to the new release.

### Fixed

- A new host can unblock grouped relays after a handoff.
- The original desktop process installs Windows updates after the elevated window closes.
- Windows packages target x64. Release builds keep the language resources and Windows firewall components that the app loads at runtime.
- Local build archives, release exports and Worker caches stay out of Git.

## [1.0.0-beta.2] - 2026-12-06 (`ServerPicker+ V1.0 Beta 2`)

### Added
- **Block All (This Game) & Color-Coded Footer Controls**: Added a red **Block All (This Game)** action button (guarded by the existing block-all confirmation prompt) alongside a green **Unblock All (This Game)** button in the dashboard action bar.
- **Dashboard Quick Preset Switcher**: Replaced the single top-right `+ Low-Ping Preset` button with a **Presets ▾** flyout menu where players can apply any of their saved presets for the active game in one click, preview the **Low-Ping Preset (Auto)** top-3 recommendation, or jump straight to **Manage Presets**.
- **Seven Appearance Themes**: Added live theme switching under **Settings → Appearance** (`True OLED Black` default, `Graphite Dark`, `Crisp Light`, `Royal Purple`, `Cobalt Blue`, `Emerald Forest`, and `Crimson Ember`), persisted in `appearance_theme` (`settings.json`) and wired dynamically across controls, converters, spotlight rims, and overlays.
- **Right-Click Server Context Menu (`Only use this server (block others)`)**: Right-clicking any server row now offers **Only use this server (block others)** (keeps the chosen region unblocked and blocks all remaining servers for the active game), plus **Block this server**, **Unblock this server**, **Ping server**, and **Toggle pin favorite**.
- **Interactive Quick Start Tutorial**: Dismissing the administrator/first-launch notice now presents an interactive welcome prompt where users can choose **Skip Tutorial** or **Continue** through a 4-step walkthrough covering server selection, presets, themes, and safe diagnostics/recovery (also replayable anytime via **Settings → General → Replay Tutorial**).
- **Expanded Automated Regression Suite (`81` unit tests)**: Added unit tests covering `BlockAll`, solo-server right-click filtering (`UseOnlyThisServerCommand`), tutorial state/persistence (`has_seen_tutorial`), live theme selection/persistence (`appearance_theme`), and dashboard preset switching.

## [1.0.0-beta.1] - 2026-12-05 (`ServerPicker+ V1.0 Beta`)

### Fixed
- **Windows Firewall COM Metadata Compatibility**: Fixed the production `"1 of 1 server rule failed to apply."` error (`Value does not fall within the expected range.` in `WindowsFirewallPolicyAdapter` / `INetFwRule::put_Description`) by migrating structured rule metadata from prohibited `|` pipe delimiters (`SP+|v1|...`) to compliant `;` semicolon delimiters (`SP+;v1;...`) with safe `%`/`=`/`;`/`|` escaping and pre-COM argument validation.
- **Fail-Closed Firewall Ownership & Cleanup**: Required strict agreement across `RuleName` prefix/hash, `Grouping`, valid `Description` metadata, `Outbound/Block` direction, and valid IPv4 addresses before treating any Windows Firewall rule as ServerPicker+-owned; prevented overwriting/deleting disabled, colliding, ambiguous legacy, or third-party rules.
- **Accurate Firewall State & Error Reporting**: Added explicit `InspectOwnedRulesAsync` status reporting so failed firewall inspections set server state to `Unknown` rather than falsely showing `Unblocked`, excluded disabled rules from active block counts, fixed `ApplyPresetAsync` to inspect and surface firewall errors, added post-write verification, and included failed operation, server key, partial progress, verification state, and log path (`%APPDATA%\ServerPickerPlus\logs\server_picker_plus_log.txt`) in error diagnostics.
- **Linux `iptables` Safety**: Removed heuristic direct `iptables -D INPUT -s ...` rule removal by IP alone during ordinary unblocking, tightened exact `spplus:v1:` comment matching, and prevented flushing `SERVERPICKER_PLUS` if non-owned rules are present.

### Changed
- Migrated first public release branding and version metadata to **ServerPicker+ V1.0 Beta** (`1.0.0-beta.1`, prerelease tag `v1.0.0-beta.1`, `AssemblyVersion`/`FileVersion` `1.0.0.0`) while keeping SemVer comparison compatible with future betas and stable `1.0.0`.
- Removed unused packages (`Avalonia.Controls.DataGrid`, `Optris.Icons.Avalonia.FontAwesome`, `Optris.Icons.Avalonia.MaterialDesign`), scoped `AvaloniaUI.DiagnosticsSupport` to Debug builds, removed unused `MainWindowViewModel` DI root registration, excluded non-runtime SVG/Linux packaging assets from `!AvaloniaResources`, enabled `EnableCompressionInSingleFile`, and downsampled game PNGs cleanly from `512×512` to `256×256`.
- Consolidated verification documentation into [`docs/TESTING.md`](docs/TESTING.md) and updated release notes for public beta distribution ([`docs/RELEASE_NOTES_V1.0_BETA.md`](docs/RELEASE_NOTES_V1.0_BETA.md)).

### Added
- **Reliable Real Tactile Audio System (`winmm` `waveOut` + Linux CLI Backends)**: Replaced `PlaySound(..., SND_MEMORY | SND_ASYNC)` buffer lifetime issues with a persistent, event-driven `WindowsWaveOutAudioBackend` (`winmm.dll`) and multi-player `LinuxAudioBackend` (`pw-play` / `paplay` / `aplay`), paired with explicit device availability reporting.
- **Cohesive 7-Cue Tactile Sound Design**: Distinct short synthesized PCM cues (`ButtonClick`, `SelectionTick`, `GameSelect`, `Navigation`, `Toggle`, `Confirm`, `Error`) with silent lead-in/tail framing, raised 30% default gain, immediate mute cancellation (`Stop()`), `Restore Defaults (30%)` action, and real audio enabled in interactive `ServerPickerPlus.Preview`.
- **Expanded Regression Suite (`76` unit tests)**: Enforced Windows COM constraints in `FakeWindowsFirewallPolicyAdapter` and added regression tests for strict ownership, disabled/colliding/ambiguous rules, failed inspections, partial failures, preset error handling, and Linux safety.

## [0.1.0-alpha.1] - 2026-12-05 (Internal Pre-Release Milestone)

### Added
- **Original Monochromatic Brand Identity & Assets**: Created vector brand marks (`Assets/branding/logo*.svg`), multi-resolution Windows `.ico` packages (`app-icon.ico`, theme-aware `tray-dark.ico` / `tray-light.ico`), Linux hicolor PNG set (`16–512 px`) and `serverpicker-plus.desktop`, plus repository banners (`docs/branding/`) and `docs/branding/BRAND_GUIDELINES.md`.
- **SemVer 2.0 Prerelease Versioning**: Added full prerelease identifier comparison and informational version detection in `VersionService` starting at `0.1.0-alpha.1`.
- **Preset Edit Safety**: Added unsaved preset change detection (`HasUnsavedPresetEdits`), inline `Unsaved changes` indicator, `Revert Changes`, and save/discard confirmation prompts before switching presets, switching games, or navigating away.
- **UI Readouts & Measurements**: Added percentage readouts beside Glow Intensity and Audio Volume sliders and dash placeholders when ping or packet loss measurements are unavailable.

### Changed
- Tightened firewall command availability (`CanBlockSelected`, `CanUnblockSelected`, `CanUnblockAll`), clarified current-game (`Unblock All (This Game)`) vs. global (`Clean Up Rules (All Games)`) labels, and hid stale summary counts during loading or error states.
- Upgraded `ComputeRecommendedLowPingServers` to require recent reachable probes, filter out high packet loss (>10%), and rank by latency plus jitter stability.
- Fixed `PresetServerModel` flag asset assembly URI resolution.

## [Unreleased / Early Modernization Baseline] - 2026-12-05

### Added
- **True OLED Black Design System** (`Themes/OledTokens.axaml`, `Themes/Controls.axaml`): Pure `#000000` canvas, `#080808`–`#202020` tonal hierarchy, `#262626`/`#555555` hairline borders, FluentTheme accent overrides, and semantic status colors (`#4ADE80`, `#FBBF24`, `#F04455`).
- **Cursor-Responsive `SpotlightBorder` Control** (`Controls/SpotlightBorder.cs`): Localized silver/white perimeter glow tracking pointer position, persistent selected state lighting, tactile press feedback, zero continuous timers, virtualization-safe cleanup, and Reduced Motion support.
- **Four-Game Selection Experience** (`Views/Shell/GamePickerView.axaml`): Responsive 4-column / 2×2 / 1-column cards for Counter-Strike 2, Deadlock, Marathon, and THE FINALS using custom game-inspired artwork (`Assets/games/*.png`), plus discoverable CS2 Perfect World alternative configuration and `Remember last game`.
- **Modernized Server Dashboard** (`Views/Shell/ServersDashboardView.axaml`): Explicit selection, search, status filter, latency/status/name sorting, cluster toggle, shared-relay warnings, independent firewall status pills, block-all confirmation, and loading/empty/error states.
- **Streamlined Preset Workflow & Management** (`Services/Presets/PresetManagementService.cs`, `Views/Shell/PresetsView.axaml`): Allow-list vs. Block-list creation with live preview, duplicate, rename, edit, search, JSON import/export with schema validation, and `Restore Last Preset on Startup`.
- **Application-Scoped Firewall Ownership** (`Services/SystemFirewalls/FirewallOwnershipService.cs`, `WindowsFirewallPolicyAdapter.cs`): Explicit `ServerPickerPlus` rule naming/grouping/metadata on Windows and isolated `SERVERPICKER_PLUS` iptables chain on Linux, offline cross-game cleanup, and conservative legacy `server_picker_x_` reconciliation.
- **Lifecycle, System Tray & Single-Instance Protection** (`Services/Lifecycle/IAppLifecycleCoordinator.cs`, `Views/MainWindow.axaml.cs`): Native `TrayIcon` with Linux fallback, close behavior (`Exit` / `MinimizeToTray`), exit warning with "Do not show again", startup leftover-rule banner, and single-instance activation IPC.
- **Tactile Interface Audio** (`Services/Audio/IAudioFeedbackService.cs`): In-memory synthesized PCM UI sounds (18% default volume, rate-limited, disableable).
- **Network Diagnostics, Safe Repair & Complete Recovery** (`Services/Network/INetworkDiagnosticsService.cs`, `INetworkRepairService.cs`, `Services/Recovery/IApplicationResetService.cs`, `Views/Shell/SettingsView.axaml`): Read-only diagnostics, report export, DNS flush, official OS troubleshooter/reset launchers, and verified **Reset ServerPicker+** with backups and per-category status reporting.
- **Non-Elevated Preview Host** (`ServerPickerPlus.Preview`): Standalone `asInvoker` preview and screenshot generator using fake firewall/network services and isolated temporary settings.
- **Expanded Unit Tests** (`ServerPickerX.Tests`): Expanded from 23 tests to 50+ mocked tests covering ping concurrency, firewall ownership, settings migration/corruption, presets, lifecycle/tray, audio, diagnostics, recovery, and version checking.

### Changed
- Rebranded application display name, titles, assembly/executable (`ServerPickerPlus`), package metadata, logs, and repository links to `fahim-dskun/serverpicker-plus`.
- Fixed `ServerModel.PingServerAsync` cancellation and generation guards so stale/cancelled probes cannot overwrite newer ping or reachability state (resolving `Test_BlockAllAsync_WithServers`).
- Replaced destructive system-wide resets (`netsh advfirewall reset`, `iptables -F`) with verified application-scoped cleanup.
- Synced `ServerDefinitionProvider` fallback defaults with `ServerDefinitions.json` (preserving all 5 configurations) and updated `ResourceHelper` assembly resolution.
- Migrated settings storage to per-user AppData (`%AppData%\ServerPickerPlus\settings.json` / `~/.config/ServerPickerPlus/settings.json`) with atomic writes and legacy `./settings.json` migration.
- Updated `VersionService` to query `fahim-dskun/serverpicker-plus` releases safely without crashing on missing releases, invalid tags, rate limits, or offline states.

### Removed
- Removed upstream PayPal donation button and promotional donation links.
