# Privacy

- **No data collection.** No telemetry, no analytics, no identifiers, no accounts.
- The only network requests the app itself makes are:
  - an anonymous GitHub Releases check when you press "Check for updates"
    (no identifiers sent beyond a generic User-Agent with the app version);
  - winget installs/upgrades you explicitly start;
  - ping/DNS measurements you explicitly start.
- Logs, backups, settings, and crash reports stay on your machine under
  `%LOCALAPPDATA%\DZStreamBoost`.
- **Crash reports are local files.** They are never sent automatically. Sharing is
  manual and opt-in only, after you review the exact content.
- Distribution is GitHub-only (installer + portable) with SHA256SUMS for verification.
