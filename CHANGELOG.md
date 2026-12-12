## 1.0.0-beta.2 — compatibility, history, and branding update

- Added the redesigned transparent DZ emblem and regenerated the Windows application icon.
- Added a dedicated local Operation History screen and per-operation success/failure plus verification log records.
- Verification state `Unknown` now fails the apply result instead of being treated as an acceptable outcome.
- Added an early administrator check because mandatory restore-point creation requires elevation for every change operation.
- Expanded portable publishing to x64, x86, and ARM64 packages; documented the .NET 8 Windows support floor.
- Corrected rollback documentation: special operations may have best-effort reverse handlers and cannot all guarantee exact restoration.
- Reduced the minimum window size to improve usability on smaller displays.

**Validation note:** catalog validation and XML/JSON checks pass in the development environment. A .NET SDK and Windows runtime are not available here, so WPF build, tests, packaged launch, and hardware/OS testing remain required in Windows CI.

# Changelog

## 1.0.0-beta.1 — first full Beta

- Simple + Advanced modes; 6 profiles (Gaming, Streaming, Gaming + Streaming, Daily, Privacy, Lite).
- Real tweak engine: registry/service/power-scheme/special operations with real state read-back.
- Mandatory automatic restore point + JSON backup before any apply; stop-and-explain on failure; undo restores exact originals.
- Dangerous tweaks advanced-only with warnings, never in profiles (Defender/Firewall disable, Edge/WebView2 removal with dependency check and official reinstall path).
- Antivirus-conflict detection with an explicit prompt flow (never silent disable; re-enable reminder).
- Real ETW FPS measurement (avg, 1% low, frame time) and before/after report.
- Real RAM cleaner: standby purge, working-set trim, user-chosen close/suspend, measured before/after.
- winget app catalog (~26 gaming/streaming apps), Fixes (SFC, DISM, Windows Update repair, winget repair, network reset, DNS flush, time sync, icon cache, Store reset).
- Network tools: DNS presets with measured ping, set/reset DNS, HOSTS editor with backup, ping/jitter/loss.
- Startup manager (reversible) and curated services list.
- Per-game profiles with auto-revert; Stream Session; Low-End mode; fresh-Windows wizard.
- JSON export/import + CLI (`--apply-profile`, `--apply-tweaks`, `--revert-last`, `--export-profile`, `--import-profile`, `--list-tweaks`, `--smoke-test`), backup mandatory.
- Script runner: content + SHA-256 shown first, admin-only (never TrustedInstaller), mandatory backup + full log.
- Arabic RTL / English / French UI, dark glass glowing theme, reduced-motion option.
- No data collection; crash reports local and opt-in only.
- GitHub-only distribution: Inno Setup installer + portable zip, SHA256SUMS, CI build/test/publish/smoke test.
