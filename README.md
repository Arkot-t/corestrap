<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="Branding/logo/dark.svg">
    <img src="Branding/logo/light.svg" alt="Prismstrap logo" width="120">
  </picture>
</p>

<h1 align="center">Prismstrap</h1>

<p align="center"><a href="README.md">English</a> · <a href="README.es.md">Español</a></p>

> Prismstrap is an independent community project and is not affiliated with, endorsed by, or sponsored by Roblox Corporation.
>
> *Prismstrap es un proyecto comunitario independiente y no está afiliado, respaldado ni patrocinado por Roblox Corporation.*

[![License][shield-license]][repo-license]
[![Build][shield-workflow]][repo-actions]
[![Policy check][shield-policy]][repo-policy-actions]

Prismstrap is a community-made launcher for Roblox on Windows. It downloads Roblox from Roblox's own servers, keeps the
files untouched, applies the options Roblox itself exposes, and starts the official client.

**Status: pre-release (0.1.0).** It is built on an existing open-source launcher (see [Credits](#credits)) and is reviewed
feature by feature against its [policy](POLICY.md). Anything the policy forbids is removed, not hidden.

## What sets it apart

Most of the base (activity tracking, Discord presence, game history, themes) comes from the project it was forked from.
What Prismstrap adds is about **safety, diagnosis and sharing**:

- **A closed list for everything that touches the game.** Engine settings are limited to Roblox's official FastFlag
  allowlist, and mods to cursors, sounds, fonts and skyboxes. Nothing else is ever applied, and a CI check fails if the
  code tries.
- **A diagnosis page for when it does not work.** One page checks Windows, disk space, WebView2, the graphics adapter and
  your connection to Roblox, and copies a report with your name, e-mail, IP addresses and cookies already removed.
- **You can see every connection.** *Network and privacy* lists each server Prismstrap talks to and why. The list is in the
  code, and the build fails if a connection is added without being listed.
- **Profiles that follow the game.** Save sets of engine settings ("Quality", "Performance", "Laptop") and tie one to a
  game: it is applied when you launch that game.
- **Customization packs.** Import a `.zip` of cursors, sounds, fonts or skyboxes, see what is in it, and remove it again
  in one click. Files you changed yourself are never overwritten or deleted.
- **Invite links that work in a browser.** From the tray icon you can copy a link to your server that opens in any
  browser and then offers to open it in Roblox. The page runs no network code and never opens anything by itself.
- **Accessibility.** Reduced motion, interface size (100 to 150 %) and high-contrast support.
- **Downloads you can check.** Every update is verified against its SHA-256, and each release carries a signed build
  provenance attestation (see [Install](#install)).

### Everything in 0.1.0

- **Spanish by default**, with the other translations of the original project (change it in Settings > Appearance).
- **Engine settings limited to Roblox's allowlist.** The editor refuses anything else, and flags found in an imported or
  older file are removed (a copy is kept). Presets: MSAA, texture quality, display scaling and preferred graphics API.
- **Profiles** (Settings > Profiles): save, apply, delete, export and import; assign place numbers so a profile applies when
  that game launches. Imports keep only allowlisted flags and never bring in game assignments.
- **Diagnosis** (Settings > Diagnosis): offline checks on open, optional connection test, copyable sanitized report, and a
  one-click "reinstall Roblox".
- **Network and privacy** (Settings > Network and privacy).
- **Customization packs** (Settings > Mods).
- **Web invite links** (tray menu while in a public game).
- **Accessibility** (Settings > Appearance).
- **Session summary** (Settings > Integrations, off by default): a local note with how long you played when you leave a game.
- **Clean cache and logs**: removes only Prismstrap's own download cache, old logs and temporary files, after showing
  what will go.
- **Updates you can check**: "Check for updates" in Settings; pre-releases count while the version is 0.x.
- **Import settings** from Bloxstrap, Corestrap or Fishstrap: a closed list of safe options and allowlisted FastFlags.
  Nothing in their folders is changed.
- **Separate loading screen theme**, apart from the menu theme.

### Known gaps in 0.1.0

- It has had little testing on real Windows machines: it compiles, passes its unit tests and its interface checks, but
  rough edges are likely. Please report them in [Issues](https://github.com/Arkot-t/prismstrap/issues).
- Reduced motion turns off page transitions; the controls' own small animations are not covered yet. High-contrast
  support has not been verified visually on real hardware. The interface size applies to windows opened afterwards.
- Releases are not code-signed (see Install). The winget manifest is generated but not published, and experimental.
- The old-cursor, old-sound and emoji-font presets were removed because they shipped or downloaded other people's
  files. You can still use your own cursors, sounds and fonts through packs or the mods folder.

## What it will and will not do

Prismstrap exists to make Roblox more comfortable: appearance, convenience, and performance options that Roblox allows.

- It never interacts with Roblox's anti-cheat, and never reads or writes the memory of the Roblox process.
- It never patches, replaces, or hooks Roblox binaries, and never touches the session cookie.
- It gives no gameplay advantage, and has no multi-instance, macro, RAM-trimming or window-manipulation features.
- It has no telemetry. No analytics endpoint exists in the code.
- Mods are limited to a closed list: cursors, sounds, fonts, skyboxes and allowlisted FastFlags. Executables, libraries,
  scripts, meshes and place files are never applied.
- Anything Roblox does not officially support is off by default, explained when enabled, and reversible in one click.

The full rules, how a CI check enforces them, and the list of features other launchers have that we chose not to add
(with the reason) are in [POLICY.md](POLICY.md). Roblox does not officially support third-party launchers and can change
its position at any time; use Prismstrap at your own risk.

## Install

1. Download the latest `Prismstrap-vX.Y.Z.exe` from the [Releases page][repo-releases] of this repository. It is the only
   official download location.
2. You need the [.NET 6 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/6.0) (x64). Windows will offer to
   install it if it is missing.
3. Run it, choose your options, and install. Prismstrap is added to your Start Menu.

Releases are **not code-signed**, so Windows SmartScreen will probably warn on first run ("More info" → "Run anyway").
To check that a file is the one this repository built:

- Compare its SHA-256 with the one in the release notes (or the `.sha256` file next to it):
  `Get-FileHash .\Prismstrap-vX.Y.Z.exe -Algorithm SHA256` in PowerShell.
- If you have the [GitHub CLI](https://cli.github.com/): `gh attestation verify Prismstrap-vX.Y.Z.exe --repo Arkot-t/prismstrap`
  checks the signed build provenance, which says which workflow and commit produced that exact file. It does not say the
  program is safe; read the source and the policy for that.

## A quick tour

| Where | What |
|---|---|
| Settings > Engine Settings | Allowlisted engine settings and presets. |
| Settings > Profiles | Named sets of those settings; assign one to a game. |
| Settings > Mods | Open the mods folder, import or remove customization packs, pick a custom font. |
| Settings > Integrations | Activity tracking, Discord presence, server location (off by default), session summary (off by default). |
| Settings > Appearance | Theme, language, reduced motion, interface size. |
| Settings > Network and privacy | Every server Prismstrap connects to, and why. |
| Settings > Diagnosis | Checks, connection test, copyable report. |
| Tray icon, while in a public game | Copy a web invite link, server details, close Roblox. |

## Build from source

```
git clone --recurse-submodules https://github.com/Arkot-t/prismstrap.git
cd prismstrap
dotnet build Prismstrap.sln
dotnet test Prismstrap.Tests/Prismstrap.Tests.csproj
```

The project targets `net6.0-windows` and uses [WPF UI](https://github.com/lepoco/wpfui) as a Git submodule. `global.json`
pins the .NET 6 SDK. The unit tests compile only the parts that have no WPF dependency, so they also run on Linux.

Checks that run in CI and can be run locally:

```
python3 -I Scripts/Policy/check_policy.py            # forbidden APIs, brand names, FastFlag and network allowlists
python3 -I Scripts/Policy/check_policy.py --self-test # proves the guard detects violations
python3 -I Scripts/Checks/check_xaml.py              # every icon and text a window names exists
node Scripts/Checks/join.test.js                     # the invite page
python3 -I Scripts/Packaging/test_make_winget.py     # the winget manifest generator
```

## Contributing

Open an issue before a large change. Interface, site and logo changes follow [DESIGN.md](DESIGN.md). Pull requests must
pass the **Policy check** workflow; changes to `POLICY.md` and `Scripts/Policy/` need code-owner review. To propose a
feature that needs an exception, follow section 7 of the policy.

## Credits

Prismstrap is a fork of [selvoxel/corestrap](https://github.com/selvoxel/corestrap), the continuation of an open-source
Roblox launcher created by **pizzaboxer** and its contributors. Their work is used under the MIT license, and the
original copyright notice is kept in [LICENSE](LICENSE). Translations in `Prismstrap/Resources` were written by that
project's community translators, who are credited in the app's *About → Translators* page.

Interface and site conventions in [DESIGN.md](DESIGN.md) draw on the public design guidance in
[emilkowalski/skills](https://github.com/emilkowalski/skills) (MIT, © 2026 Emil Kowalski).

Libraries: WPF UI, Markdig, AvalonEdit, SharpZipLib, DiscordRPC, ShellLink, XamlAnimatedGif, and others; see the app's
*About → Licenses* page.

## License

MIT. Copyright (c) 2022 pizzaboxer; (c) 2026 Arkot-t. Roblox and its logos are trademarks of Roblox Corporation; the name
is used here only to describe compatibility.

[shield-license]: https://img.shields.io/github/license/Arkot-t/prismstrap
[shield-workflow]: https://img.shields.io/github/actions/workflow/status/Arkot-t/prismstrap/ci-release.yml?branch=main&label=build
[shield-policy]: https://img.shields.io/github/actions/workflow/status/Arkot-t/prismstrap/policy-check.yml?branch=main&label=policy

[repo-license]: https://github.com/Arkot-t/prismstrap/blob/main/LICENSE
[repo-actions]: https://github.com/Arkot-t/prismstrap/actions/workflows/ci-release.yml
[repo-policy-actions]: https://github.com/Arkot-t/prismstrap/actions/workflows/policy-check.yml
[repo-releases]: https://github.com/Arkot-t/prismstrap/releases
