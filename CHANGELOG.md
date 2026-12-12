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
