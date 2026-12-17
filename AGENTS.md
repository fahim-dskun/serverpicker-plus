# AGENTS.md

## App Overview
A Windows/Linux desktop application designed to manage access to global CS2, Deadlock and other configured game servers by blocking
or unblocking specific servers based on their geographic location. The primary function of this tool is server filtering for distributed gaming networks.

## Repository Overview
This repository contains a **AvaloniaUI** desktop application named *ServerPickerX*.
The project is a .NET 10.0 that bundles all resources into
a single file `<PublishSingleFile>true</PublishSingleFile>` and it can run independently without requiring .NET SDK `<SelfContained>true</SelfContained>`. 
The code follows the MVVM pattern with ViewModels exposed through `Microsoft.Extensions.DependencyInjection` specifically a 
static singleton IoC service container in `App.axaml.cs`.

## Build / Publish Guidelines
```bash
# Clean and build (debug)
dotnet clean ServerPickerX.slnx

# Development build for current platform
dotnet build ServerPickerX.slnx -c Debug

# Release build for windows platform
dotnet publish ServerPickerX.slnx -c Release -r win-x64

# Release build for linux platform
dotnet publish ServerPickerX.slnx -c Release -r linux-x64
```
The output binary is located under `ServerPickerX/bin/Release/net10.0/<win-x64|linux-x64>/publish`.

## Linting & Formatting Guidelines
```bash
# Check formatting without making changes
# Requires dotnet-format (dotnet tool install -g dotnet-format)
dotnet format ServerPickerX.slnx --verify-no-changes

# Apply formatting automatically, ask for permission first before executing this command
# WARNING: This rewrites files. Use only in CI or when you intend to change code.
dotnet format ServerPickerX.slnx
```

## Testing Guidelines
> **Note**: When adding tests, follow these guidelines:
>
> * Place test projects in a sibling folder named `Tests`.
> * Target the same framework (`net10.0`).
> * Use xUnit as the testing framework
>
```bash
# Create a new test project

dotnet new xunit -n ServerPickerX.Tests --framework net10.0

# Add reference to the main project

dotnet add ServerPickerX.Tests/ServerPickerX.Tests.csproj reference ../ServerPickerX/ServerPickerX.csproj
```
* Run all tests:
```bash

dotnet test ServerPickerX.Tests.slnx
```
* Run a single test (fully-qualified name):
```bash

dotnet test --filter "FullyQualifiedName=ServerPickerX.Models.ServerModelTests.ParseTest"
```

## Code Style Guidelines
| Area | Guideline |
|------|-----------|
| **Imports** | System namespaces first, then project namespaces. Keep `using` statements sorted alphabetically and grouped by scope.
| **Formatting** | 4 spaces per indentation level; no tabs. End each file with a single newline. Do not leave trailing whitespace on any line.
| **Naming** |
| &nbsp;&nbsp;*Public members (classes, methods, properties)* | PascalCase (e.g., `LoadServers`, `ClusterUnclusterServers`).
| &nbsp;&nbsp;*Private fields* | camelCase prefixed with an underscore (`_jsonSetting`).
| &nbsp;&nbsp;*Local variables* | camelCase without underscore.
| **Async** | All asynchronous methods return `Task` or `Task<T>`. Use the `async` keyword only when you await inside.
| **Exception Handling** | 
• Catch only specific exceptions you can handle.
• Log errors with `FileLoggerService` and use `MessageBoxService` to display errors inside a catch block.
| **MVVM Conventions** |
| &nbsp;&nbsp;*ViewModels* | Inherit from `ObservableObject` (CommunityToolkit.Mvvm). Use `[ObservableProperty]` for properties that should notify UI changes. Keep commands as `ICommand` or `RelayCommand`.
| &nbsp;&nbsp;*Views* | Prefer code-behind only for view logic that cannot be expressed in XAML, such as dynamic tooltips. Keep view models free of UI references except for displaying errors using messageboxes.
| **Resources** |
| &nbsp;&nbsp;*Images* | Store in `Assets/` and reference via pack URIs (`/Assets/...`).
| &nbsp;&nbsp;*Styles* | Define reusable styles in `Styles/*.axaml`. Register new style files by appending inside App.axaml inside `<Application.Styles></Application.Styles>`.

## Build & CI Checklist
- [ ] All tests pass (`dotnet test ServerPickerX.Tests.slnx`).
- [ ] Code passes linting (`dotnet format ServerPickerX.slnx --verify-no-changes`).
- [ ] Publish output contains an executable and other dependencies.

## Party and update checks

- Keep the party view in the main shell. Publish verified firewall state after an applied action. Never publish row selections, IPs, credentials or commands. ServerDefinitions.json defines games and filters. Validate each relay against the local SDR data for that game before changing anything.
- Keep the snapshot local. Restore only verified ServerPicker+ rules on leave, disconnect and clean exit. Minimizing to the tray keeps the party alive. Keep external invites behind the Join Party button and pass only a validated code over the per-user activation pipe.
- Use Node 24 for `node --test party-worker/room.test.mjs`. From party-worker, run `npm install`, then `npm run dev` and `npm run smoke` in separate terminals. For an authorized deployment, verify the account with `npx wrangler whoami`, run `npm run deploy` and test the returned WSS URL. Keep the SQLite migration history and hibernation attachments compatible with live rooms.
- Run `dotnet test ServerPickerX.Tests.slnx -p:DefineConstants=PARTY_LIVE --filter FullyQualifiedName~LiveParty_` for a two-client check against the deployed Worker. It uses simulated firewalls. The regular tests need no external service.
- Velopack must run before Avalonia. Keep the per-user updater in the unelevated launcher. The elevated window returns its update choice on exit. Portable and Linux builds open GitHub Releases. The release workflow reads the vpk tool version from the app's Velopack reference.
- Work on `develop`. Review the packaging run and checksums before merging. Leave the merge and version tag to the maintainer. Only a version tag publishes assets.

## Logs and diagnostics

- Log operations and counts. Keep Party secrets, raw network payloads, credentials, keys and invite links out of logs. Use only allowlisted WARP error details. Test rotation and redaction with synthetic values.
- Keep Diagnostics read-only. Check system routes before labeling a VPN active. Filter bindings are not adapters. Distinguish running apps from evidence of a selected tunnel route. Never report a clean scan when required checks failed.
- Use mocked registration in CI. A live WARP registration requires consent to the Cloudflare terms and a plan to remove the test device.

## Routing and release checks

- Accept only exact IPv4 relay addresses from Valve's HTTPS catalog for a supported app ID. Never accept routes from profiles, chat, room data or custom server URLs. Never run imported commands or persist plaintext keys.
- Windows monitoring uses the kernel network ETW provider and limited process image queries. Linux uses read-only conntrack. Use only the installed, signed WireGuard for Windows tools. Never bundle a driver or switch the consumer WARP client.
- Rebuild single-peer configs from permitted fields, including imports from Proton, Mullvad, NordVPN or a VPS. Drop DNS, scripts and supplied routes. Use exact Valve /32s, verify handshakes and paths, then narrow to open POPs that beat Direct. Test real Windows services only on disposable runners.
- Require consent before free WARP registration. Mock the endpoint in tests. Keep temporary configs restricted to Administrators and SYSTEM, remove them after startup and use current-user DPAPI for the saved Windows profile.
- Test native Linux route changes only inside an isolated network namespace. Keep the two-alternative guard and five-second rollback independent of probe timing. Temporary rules stay separate from party and preset snapshots.
- For v1.2.2 use develop, source 1.2.2 and annotated tag v1.2.2. Verify both GitHub feeds and the Latest pointer. Stable promotion is a separate maintainer action.

## Other Instructions
- If you are unsure how to do something, use `gh_grep` tools to search code examples from GitHub or use `context7` tools to search for project/code documentations
- To prevent reasoning loops, follow these strict rules:
    1. If the last 3 turns show similar patterns, immediately switch to a different strategy or ask for user clarification.

## Commit, PR, and Documentation Conventions
- Use concise conventional commit messages (for example, `feat: add Linux support`, `fix: resolve server selection issue`, `docs: update installation instructions`, `chore: update dependencies`).
- Keep pull request titles, release titles, and workflow names concise and descriptive, using consistent version formatting (`v1.2` for tags, `ServerPicker+ v1.2` for titles).
- Write documentation and release notes in plain, direct English with consistent capitalization, avoiding marketing language and unnecessary em dashes.
- Maintain accurate attribution for upstream projects, contributors, and development assistance in Credits or Acknowledgments sections rather than in commit or PR prefixes.

