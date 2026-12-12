# Safety model

DZ STREAM BOOST changes real Windows settings, so safety is structural, not a checkbox:

1. **Mandatory restore point.** Before ANY apply (UI, CLI, import, per-game profile,
   script run), a Windows restore point is created via `Checkpoint-Computer`
   (System Restore is enabled on C: first if needed). Windows limits restore points
   to one per 24 hours by default; if a recent DZ point already exists, it is used
   and that fact is stated in the result message. If creation fails and no recent DZ
   point exists, the operation **stops, changes nothing, and explains why**.
   There is no skip option and no bypass flag.
2. **Mandatory backup.** Original registry values / service start modes / power scheme
   are written to a JSON backup under `%LOCALAPPDATA%\DZStreamBoost\backups`
   before any change. Undo restores the exact originals (including deleting values
   that did not exist).
3. **Verification.** After applying, state is read back from the system and compared.
   Mixed/unreadable state is reported as `Unknown`, never guessed.
4. **Dangerous tweaks** (Defender/Firewall disable, Edge/WebView2 removal, network
   reset) are visible in Advanced mode only, carry warnings, and are **never**
   included in the 6 profiles.
5. **Antivirus conflicts** are detected (access denied / Tamper Protection) and
   surfaced as an explicit prompt. The app never disables protection silently and
   reminds you to re-enable it. Tamper Protection is never bypassed — if it blocks
   a change, the app says so honestly.
6. **Edge/WebView2 removal** runs a dependency check, uses only the official
   uninstallers, and documents the official reinstall path
   (`winget install Microsoft.Edge` / `Microsoft.EdgeWebView2Runtime`).
   If Windows protects the component, nothing is force-deleted.
7. **Scripts** show full content + SHA-256 before running, run as administrator
   only (never TrustedInstaller), re-verify the hash at run time, and require the
   mandatory restore point + snapshot + full log.
8. **Explicitly rejected:** pirated activation, fake performance promises, blind
   HPET/IPv6 disabling, TrustedInstaller escalation, Shodan lookups, silent backup
   bypass, deleting provisioned packages.
9. Elevation failures are honest: if admin rights are needed and missing, nothing
   runs and the message says so.
