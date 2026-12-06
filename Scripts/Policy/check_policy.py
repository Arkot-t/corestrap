#!/usr/bin/env python3
"""
Policy guard for Prismstrap (see POLICY.md).

Fails (exit code 1) when the code base:
  1. lists a Win32 API in <project>/NativeMethods.txt that is not in
     Scripts/Policy/allowed_native_methods.txt;
  2. uses an API that is on the forbidden list (process memory, injection, hooks,
     input synthesis, other applications' windows, cookie access, ...);
  3. declares raw P/Invoke (DllImport / LibraryImport) - native calls must go through the
     reviewed CsWin32 allowlist - or COM interop outside the reviewed files.
  4. mentions names that must not appear in this product (the upstream launchers' names and Roblox's
     anti-cheat vendor), outside the few places where credit or a license requires them;
  5. writes a FastFlag by name that is not on Roblox's allowlist;
  6. contains a server name that is neither in the network inventory (Prismstrap/Models/NetworkInventory.cs,
     which the settings page shows) nor on the short list of addresses that are only shown as links.

Standard library only. Run it with:  python3 -I Scripts/Policy/check_policy.py
Prove the guard itself works:        python3 -I Scripts/Policy/check_policy.py --self-test
Scan another checkout (to evaluate code before porting it): --root /path/to/checkout
"""

import os
import re
import sys
import tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ALLOWED_FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "allowed_native_methods.txt")

# Directories never scanned (third-party code and build output).
SKIP_DIRS = {".git", "bin", "obj", "wpfui", "node_modules"}

# COM interop is allowed only in these reviewed files (paths relative to the repository root, '/' separated).
COMIMPORT_ALLOWED_SUFFIXES = ("UI/Utility/TaskbarProgress.cs",)

# The diagnosis report removes session cookies from the text it copies, so its sanitizer and the tests of it have to name the
# cookie. They never read one. The exception covers only the cookie rule, in only these two files.
COOKIE_REDACTION_FILES = ("Prismstrap/Models/Diagnostics.cs", "Prismstrap.Tests/DiagnosticsTests.cs")
COOKIE_RULE_WHY = "touches the Roblox session cookie"

# (regex, why). These match source text in *.cs files.
FORBIDDEN = [
    # --- other processes: memory, threads, injection, debugging -------------------------------
    (r"\b(WriteProcessMemory|ReadProcessMemory|VirtualAllocEx|VirtualProtectEx|VirtualQueryEx)\b",
     "reads or writes another process's memory"),
    (r"\b(CreateRemoteThread|NtCreateThreadEx|QueueUserAPC|RtlCreateUserThread|SetThreadContext|GetThreadContext)\b",
     "injects or hijacks threads in another process"),
    (r"\b(OpenProcess|OpenThread|DuplicateHandle|NtOpenProcess)\b",
     "opens a handle to another process"),
    (r"\b(SuspendThread|ResumeThread|NtSuspendProcess|NtResumeProcess|DebugActiveProcess|DebugBreakProcess)\b",
     "suspends or debugs another process"),
    (r"\b(LoadLibrary[AW]?|LoadLibraryEx[AW]?|GetProcAddress|LdrLoadDll)\b",
     "loads native code dynamically (injection primitive)"),
    (r"\b(NtQuerySystemInformation|NtQueryInformationProcess|CreateToolhelp32Snapshot|Module32First|Module32Next|MiniDumpWriteDump)\b",
     "inspects other processes' internals"),
    (r"\b(SetPriorityClass|SetProcessAffinityMask|SetProcessWorkingSetSize(Ex)?|EmptyWorkingSet|SetProcessInformation)\b",
     "changes another process's priority, affinity or memory working set"),
    (r"\.(PriorityClass|ProcessorAffinity|MinWorkingSet|MaxWorkingSet|MainModule|PriorityBoostEnabled)\b",
     "changes or inspects another process through System.Diagnostics.Process"),
    (r"\bProcess\.GetProcesses\s*\(",
     "lists every process on the machine; look processes up by name or id instead"),
    (r"\.MainWindowTitle\b",
     "reads the title of another application's window"),
    (r"ROBLOX_singletonMutex",
     "opens Roblox's singleton mutex; check for the process by name instead"),
    (r"RobloxCrashHandler",
     "touches Roblox's crash handler (a reporting component)"),
    (r"\b(ProcessModule|ProcessThread)\b",
     "enumerates modules/threads of another process"),
    # --- other applications' windows, hooks, input --------------------------------------------
    (r"\b(SetWinEventHook|SetWindowsHookEx[AW]?|UnhookWindowsHookEx|UnhookWinEvent)\b",
     "installs hooks"),
    (r"\b(SendMessage[AW]?|PostMessage[AW]?|SendNotifyMessage[AW]?|SetWindowPos|MoveWindow|SetWindowText[AW]?|GetWindowText[AW]?|"
     r"EnumWindows|EnumChildWindows|FindWindow(Ex)?[AW]?|GetWindowThreadProcessId|AttachThreadInput|SetWindowDisplayAffinity)\b",
     "manipulates or inspects windows of other applications"),
    (r"\b(SendInput|keybd_event|mouse_event|SetCursorPos|GetAsyncKeyState|GetKeyboardState|BlockInput|RegisterRawInputDevices)\b",
     "synthesises or captures input (macros, keyloggers)"),
    # --- credentials ---------------------------------------------------------------------------
    (r"ROBLOSECURITY|RobloxCookies|\.ROBLOSECURITY",
     COOKIE_RULE_WHY),
    (r"\bProtectedData\b",
     "decrypts DPAPI-protected data (cookie stores)"),
    # --- raw native interop must go through the CsWin32 allowlist ------------------------------
    (r"\[\s*(DllImport|LibraryImport)\b",
     "raw P/Invoke; use the CsWin32 allowlist instead (add it to allowed_native_methods.txt via review)"),
]

COMIMPORT = re.compile(r"\[\s*ComImport\b")

# Names we never use in code, UI, resources, docs or file names. "Roblox" is deliberately not matched
# (the lookbehind skips it): it is allowed, but only to describe compatibility.
BRAND = re.compile(r"(?i)(?<!ro)blox|corestrap|byfron")
# Coordinates of the credited upstream projects; they may appear (links and credits).
BRAND_ALLOWED_FRAGMENTS = re.compile(r"selvoxel/corestrap|pizzaboxer/bloxstrap|bloxstraplabs/bloxstrap")
# Files that legitimately contain such names: the license (copyright holder) and real people's user names.
BRAND_ALLOWED_FILES = ("LICENSE", "Prismstrap/UI/Elements/About/Pages/TranslatorsPage.xaml")
# The settings importer reads the configuration of other launchers, so it has to name them (folder names, file formats).
# Those files, and only those, may contain the launchers' names; the anti-cheat vendor's name is never allowed.
IMPORTER_FILES = ("Prismstrap/Models/SettingsImporter.cs", "Prismstrap/SettingsImportService.cs",
                  "Prismstrap.Tests/SettingsImporterTests.cs")
BRAND_VENDOR_ONLY = re.compile(r"(?i)byfron")
# The one sentence the import screen uses to tell people which launchers it understands (English and Spanish).
BRAND_ALLOWED_FRAGMENTS = re.compile(BRAND_ALLOWED_FRAGMENTS.pattern + r"|Bloxstrap, Corestrap (?:or|o) Fishstrap")
BRAND_TEXT_SUFFIXES = (".cs", ".xaml", ".resx", ".csproj", ".sln", ".md", ".yml", ".yaml", ".json", ".xml",
                       ".txt", ".html", ".css", ".svg", ".manifest", ".config", ".props")


def rel(path):
    return os.path.relpath(path, ROOT).replace(os.sep, "/")


def iter_files(root, suffix):
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
        for name in filenames:
            if name.endswith(suffix):
                yield os.path.join(dirpath, name)


def read_text(path):
    with open(path, "r", encoding="utf-8-sig", errors="replace") as handle:
        return handle.read()


def load_allowed():
    allowed = set()
    for line in read_text(ALLOWED_FILE).splitlines():
        line = line.strip()
        if line and not line.startswith("#"):
            allowed.add(line)
    return allowed


def check_native_methods(root, allowed):
    problems = []
    found_any = False
    for path in iter_files(root, "NativeMethods.txt"):
        found_any = True
        for number, line in enumerate(read_text(path).splitlines(), 1):
            entry = line.strip()
            if not entry or entry.startswith("//") or entry.startswith("#"):
                continue
            if entry not in allowed:
                problems.append(f"{rel(path)}:{number}: '{entry}' is not in Scripts/Policy/allowed_native_methods.txt")
    return problems, found_any


def strip_comments(text):
    """Blank out comments so that words in prose do not trigger the scan, keeping line numbers intact.

    String literals are kept on purpose (the cookie name lives in a string) and are skipped over, so a
    '//' inside a URL is not mistaken for a comment."""
    out = []
    i, n = 0, len(text)
    while i < n:
        ch = text[i]
        two = text[i:i + 2]
        if two == "//":
            while i < n and text[i] != "\n":
                out.append(" ")
                i += 1
        elif two == "/*":
            while i < n and text[i:i + 2] != "*/":
                out.append("\n" if text[i] == "\n" else " ")
                i += 1
            out.append("  ")
            i += 2
        elif ch == '"' or (ch in "@$" and text[i + 1:i + 2] in ('"', "@", "$") and '"' in text[i:i + 3]):
            # string literal: regular, verbatim (@"...") or interpolated ($"...")
            j = i
            verbatim = False
            while j < n and text[j] != '"':
                if text[j] == "@":
                    verbatim = True
                j += 1
            out.append(text[i:j + 1])
            i = j + 1
            while i < n:
                c = text[i]
                if verbatim:
                    if c == '"' and text[i + 1:i + 2] == '"':
                        out.append('""')
                        i += 2
                        continue
                    if c == '"':
                        break
                else:
                    if c == "\\":
                        out.append(text[i:i + 2])
                        i += 2
                        continue
                    if c == '"' or c == "\n":
                        break
                out.append(c)
                i += 1
            if i < n:
                out.append(text[i])
                i += 1
        else:
            out.append(ch)
            i += 1
    return "".join(out)


def check_sources(root):
    problems = []
    compiled = [(re.compile(rx), why) for rx, why in FORBIDDEN]
    for path in iter_files(root, ".cs"):
        clean = strip_comments(read_text(path))
        path_rel = rel(path)
        for number, line in enumerate(clean.splitlines(), 1):
            for rx, why in compiled:
                match = rx.search(line)
                if match and why == COOKIE_RULE_WHY and path_rel in COOKIE_REDACTION_FILES:
                    continue
                if match:
                    problems.append(f"{path_rel}:{number}: '{match.group(0)}' - {why}")
            if COMIMPORT.search(line) and not path_rel.endswith(COMIMPORT_ALLOWED_SUFFIXES):
                problems.append(f"{path_rel}:{number}: 'ComImport' outside the reviewed files - COM interop needs review")
    return problems


def check_branding(root):
    problems = []
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
        for name in filenames:
            path = os.path.join(dirpath, name)
            path_rel = rel(path)
            if path_rel.startswith("Scripts/Policy/") or path_rel in BRAND_ALLOWED_FILES:
                continue
            hit = BRAND.search(path_rel)
            if hit:
                problems.append(f"{path_rel}: file name contains '{hit.group(0)}' - forbidden name (see POLICY.md)")
            if not name.endswith(BRAND_TEXT_SUFFIXES) and name != "CODEOWNERS":
                continue
            for number, line in enumerate(read_text(path).splitlines(), 1):
                pattern = BRAND_VENDOR_ONLY if path_rel in IMPORTER_FILES else BRAND
                hit = pattern.search(BRAND_ALLOWED_FRAGMENTS.sub("", line))
                if hit:
                    problems.append(f"{path_rel}:{number}: '{hit.group(0)}' - forbidden name (see POLICY.md)")
    return problems


FLAG_NAME = re.compile(r'"((?:FFlag|DFFlag|SFFlag|FInt|DFInt|FString|DFString|FLog|DFLog)[A-Za-z0-9_]+)"')


def check_fast_flags(root):
    """Every FastFlag the code writes by name must be on Roblox's allowlist (Prismstrap/Models/FastFlagAllowlist.cs)."""
    problems = []
    allowlist_path = os.path.join(root, "Prismstrap", "Models", "FastFlagAllowlist.cs")
    if not os.path.isfile(allowlist_path):
        return problems
    allowed = set(FLAG_NAME.findall(read_text(allowlist_path)))
    for path in iter_files(root, ".cs"):
        path_rel = rel(path)
        if path_rel.endswith("Models/FastFlagAllowlist.cs") or "/Prismstrap.Tests/" in "/" + path_rel:
            continue
        for number, line in enumerate(strip_comments(read_text(path)).splitlines(), 1):
            for name in FLAG_NAME.findall(line):
                if name not in allowed:
                    problems.append(f"{path_rel}:{number}: FastFlag '{name}' is not on Roblox's allowlist "
                                    "(Prismstrap/Models/FastFlagAllowlist.cs) - the client would ignore it")
    return problems


HOST_LITERAL = re.compile(r"https?://([A-Za-z0-9.-]+)")
INVENTORY_HOST = re.compile(r'"([a-z0-9][a-z0-9.-]*\.[a-z]{2,})"')
NETWORK_INVENTORY = "Prismstrap/Models/NetworkInventory.cs"

# Addresses that appear in the code only as a link the person can open, or as text, and that Prismstrap never requests.
# Anything that is requested belongs in the network inventory instead. Changing this list is a privacy change: it needs review.
LINK_ONLY_HOSTS = {
    "devforum.roblox.com",    # the source of the FastFlag allowlist, shown as a reference
    "status.roblox.com",      # linked from the "Roblox is down" message
    "www.roblox.com",         # the game page that a Discord presence button opens, and a default inside Roblox's own settings file
    "support.microsoft.com",  # linked from a message about Windows
}


def check_network_hosts(root):
    """Every server name in the code must be in the network inventory, so a new connection cannot slip in unlisted."""
    problems = []
    inventory_path = os.path.join(root, *NETWORK_INVENTORY.split("/"))
    if not os.path.isfile(inventory_path):
        return problems
    known = set(INVENTORY_HOST.findall(read_text(inventory_path))) | LINK_ONLY_HOSTS
    for path in iter_files(root, ".cs"):
        path_rel = rel(path)
        if path_rel == NETWORK_INVENTORY or "/Prismstrap.Tests/" in "/" + path_rel:
            continue
        for number, line in enumerate(strip_comments(read_text(path)).splitlines(), 1):
            for host in HOST_LITERAL.findall(line):
                if host.lower().rstrip(".") not in known:
                    problems.append(f"{path_rel}:{number}: server '{host}' is not in the network inventory ({NETWORK_INVENTORY}) "
                                    "- list what it is for there, so the settings page shows it, or add it to LINK_ONLY_HOSTS if it is only a link")
    return problems


def run(root, allowed):
    problems, found_native = check_native_methods(root, allowed)
    problems += check_sources(root)
    problems += check_branding(root)
    problems += check_fast_flags(root)
    problems += check_network_hosts(root)
    return problems, found_native


def self_test():
    """Create a throw-away tree with violations and confirm the guard reports them."""
    with tempfile.TemporaryDirectory() as tmp:
        os.makedirs(os.path.join(tmp, "Proj"))
        with open(os.path.join(tmp, "Proj", "NativeMethods.txt"), "w") as handle:
            handle.write("SetForegroundWindow\nWriteProcessMemory\n")
        with open(os.path.join(tmp, "Proj", "Bad.cs"), "w") as handle:
            handle.write(
                "class Bad {\n"
                "  // OpenProcess in a comment must be ignored\n"
                "  void F(System.Diagnostics.Process p) { p.PriorityClass = 0; var c = \".ROBLOSECURITY\"; }\n"
                "  void G() { var all = Process.GetProcesses(); var m = \"ROBLOX_singletonMutex\"; var h = \"RobloxCrashHandler\"; }\n"
                "  string T(Process p) => p.MainWindowTitle;\n"
                "  [DllImport(\"kernel32\")] static extern int X();\n"
                "}\n"
            )
        os.makedirs(os.path.join(tmp, "Prismstrap", "Models"))
        with open(os.path.join(tmp, "Prismstrap", "Models", "NetworkInventory.cs"), "w") as handle:
            handle.write('class Inv { string[] H = { "listed.example.org" }; }\n')
        with open(os.path.join(tmp, "Proj", "Net.cs"), "w") as handle:
            handle.write(
                "class Net {\n"
                "  // https://commented.example.net/ is only a comment\n"
                "  string A = \"https://listed.example.org/ok\";\n"
                "  string B = \"https://tracker.example.net/collect\";\n"
                "  string C = \"https://www.roblox.com/games/1\";\n"
                "}\n"
            )
        with open(os.path.join(tmp, "Proj", "Page.xaml"), "w") as handle:
            handle.write('<TextBlock Text="Welcome to Bloxstrap" />\n<!-- credit: https://github.com/selvoxel/corestrap -->\n')
        problems, _ = run(tmp, load_allowed())
        text = "\n".join(problems)
        expected = ["'WriteProcessMemory' is not in", "'.PriorityClass'", "ROBLOSECURITY", "DllImport",
                    "Process.GetProcesses(", "ROBLOX_singletonMutex", "RobloxCrashHandler", ".MainWindowTitle",
                    "Page.xaml:1: 'Blox'", "server 'tracker.example.net' is not in the network inventory"]
        missing = [e for e in expected if e not in text]
        if (missing or "OpenProcess" in text or "Page.xaml:2" in text or "commented.example.net" in text
                or "listed.example.org" in text or "www.roblox.com" in text):
            print("SELF-TEST FAILED. Missing detections: %s. Output was:\n%s" % (missing, text))
            return 1
        print("self-test ok: %d violations detected in the sample tree, comments ignored" % len(problems))
        return 0


def main():
    if "--self-test" in sys.argv:
        return self_test()

    root = ROOT
    if "--root" in sys.argv:
        root = os.path.abspath(sys.argv[sys.argv.index("--root") + 1])

    allowed = load_allowed()
    problems, found_native = run(root, allowed)

    if not found_native:
        problems.append("No NativeMethods.txt found - the guard cannot verify the CsWin32 allowlist")

    if problems:
        print("Policy check FAILED (see POLICY.md):\n")
        for problem in problems:
            print("  - " + problem)
        print("\n%d violation(s)." % len(problems))
        return 1

    print("Policy check passed: native-method allowlist respected, no forbidden APIs found.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
