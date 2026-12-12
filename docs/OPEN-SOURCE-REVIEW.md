# Open-source reference review

This review records what was present in the supplied source archives. It does not claim that code has been copied or that every upstream feature has been independently tested.

## Supplied references

- **Win11Debloat**: PowerShell-based, no-install Windows customization tool. Its README describes optional-app removal, privacy and interface customization, command-line use, import/export, and Windows Audit mode. The supplied archive includes an MIT license.
- **Chris Titus Tech WinUtil**: PowerShell utility organized around installs, tweaks/debloat, configuration/troubleshooting, and Windows Update configuration. Its README documents Standard, Minimal, and Advanced presets. The supplied archive includes an MIT license.
- **WinScript**: Desktop application with Debloat, Privacy, Performance, App Installer, and Unattended Setup sections. The supplied archive is GPL-3.0.
- **WinUtil duplicate**: `winutil-main.zip` and `winutil-main(2).zip` have the same SHA-256 and represent duplicate source snapshots.

## Integration policy

1. Reuse the organizational ideas and user-facing workflows, not opaque tweak bundles.
2. Reimplement each adopted operation in DZ STREAM BOOST's typed catalog and service layer.
3. Keep operation metadata explicit: risk, supported Windows build, required elevation, reboot requirement, and exact rollback behavior.
4. Keep Defender, Firewall, Edge/WebView2 removal, and security-sensitive service changes out of ordinary gaming presets.
5. Preserve upstream notices and license obligations before copying or adapting any source file. MIT-derived portions require their copyright and license notice. GPL-3.0-derived portions must remain GPL-compatible and include corresponding source/license obligations.

## DZ STREAM BOOST baseline found in the supplied archive

- WPF application targeting `net8.0-windows`; shared core targets `net8.0`.
- 73 tweak definitions and 6 profiles in the embedded JSON catalog.
- 30 Safe, 30 Moderate, 5 Advanced, and 8 Dangerous tweak definitions.
- Arabic, English, and French resource dictionaries.
- Local backup/log storage under `%LOCALAPPDATA%\DZStreamBoost`.
- Existing CI publishes a self-contained single-file Windows executable and a portable ZIP. The updated workflow additionally packages x86 and ARM64 portable builds.

## Known verification limits

The current execution environment does not contain the .NET SDK or a Windows runtime. Python catalog validation can run here, but WPF compilation, Windows API behavior, UAC, restore points, ETW measurements, and real device compatibility must be verified on Windows CI and physical Windows 10/11 test machines.
