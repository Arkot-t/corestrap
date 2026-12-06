"""Tests for make_winget.py. Run with: python3 -I Scripts/Packaging/test_make_winget.py"""

import re
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import make_winget as mw  # noqa: E402

HASH = "ab" * 32
REPO_ROOT = Path(__file__).resolve().parents[2]


def parse_flat(text: str) -> dict:
    """The top-level 'Key: value' lines of a manifest (enough to check required fields without a YAML library)."""
    result = {}
    for line in text.splitlines():
        match = re.match(r"^([A-Za-z]+): (.*)$", line)
        if match:
            result[match.group(1)] = match.group(2)
    return result


class ManifestTests(unittest.TestCase):
    def test_files_are_written_in_the_winget_pkgs_layout(self):
        with tempfile.TemporaryDirectory() as tmp:
            written = mw.write_manifests("0.1.0", HASH, Path(tmp))
            names = sorted(p.name for p in written)
            self.assertEqual(names, [
                "Arkot-t.Prismstrap.installer.yaml",
                "Arkot-t.Prismstrap.locale.en-US.yaml",
                "Arkot-t.Prismstrap.yaml",
            ])
            for path in written:
                self.assertEqual(path.parent, Path(tmp) / "manifests" / "a" / "Arkot-t" / "Prismstrap" / "0.1.0")
                self.assertTrue(path.read_text(encoding="utf-8").endswith("\n"))
                self.assertNotIn("\r", path.read_text(encoding="utf-8"))

    def test_every_manifest_names_the_same_package_and_version(self):
        for text in (mw.version_manifest("1.2.3"), mw.installer_manifest("1.2.3", HASH.upper()), mw.locale_manifest("1.2.3")):
            flat = parse_flat(text)
            self.assertEqual(flat["PackageIdentifier"], "Arkot-t.Prismstrap")
            self.assertEqual(flat["PackageVersion"], "1.2.3")
            self.assertEqual(flat["ManifestVersion"], mw.MANIFEST_VERSION)

    def test_manifest_types(self):
        self.assertEqual(parse_flat(mw.version_manifest("1.2.3"))["ManifestType"], "version")
        self.assertEqual(parse_flat(mw.installer_manifest("1.2.3", HASH.upper()))["ManifestType"], "installer")
        self.assertEqual(parse_flat(mw.locale_manifest("1.2.3"))["ManifestType"], "defaultLocale")

    def test_installer_points_to_the_release_asset_with_its_checksum(self):
        text = mw.installer_manifest("0.1.0", HASH.upper())
        self.assertIn("InstallerUrl: https://github.com/Arkot-t/prismstrap/releases/download/v0.1.0/Prismstrap-v0.1.0.exe", text)
        self.assertIn(f"InstallerSha256: {HASH.upper()}", text)
        self.assertIn("Architecture: x64", text)

    def test_installer_is_silent_and_per_user(self):
        text = mw.installer_manifest("0.1.0", HASH.upper())
        flat = parse_flat(text)
        self.assertEqual(flat["InstallerType"], "exe")
        self.assertEqual(flat["Scope"], "user")
        self.assertIn("Silent: -quiet", text)
        self.assertIn("SilentWithProgress: -quiet", text)

    def test_installer_requires_the_runtime(self):
        self.assertIn("PackageIdentifier: Microsoft.DotNet.DesktopRuntime.6", mw.installer_manifest("0.1.0", HASH.upper()))

    def test_product_code_is_the_key_the_application_writes(self):
        # Installer.cs writes HKCU\...\Uninstall\<App.UninstallKey>; winget finds the installed package by this name
        app = (REPO_ROOT / "Prismstrap" / "App.xaml.cs").read_text(encoding="utf-8-sig")
        key = re.search(r'UninstallKey\s*=\s*\$?@?"[^"]*\\Uninstall\\([^"]+)"', app)
        self.assertIsNotNone(key, "App.UninstallKey not found")
        self.assertEqual(key.group(1), mw.PRODUCT_CODE)
        self.assertIn(f"ProductCode: {mw.PRODUCT_CODE}", mw.installer_manifest("0.1.0", HASH.upper()))

    def test_silent_switch_is_a_flag_the_application_has(self):
        settings = (REPO_ROOT / "Prismstrap" / "LaunchSettings.cs").read_text(encoding="utf-8-sig")
        self.assertIn(f'new("{mw.SILENT_SWITCH.lstrip("-")}")', settings)

    def test_locale_carries_the_disclaimer_and_the_license(self):
        text = mw.locale_manifest("0.1.0")
        flat = parse_flat(text)
        self.assertEqual(flat["License"], "MIT")
        self.assertIn("is not affiliated with, endorsed by, or sponsored by Roblox Corporation", text)
        self.assertEqual(flat["Publisher"], "Arkot-t")
        self.assertIn("pizzaboxer", flat["Copyright"])  # the original author's notice is kept

    def test_locale_does_not_put_the_trademark_in_the_name(self):
        flat = parse_flat(mw.locale_manifest("0.1.0"))
        self.assertNotIn("roblox", flat["PackageName"].lower())
        self.assertNotIn("roblox", flat["Moniker"].lower())
        self.assertNotIn("blox", flat["PackageIdentifier"].lower())

    def test_hash_is_written_in_upper_case(self):
        with tempfile.TemporaryDirectory() as tmp:
            written = mw.write_manifests("0.1.0", HASH.lower(), Path(tmp))
            installer = next(p for p in written if p.name.endswith(".installer.yaml")).read_text(encoding="utf-8")
            self.assertIn(f"InstallerSha256: {HASH.upper()}", installer)


class ValidationTests(unittest.TestCase):
    def test_rejects_bad_versions(self):
        for bad in ["", "1", "1.2", "1.2.3.4", "v1.2.3", "1.2.3-beta", "1.2.x", " 1.2.3", "1.2.3\n", "../1.2.3", None]:
            with self.subTest(bad=bad), self.assertRaises(mw.ManifestError):
                mw.validate(bad, HASH)

    def test_rejects_bad_hashes(self):
        for bad in ["", "abc", "z" * 64, "a" * 63, "a" * 65, " " + "a" * 63, "a" * 64 + "\n", None]:
            with self.subTest(bad=bad), self.assertRaises(mw.ManifestError):
                mw.validate("1.2.3", bad)

    def test_nothing_is_written_when_the_input_is_bad(self):
        with tempfile.TemporaryDirectory() as tmp:
            with self.assertRaises(mw.ManifestError):
                mw.write_manifests("1.2", HASH, Path(tmp))
            self.assertEqual(list(Path(tmp).iterdir()), [])


class ChecksumFileTests(unittest.TestCase):
    def write(self, tmp, text):
        path = Path(tmp) / "Prismstrap-v0.1.0.exe.sha256"
        path.write_text(text, encoding="ascii")
        return path

    def test_reads_the_format_the_release_workflow_writes(self):
        with tempfile.TemporaryDirectory() as tmp:
            self.assertEqual(mw.read_sha256_file(self.write(tmp, f"{HASH}  Prismstrap-v0.1.0.exe\n"), "0.1.0"), HASH)

    def test_accepts_the_binary_mode_marker(self):
        with tempfile.TemporaryDirectory() as tmp:
            self.assertEqual(mw.read_sha256_file(self.write(tmp, f"{HASH} *Prismstrap-v0.1.0.exe"), "0.1.0"), HASH)

    def test_refuses_a_checksum_for_another_file_or_version(self):
        with tempfile.TemporaryDirectory() as tmp:
            for text in (f"{HASH}  Prismstrap-v0.2.0.exe", f"{HASH}  other.exe", HASH, f"{HASH}  a  b"):
                with self.subTest(text=text), self.assertRaises(mw.ManifestError):
                    mw.read_sha256_file(self.write(tmp, text), "0.1.0")


class CommandLineTests(unittest.TestCase):
    def test_writes_with_a_checksum_file(self):
        with tempfile.TemporaryDirectory() as tmp:
            checksum = Path(tmp) / "c.sha256"
            checksum.write_text(f"{HASH}  Prismstrap-v0.1.0.exe\n", encoding="ascii")
            out = Path(tmp) / "out"
            self.assertEqual(mw.main(["--version", "0.1.0", "--sha256-file", str(checksum), "--out", str(out)]), 0)
            self.assertEqual(len(list(out.rglob("*.yaml"))), 3)

    def test_reports_errors_without_writing(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / "out"
            self.assertEqual(mw.main(["--version", "nope", "--sha256", HASH, "--out", str(out)]), 1)
            self.assertFalse(out.exists())


if __name__ == "__main__":
    unittest.main(verbosity=1)
