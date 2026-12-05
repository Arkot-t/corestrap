<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="Branding/logo/dark.svg">
    <img src="Branding/logo/light.svg" alt="Prismstrap logo" width="120">
  </picture>
</p>

<h1 align="center">Prismstrap</h1>

> Prismstrap is an independent community project and is not affiliated with, endorsed by, or sponsored by Roblox Corporation.
>
> *Prismstrap es un proyecto comunitario independiente y no está afiliado, respaldado ni patrocinado por Roblox Corporation.*

[![License][shield-license]][repo-license]
[![Build][shield-workflow]][repo-actions]
[![Policy check][shield-policy]][repo-policy-actions]

Prismstrap is a community-made launcher for Roblox on Windows. It downloads Roblox from Roblox's own servers, keeps the
files untouched, applies the options Roblox itself exposes, and starts the official client.

**Status: pre-release (0.1.0).** It is built on an existing open-source launcher (see [Credits](#credits)) and is being
reviewed feature by feature against its [policy](POLICY.md). Anything the policy forbids is removed, not hidden.

## What it will and will not do

Prismstrap exists to make Roblox more comfortable: appearance, convenience, and performance options that Roblox allows.

- It never interacts with Roblox's anti-cheat, and never reads or writes the memory of the Roblox process.
- It never patches, replaces, or hooks Roblox binaries, and never touches the session cookie.
- It gives no gameplay advantage, and has no multi-instance, macro, or window-manipulation features.
- It has no telemetry. No analytics endpoint exists in the code.
- Mods are limited to a closed list: cursors, sounds, fonts, skyboxes and allowlisted FastFlags. Executables, libraries,
  scripts, meshes and place files are never applied.
- Anything Roblox does not officially support is off by default, explained when enabled, and reversible in one click.

The full rules, and how a CI check enforces them, are in [POLICY.md](POLICY.md). Roblox does not officially support
third-party launchers and can change its position at any time; use Prismstrap at your own risk.

### What is in 0.1.0

- **Spanish by default**, with the other translations inherited from the original project (language can be changed in
  Settings > Appearance).
- **Engine settings limited to Roblox's allowlist.** Only the FastFlags on Roblox's
  [official allowlist](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569)
  can be set; the editor refuses anything else, and flags found in an imported or older file are removed (a copy is
  kept). Presets: MSAA, texture quality, display scaling and preferred graphics API.
- **Clean cache and logs**: removes only Prismstrap's own download cache, old logs and temporary files, after showing
  what will go.
- **Updates you can check**: "Check for updates" in Settings, and every update is verified against its published
  SHA-256 before it is installed. While the version is 0.x, pre-releases count as updates.
- **Import settings** from Bloxstrap, Corestrap or Fishstrap: a closed list of safe options and allowlisted FastFlags.
  Nothing in their folders is changed.
- **Separate loading screen theme**, apart from the menu theme.

### Known gaps in 0.1.0

- Only builds that compile and pass the unit tests are published: the Windows interface has not been tried by hand on a
  real machine by the maintainer yet, so expect rough edges. Please report them in [Issues](https://github.com/Arkot-t/prismstrap/issues).
- Releases are not code-signed (see Install).
- The old-cursor, old-sound and emoji-font presets were removed because they shipped or downloaded other people's
  files. You can still use your own cursors, sounds and fonts through the Modifications folder.

## Install

1. Download the latest `Prismstrap-vX.Y.Z.exe` from the [Releases page][repo-releases] of this repository. It is the only
   official download location.
2. You need the [.NET 6 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/6.0) (x64). Windows will offer to
   install it if it is missing.
3. Run it, choose your options, and install. Prismstrap is added to your Start Menu.

Releases are **not code-signed**, so Windows SmartScreen will probably warn on first run ("More info" → "Run anyway").
Check that the file came from this repository's Releases page before you do.

## Build from source

```
git clone --recurse-submodules https://github.com/Arkot-t/prismstrap.git
cd prismstrap
dotnet build Prismstrap.sln
```

The project targets `net6.0-windows` and uses [WPF UI](https://github.com/lepoco/wpfui) as a Git submodule. `global.json`
pins the .NET 6 SDK. Run the policy guard locally with `python3 -I Scripts/Policy/check_policy.py`.

## Contributing

Open an issue before a large change. Interface, site and logo changes follow [DESIGN.md](DESIGN.md). Pull requests must pass the **Policy check** workflow; changes to `POLICY.md` and
`Scripts/Policy/` need code-owner review. To propose a feature that needs an exception, follow section 7 of the policy.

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
