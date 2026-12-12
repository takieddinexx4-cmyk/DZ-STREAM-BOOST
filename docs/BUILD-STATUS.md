# Build and compatibility status — 1.0.0-beta.2

## Checks completed in the editing environment

- `scripts/validate.py`: PASS (tweak IDs, profile references, risk-level restrictions, catalog checks).
- JSON parse for `tweaks.json`: PASS.
- XML well-formedness for WPF XAML dictionaries, main window, and application manifest: PASS.
- GitHub Actions workflow YAML parse: PASS.
- Windows icon and embedded base64 icon payload: generated from the same icon asset.

## Checks not completed here

This environment has no `dotnet` SDK, MSBuild, or Windows runtime. Therefore these are **not yet verified**:

- `dotnet restore`, `dotnet build`, and `dotnet test`;
- WPF XAML compilation and actual UI rendering;
- self-contained single-file publishing for win-x64, win-x86, and win-arm64;
- Inno Setup installer generation and portable ZIP launch;
- UAC, System Restore, registry/service changes, ETW/FPS sampling, and rollback on physical Windows machines.

The updated GitHub Actions workflow is configured to perform the Windows build, tests, launch smoke test, and architecture-specific portable packaging. A successful CI run is required before describing beta.2 as a tested release.

## Windows support boundary

The app targets .NET 8 WPF. The documented baseline is Windows 10 version 1607 (Build 14393) or later and Windows 11 releases supported by .NET 8. This does not mean every Windows 10 release from 1507 onward is supported. Individual tweaks also have their own build and feature constraints; a package that launches successfully does not prove every tweak is valid on every machine.
