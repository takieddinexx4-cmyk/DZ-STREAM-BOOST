# Tweak catalog

The catalog lives in `DZStreamBoost.Core` (`Catalog.Tweaks`, `Catalog.Profiles`).
Every tweak definition carries:

- `Id`, `Category` (Gaming, StreamingNetwork, StartupServices, Privacy, Debloat,
  Cleanup, Visual, AudioInput, UpdatesSecurity), `Risk`
  (Safe, Moderate, Advanced, Dangerous);
- localized title/description (Arabic, English, French);
- supported Windows build range, admin/reboot requirements;
- one or more operations: `Registry`, `Service`, `PowerScheme`, or `Special`.

Rules enforced across catalog + engine:

- **Profiles** (Gaming, Streaming, Gaming + Streaming, Daily, Privacy, Lite) contain
  only Safe/Moderate tweaks. Dangerous tweaks are advanced-only, visible with a
  warning, and never part of any profile.
- State is always read from the real system (registry value, service start mode via
  the service registry key, active power scheme via `powercfg`, special-handler
  checks). Unreadable state is `Unknown`.
- Applying always goes through the mandatory restore point + backup flow
  (see [SAFETY.md](SAFETY.md)); reverting uses the definition's reverted values.
  Undo restores captured originals for Registry/Service/PowerScheme operations;
  `Special` handlers may only offer a best-effort reverse action and must disclose
  limitations (e.g. Store apps are not automatically reinstalled).
- Special operations: `remove-edge`, `remove-webview2` (dependency check, official
  uninstallers, documented winget reinstall), `disable-defender` (policy-based,
  honest Tamper Protection failure), `disable-firewall` (`netsh advfirewall`),
  `debloat-*` app groups (current-user `Remove-AppxPackage` only),
  `onedrive-disable`, `realtek-delay`.
- Wider privacy, audio/input, cleanup, visual, and updates/security categories follow
  the same model. No blind HPET/IPv6 changes, no fake promises: where an effect is
  uncertain, the description says so.
