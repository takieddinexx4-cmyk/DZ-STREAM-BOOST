#!/usr/bin/env python3
"""Validate DZ STREAM BOOST project files: XML (csproj), JSON, YAML workflow,
solution references, and tweak catalog rules when tweaks.json is present.
Exits non-zero on any failure. No network, no writes."""
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
errors, warnings = [], []


def check(cond, msg):
    if cond:
        print(f"  ok: {msg}")
    else:
        errors.append(msg)
        print(f"  FAIL: {msg}")


print("== XML project files ==")
for csproj in sorted(ROOT.rglob("*.csproj")):
    try:
        ET.parse(csproj)
        check(True, f"{csproj.relative_to(ROOT)} is valid XML")
    except ET.ParseError as e:
        check(False, f"{csproj.relative_to(ROOT)} XML error: {e}")

print("== JSON files ==")
for jf in sorted(ROOT.rglob("*.json")):
    if any(p in jf.parts for p in ("bin", "obj")):
        continue
    try:
        json.loads(jf.read_text(encoding="utf-8-sig"))
        check(True, f"{jf.relative_to(ROOT)} is valid JSON")
    except Exception as e:
        check(False, f"{jf.relative_to(ROOT)} JSON error: {e}")

print("== YAML workflow ==")
wf = ROOT / ".github" / "workflows" / "dz-stream-boost.yml"
check(wf.exists(), "workflow file exists")
if wf.exists():
    text = wf.read_text(encoding="utf-8")
    try:
        import yaml
        data = yaml.safe_load(text)
        check(isinstance(data, dict) and "jobs" in data, "workflow parses as YAML with jobs")
    except ImportError:
        warnings.append("pyyaml not installed; YAML checked textually only")
        check("jobs:" in text and "windows-latest" in text, "workflow contains jobs/windows-latest (textual)")
    except Exception as e:
        check(False, f"workflow YAML error: {e}")
    for needle in ("windows-latest", "dotnet test", "PublishSingleFile",
                   "--smoke-test", "SHA256SUMS", "action-gh-release", "ISCC"):
        check(needle in text, f"workflow contains '{needle}'")

print("== Solution ==")
sln = ROOT / "DZStreamBoost.sln"
check(sln.exists(), "DZStreamBoost.sln exists")
if sln.exists():
    text = sln.read_text(encoding="utf-8")
    for proj in ("DZStreamBoost.Core", "DZStreamBoost.App", "DZStreamBoost.Tests"):
        check(proj in text, f"solution references {proj}")

print("== Required files ==")
for rel in ("README.md", "CHANGELOG.md", "LICENSE", "docs/SAFETY.md",
            "docs/TWEAKS.md", "docs/PRIVACY.md", "installer/DZStreamBoost.iss",
            ".gitignore"):
    check((ROOT / rel).exists(), f"{rel} exists")
lic = ROOT / "LICENSE"
if lic.exists():
    check("GNU GENERAL PUBLIC LICENSE" in lic.read_text(encoding="utf-8", errors="ignore")
          and "Version 3" in lic.read_text(encoding="utf-8", errors="ignore"),
          "LICENSE is GPL-3.0 text")
iss = ROOT / "installer" / "DZStreamBoost.iss"
if iss.exists():
    check("1.0.0-beta.2" in iss.read_text(encoding="utf-8"), "installer version is 1.0.0-beta.2")

print("== Services ==")
svc = ROOT / "src" / "DZStreamBoost.App" / "Services"
for name in ("Infrastructure", "ProcessRunner", "TweakEngine",
             "SpecialOperations", "SystemInfoService", "MeasurementService",
             "NetworkService", "AppInstallService", "FixService", "RamService",
             "StartupService", "ScriptService", "UpdateService",
             "GameProfileWatcher", "StreamSessionService", "CliHandler"):
    check((svc / f"{name}.cs").exists(), f"Services/{name}.cs exists")
engine = svc / "TweakEngine.cs"
if engine.exists():
    text = engine.read_text(encoding="utf-8")
    check("Checkpoint-Computer" in text, "engine creates restore point (mandatory)")
    check("STOPPED" in text, "engine stops honestly when restore point fails")

print("== Tweak catalog (tweaks.json, if present) ==")
catalog_files = [p for p in ROOT.rglob("tweaks.json") if "bin" not in p.parts and "obj" not in p.parts]
if not catalog_files:
    warnings.append("tweaks.json not present (catalog is code-defined in Core); catalog checks skipped")
    print("  skip: no tweaks.json found")
for cf in catalog_files:
    data = json.loads(cf.read_text(encoding="utf-8-sig"))
    tweaks = data.get("tweaks", data if isinstance(data, list) else [])
    profiles = data.get("profiles", []) if isinstance(data, dict) else []
    ids = [t.get("id") for t in tweaks]
    check(len(ids) == len(set(ids)), f"{cf.name}: tweak ids unique ({len(ids)})")
    by_id = {t.get("id"): t for t in tweaks}
    for t in tweaks:
        for field in ("id", "category", "risk"):
            if not t.get(field):
                check(False, f"tweak {t.get('id')} missing {field}")
    for p in profiles:
        for tid in p.get("tweakIds", []):
            check(tid in by_id, f"profile {p.get('id')} references existing tweak {tid}")
            if tid in by_id:
                check(by_id[tid].get("risk") not in ("Dangerous", "Advanced"),
                      f"profile {p.get('id')} contains no dangerous/advanced tweak ({tid})")

for w in warnings:
    print(f"warning: {w}")
if errors:
    print(f"\nVALIDATION FAILED: {len(errors)} error(s)")
    sys.exit(1)
print("\nVALIDATION PASSED")
