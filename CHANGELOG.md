# Changelog

All notable changes to **ServerPicker+** are documented in this file.

This project is a modified fork of [Server Picker X](https://github.com/FN-FAL113/server-picker-x) by `FN-FAL113`, licensed under GPL v3.

## [2.0.0] - 2026-12-05

### Added
- **True OLED Black Design System** (`Themes/OledTokens.axaml`, `Themes/Controls.axaml`): Pure `#000000` canvas, `#080808`–`#202020` tonal hierarchy, `#262626`/`#555555` hairline borders, FluentTheme accent overrides, and semantic status colors (`#4ADE80`, `#FBBF24`, `#F04455`).
- **Cursor-Responsive `SpotlightBorder` Control** (`Controls/SpotlightBorder.cs`): Localized silver/white perimeter glow tracking pointer position, persistent selected state lighting, tactile press feedback, zero continuous timers, virtualization-safe cleanup, and Reduced Motion support.
- **Four-Game Selection Experience** (`Views/Shell/GamePickerView.axaml`): Responsive 4-column / 2×2 / 1-column cards for Counter-Strike 2, Deadlock, Marathon, and THE FINALS using locally supplied artwork (`Assets/games/*.png`), plus discoverable CS2 Perfect World alternative configuration and `Remember last game`.
- **Modernized Server Dashboard** (`Views/Shell/ServersDashboardView.axaml`): Explicit selection, search, status filter, latency/status/name sorting, cluster toggle, shared-relay warnings, independent firewall status pills, block-all confirmation, and loading/empty/error states.
- **Streamlined Preset Workflow & Management** (`Services/Presets/PresetManagementService.cs`, `Views/Shell/PresetsView.axaml`): Allow-list vs. Block-list creation with live preview, duplicate, rename, edit, search, JSON import/export with schema validation, and `Restore Last Preset on Startup`.
- **Application-Scoped Firewall Ownership** (`Services/SystemFirewalls/FirewallOwnershipService.cs`, `WindowsFirewallPolicyAdapter.cs`): Explicit `ServerPickerPlus` rule naming/grouping/metadata on Windows and isolated `SERVERPICKER_PLUS` iptables chain on Linux, offline cross-game cleanup, and conservative legacy `server_picker_x_` reconciliation.
- **Lifecycle, System Tray & Single-Instance Protection** (`Services/Lifecycle/IAppLifecycleCoordinator.cs`, `Views/MainWindow.axaml.cs`): Native `TrayIcon` with Linux fallback, close behavior (`Exit` / `MinimizeToTray`), exit warning with "Do not show again", startup leftover-rule banner, and single-instance activation IPC.
- **Tactile Interface Audio** (`Services/Audio/IAudioFeedbackService.cs`): In-memory synthesized PCM UI sounds (18% default volume, rate-limited, disableable).
- **Network Diagnostics, Safe Repair & Complete Recovery** (`Services/Network/INetworkDiagnosticsService.cs`, `INetworkRepairService.cs`, `Services/Recovery/IApplicationResetService.cs`, `Views/Shell/SettingsView.axaml`): Read-only diagnostics, report export, DNS flush, official OS troubleshooter/reset launchers, and verified **Reset ServerPicker+** with backups and per-category status reporting.
- **Non-Elevated Preview Host** (`ServerPickerPlus.Preview`): Standalone `asInvoker` preview and screenshot generator using fake firewall/network services and isolated temporary settings.
- **Comprehensive Unit Tests** (`ServerPickerX.Tests`): Expanded from 23 tests to 50+ mocked tests covering ping concurrency, firewall ownership, settings migration/corruption, presets, lifecycle/tray, audio, diagnostics, recovery, and version checking.

### Changed
- Rebranded application display name, titles, assembly/executable (`ServerPickerPlus`), package metadata, logs, and repository links to `fahim-dskun/serverpicker-plus`.
- Fixed `ServerModel.PingServerAsync` cancellation and generation guards so stale/cancelled probes cannot overwrite newer ping or reachability state (resolving `Test_BlockAllAsync_WithServers`).
- Replaced destructive system-wide resets (`netsh advfirewall reset`, `iptables -F`) with verified application-scoped cleanup.
- Synced `ServerDefinitionProvider` fallback defaults with `ServerDefinitions.json` (preserving all 5 configurations) and updated `ResourceHelper` assembly resolution.
- Migrated settings storage to per-user AppData (`%AppData%\ServerPickerPlus\settings.json` / `~/.config/ServerPickerPlus/settings.json`) with atomic writes and legacy `./settings.json` migration.
- Updated `VersionService` to query `fahim-dskun/serverpicker-plus` releases safely without crashing on missing releases, invalid tags, rate limits, or offline states.

### Removed
- Removed upstream PayPal donation button and promotional donation links.
