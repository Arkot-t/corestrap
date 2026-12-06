#!/usr/bin/env python3
"""
Checks the references in the XAML files that the compiler does not verify, because WPF resolves them
only when a page is opened (a wrong name then throws and the page, or the whole window, fails to load):

  1. Icon="Name"             must be a member of the WPF UI SymbolRegular enum;
  2. {x:Static resources:Strings.Name}   must be a property of the generated Strings class;
  3. every property of the Strings class must have an entry in the neutral Strings.resx.

Standard library only. Run it with:  python3 -I Scripts/Checks/check_xaml.py
It needs the wpfui submodule for the first check; without it that check is skipped and says so.
"""

import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SKIP_DIRS = {".git", "bin", "obj", "wpfui", "node_modules"}

ICON_ATTRIBUTE = re.compile(r'\bIcon="([A-Za-z][A-Za-z0-9]*)"')
STRING_REFERENCE = re.compile(r"resources:Strings\.([A-Za-z0-9_]+)")
ENUM_MEMBER = re.compile(r"^\s*([A-Za-z][A-Za-z0-9]*)\s*(?:=|,)", re.MULTILINE)
DESIGNER_PROPERTY = re.compile(r"public static string ([A-Za-z0-9_]+)\s*\{")
RESX_KEY = re.compile(r'<data name="([^"]+)"')


def rel(path):
    return os.path.relpath(path, ROOT).replace(os.sep, "/")


def read(path):
    with open(path, encoding="utf-8-sig") as handle:
        return handle.read()


def xaml_files(root):
    for directory, directories, files in os.walk(root):
        directories[:] = [d for d in directories if d not in SKIP_DIRS]
        for name in files:
            if name.endswith(".xaml"):
                yield os.path.join(directory, name)


def check(root):
    problems = []
    notes = []

    enum_path = os.path.join(root, "wpfui", "src", "Wpf.Ui", "Common", "SymbolRegular.cs")
    icons = set(ENUM_MEMBER.findall(read(enum_path))) if os.path.exists(enum_path) else None

    if icons is None:
        notes.append("wpfui submodule not found: icon names were not checked")

    designer_path = os.path.join(root, "Prismstrap", "Resources", "Strings.Designer.cs")
    resx_path = os.path.join(root, "Prismstrap", "Resources", "Strings.resx")
    properties = set(DESIGNER_PROPERTY.findall(read(designer_path)))
    resx_keys = {key.replace(".", "_") for key in RESX_KEY.findall(read(resx_path))}

    for path in xaml_files(os.path.join(root, "Prismstrap")):
        text = read(path)

        if icons is not None:
            for name in sorted(set(ICON_ATTRIBUTE.findall(text))):
                if name not in icons:
                    problems.append(f"{rel(path)}: Icon=\"{name}\" is not a SymbolRegular member")

        for name in sorted(set(STRING_REFERENCE.findall(text))):
            if name not in properties:
                problems.append(f"{rel(path)}: Strings.{name} does not exist")

    for name in sorted(properties - resx_keys):
        problems.append(f"Strings.{name} has no entry in Strings.resx")

    return problems, notes


def main():
    problems, notes = check(ROOT)

    for note in notes:
        print(f"note: {note}")

    if problems:
        print("XAML reference check FAILED:")
        for problem in problems:
            print(f"  - {problem}")
        return 1

    print("XAML reference check passed")
    return 0


if __name__ == "__main__":
    sys.exit(main())
