#!/usr/bin/env python3
"""Writes the winget manifest files for a Prismstrap release.

    python Scripts/Packaging/make_winget.py --version 0.1.0 --sha256-file Prismstrap-v0.1.0.exe.sha256 --out winget

The three files (version, installer, default locale) are written to
<out>/manifests/a/Arkot-t/Prismstrap/<version>/ in the layout of the winget-pkgs repository.

This only writes files. Submitting them to winget-pkgs is a manual step done by the maintainer (see docs in POLICY.md,
section 9). The manifest is experimental: it has been checked against the published schema's required fields by the
tests, not installed through winget on a real machine.

Everything that goes into a file is validated first, so a mistyped version or a malformed checksum stops the script
instead of producing a manifest that points to the wrong file.
"""

import argparse
import re
import sys
from pathlib import Path

PACKAGE_ID = "Arkot-t.Prismstrap"
PUBLISHER = "Arkot-t"
REPOSITORY = "https://github.com/Arkot-t/prismstrap"
SITE = "https://arkot-t.github.io/prismstrap/"
MANIFEST_VERSION = "1.6.0"
LOCALE = "en-US"

# fullmatch, not match with ^$: "$" would let a trailing newline through into the YAML
VERSION_RE = re.compile(r"\d+\.\d+\.\d+")
SHA256_RE = re.compile(r"[0-9A-Fa-f]{64}")

# the application's own switches (see LaunchSettings.cs): -quiet installs without any window and exits
SILENT_SWITCH = "-quiet"

# the registry key the installer writes under HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall (App.UninstallKey)
PRODUCT_CODE = "Prismstrap"

# the program is framework-dependent: it needs the .NET 6 Desktop Runtime, which winget can install
DOTNET_DEPENDENCY = "Microsoft.DotNet.DesktopRuntime.6"


class ManifestError(ValueError):
    pass


def installer_url(version: str) -> str:
    return f"{REPOSITORY}/releases/download/v{version}/Prismstrap-v{version}.exe"


def validate(version: str, sha256: str) -> tuple[str, str]:
    if not isinstance(version, str) or not VERSION_RE.fullmatch(version):
        raise ManifestError(f"version must look like 1.2.3, got {version!r}")
    if not isinstance(sha256, str) or not SHA256_RE.fullmatch(sha256):
        raise ManifestError("sha256 must be 64 hexadecimal characters")
    return version, sha256.upper()


def read_sha256_file(path: Path, version: str) -> str:
    """Reads 'hash  Prismstrap-vX.Y.Z.exe', the format the release workflow writes, and checks the name matches."""
    text = path.read_text(encoding="ascii").strip()
    parts = text.split()
    if len(parts) != 2:
        raise ManifestError(f"{path.name}: expected '<sha256>  <file name>'")
    digest, name = parts
    expected = f"Prismstrap-v{version}.exe"
    if name.lstrip("*") != expected:
        raise ManifestError(f"{path.name}: the checksum is for {name!r}, not {expected!r}")
    return digest


def version_manifest(version: str) -> str:
    return (
        f"# yaml-language-server: $schema=https://aka.ms/winget-manifest.version.{MANIFEST_VERSION}.schema.json\n"
        f"PackageIdentifier: {PACKAGE_ID}\n"
        f"PackageVersion: {version}\n"
        f"DefaultLocale: {LOCALE}\n"
        f"ManifestType: version\n"
        f"ManifestVersion: {MANIFEST_VERSION}\n"
    )


def installer_manifest(version: str, sha256: str) -> str:
    return (
        f"# yaml-language-server: $schema=https://aka.ms/winget-manifest.installer.{MANIFEST_VERSION}.schema.json\n"
        f"PackageIdentifier: {PACKAGE_ID}\n"
        f"PackageVersion: {version}\n"
        f"MinimumOSVersion: 10.0.17763.0\n"
        f"InstallerType: exe\n"
        f"Scope: user\n"
        f"InstallModes:\n"
        f"- silent\n"
        f"- silentWithProgress\n"
        f"InstallerSwitches:\n"
        f"  Silent: {SILENT_SWITCH}\n"
        f"  SilentWithProgress: {SILENT_SWITCH}\n"
        f"UpgradeBehavior: install\n"
        f"Dependencies:\n"
        f"  PackageDependencies:\n"
        f"  - PackageIdentifier: {DOTNET_DEPENDENCY}\n"
        f"ProductCode: {PRODUCT_CODE}\n"
        f"Installers:\n"
        f"- Architecture: x64\n"
        f"  InstallerUrl: {installer_url(version)}\n"
        f"  InstallerSha256: {sha256}\n"
        f"  AppsAndFeaturesEntries:\n"
        f"  - DisplayName: Prismstrap\n"
        f"    Publisher: {PUBLISHER}\n"
        f"    ProductCode: {PRODUCT_CODE}\n"
        f"ManifestType: installer\n"
        f"ManifestVersion: {MANIFEST_VERSION}\n"
    )


def locale_manifest(version: str) -> str:
    return (
        f"# yaml-language-server: $schema=https://aka.ms/winget-manifest.defaultLocale.{MANIFEST_VERSION}.schema.json\n"
        f"PackageIdentifier: {PACKAGE_ID}\n"
        f"PackageVersion: {version}\n"
        f"PackageLocale: {LOCALE}\n"
        f"Publisher: {PUBLISHER}\n"
        f"PublisherUrl: https://github.com/{PUBLISHER}\n"
        f"PublisherSupportUrl: {REPOSITORY}/issues\n"
        f"PackageName: Prismstrap\n"
        f"PackageUrl: {SITE}\n"
        f"License: MIT\n"
        f"LicenseUrl: {REPOSITORY}/blob/main/LICENSE\n"
        f"Copyright: Copyright (c) 2022 pizzaboxer; modifications Copyright (c) 2026 {PUBLISHER}\n"
        f"ShortDescription: An independent community launcher for Roblox on Windows.\n"
        f"Description: >-\n"
        f"  Prismstrap downloads Roblox from Roblox's own servers, keeps the files untouched, applies the options Roblox\n"
        f"  itself exposes (allowlisted FastFlags, cursors, sounds, fonts and skyboxes) and starts the official client.\n"
        f"  It never touches anti-cheat and gives no gameplay advantage. Prismstrap is an independent community project\n"
        f"  and is not affiliated with, endorsed by, or sponsored by Roblox Corporation.\n"
        f"Moniker: prismstrap\n"
        f"Tags:\n"
        f"- launcher\n"
        f"- bootstrapper\n"
        f"- community\n"
        f"ReleaseNotesUrl: {REPOSITORY}/releases/tag/v{version}\n"
        f"ManifestType: defaultLocale\n"
        f"ManifestVersion: {MANIFEST_VERSION}\n"
    )


def write_manifests(version: str, sha256: str, out: Path) -> list[Path]:
    version, sha256 = validate(version, sha256)
    folder = out / "manifests" / "a" / "Arkot-t" / "Prismstrap" / version
    folder.mkdir(parents=True, exist_ok=True)

    files = {
        f"{PACKAGE_ID}.yaml": version_manifest(version),
        f"{PACKAGE_ID}.installer.yaml": installer_manifest(version, sha256),
        f"{PACKAGE_ID}.locale.{LOCALE}.yaml": locale_manifest(version),
    }

    written = []
    for name, content in files.items():
        path = folder / name
        path.write_text(content, encoding="utf-8", newline="\n")
        written.append(path)
    return written


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--version", required=True, help="the release version without the leading v, e.g. 0.1.0")
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--sha256", help="SHA-256 of Prismstrap-vX.Y.Z.exe")
    group.add_argument("--sha256-file", type=Path, help="the .sha256 file published next to the release asset")
    parser.add_argument("--out", type=Path, required=True, help="folder to write the manifests to")
    args = parser.parse_args(argv)

    try:
        digest = args.sha256 if args.sha256 else read_sha256_file(args.sha256_file, args.version)
        written = write_manifests(args.version, digest, args.out)
    except (ManifestError, OSError) as error:
        print(f"error: {error}", file=sys.stderr)
        return 1

    for path in written:
        print(path)
    return 0


if __name__ == "__main__":
    sys.exit(main())
