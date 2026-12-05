# Prismstrap policy

Prismstrap is an independent, community-made launcher for Roblox on Windows. This document is the project's
rulebook: what it does, what it will never do, and how that is enforced. It applies to every commit and pull request.

> Prismstrap is an independent community project and is not affiliated with, endorsed by, or sponsored by Roblox Corporation.
>
> *Prismstrap es un proyecto comunitario independiente y no está afiliado, respaldado ni patrocinado por Roblox Corporation.*

## 1. Principles

1. **A launcher, not a modified client.** We download Roblox's own files from Roblox's own servers, keep them intact,
   configure options Roblox itself exposes, and start the official client.
2. **We never interact with Roblox's anti-cheat.** We do not read it, evade it, disable it, or depend on how it behaves.
   The way to stay out of its way is to never touch what it protects.
3. **No gameplay advantage.** Features exist for comfort, performance, appearance and convenience, never to give an edge
   in an experience.
4. **No surprises.** Risky or unsupported options are off by default, explained when enabled, and reversible in one
   click. No telemetry by default.
5. **Honest about risk.** Roblox does not officially support third-party launchers and can change its position at any
   time. We say so.

## 2. What Roblox has said

These are Roblox's statements, not ours. Read the originals; we do not speak for Roblox.

- **Modified clients** ([DevForum, 6 May 2025](https://devforum.roblox.com/t/an-update-on-automated-action-against-modified-clients/3640609)).
  Roblox defines "modified clients" as custom versions of the Roblox application binary downloaded from third-party
  websites, or running instances of the official version modified by external tools at runtime, and says it may act on
  accounts using them, up to termination. Its FAQ says launchers that do not modify the client binary should not be
  affected, while stating that it does not officially support third-party software and cannot guarantee compatibility.
- **FastFlag allowlist** ([DevForum, 29 Sep 2025](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569)).
  Only flags on Roblox's allowlist are recognised by the client when set locally; any other flag is ignored, with no
  further action taken for trying. The list can change at any time. Roblox Studio is not restricted.
  Prismstrap keeps a snapshot of that list in `Prismstrap/Models/FastFlagAllowlist.cs` (taken 2025-09-29, 18 flags). The
  settings code refuses to write any other flag, removes them from an imported or older configuration (keeping a copy of
  the original file), and the policy guard fails the build if the code names a flag that is not in the snapshot. When
  Roblox publishes a change, update the snapshot and its date in the same pull request.

## 3. Zones

| Zone | What it covers |
|---|---|
| **Green: allowed** | Downloading Roblox from its official endpoints with checksum verification. Starting the official client through its command line and `roblox://` / `roblox-player:` links. Reading the client's own log files, read-only, for rich presence, game history and server hints. Editing Roblox's user-facing settings files with values the in-game settings could set. FastFlags that are on Roblox's **current** allowlist. Our own UI: themes, loading screens, icons. Shortcuts and the tray icon. Public Roblox web APIs, without credentials and within rate limits. Cleaning caches and logs the user confirms. Process handling as described in section 5. |
| **Gray: allowed with rules** | The deployment channel (following the one Roblox names, or a future switch), and content-file mods. Rules in section 4. |
| **Red: never** | Patching, replacing or hooking Roblox binaries or DLLs, or shipping a modified client. Reading or writing another process's memory; injecting code or threads; debugging or suspending another process. Hooks (window events, keyboard, mouse); synthetic input (macros); capturing keystrokes. Touching the session cookie (`.ROBLOSECURITY`, `RobloxCookies.dat`) or any DPAPI-protected credential store; cookie-based account switching or automation. Bypassing, widening or working around the FastFlag allowlist. Interfering with Roblox's own reporting components (for example disabling its crash handler). Anything that gives an in-game advantage (aiming overlays, tuning physics or networking for an edge). Anything that requires disabling or evading Windows security features. |
| **Out of scope: decided** | Multi-instance launching. Manipulating the Roblox window (borderless tricks, retitling, repositioning). RAM trimming and process priority changes. Cross-platform ports. |

## 4. Rules for gray features

**Deployment channel**

- Today Prismstrap has no channel-switching feature. It follows the channel that is named in the launch link
  (`channel:` parameter), on its command line, or in Roblox's own channel registry value, as Roblox's launcher does;
  otherwise it uses production.
- If a channel switch is ever added to the interface, it must be off by default, show a consent dialog (it runs at the
  user's own responsibility, Roblox may not support it, and it can break the installation), always show the current
  channel, and return to production in one click. Presets and other features never change the channel on their own.

**Content mods (closed whitelist)**

- Only files whose path and extension match a closed list are applied. Everything else is ignored and logged.
- Never applied: executables, libraries, scripts, meshes, place files, or any file type not on the list.
- Categories on the list: cursors, sounds, fonts (including emoji fonts), skyboxes, and Roblox's `ClientAppSettings.json`
  for allowlisted FastFlags.
- A file must also not look like an executable, script or archive, and recognised formats must carry their own signature.
- The list lives in `Prismstrap/Models/ModAllowlist.cs` with tests in `Prismstrap.Tests`. Extending it is a policy change.

## 5. Process handling

Allowed: starting the official client and keeping no handle to it beyond reading its process ID; checking whether it has
exited; listing processes by name to learn whether Roblox or Prismstrap is running; closing the client (and only the
client) when the user asks, or when an update requires it, through the standard .NET APIs.

Not allowed: anything else involving another process. That includes opening it with specific access rights, inspecting
its memory, modules, threads or handles, opening its named kernel objects (such as its singleton mutex), changing its
priority, affinity or working set, closing its helper or reporting processes, enumerating every process on the machine,
and reading or touching other applications' windows.

## 6. Privacy

No telemetry and no analytics endpoint exists in the code. Data leaves the machine only for downloads from Roblox's
official hosts, update checks against this project's GitHub releases, and optional features described in the
interface: Discord rich presence (on by default; it talks only to the Discord app on the same PC), the server location
lookup through a third-party IP service (off by default), the newsfeed from this project's site (off by default), and
emoji font downloads (checked against a known checksum).

## 7. Enforcement

- The **Policy check** workflow runs `Scripts/Policy/check_policy.py` on every push and pull request. It fails when
  `NativeMethods.txt` lists an API that is not in `Scripts/Policy/allowed_native_methods.txt`, when source code uses an API
  on the forbidden list, when raw P/Invoke or unreviewed COM interop appears, or when the names of the upstream
  launchers or of Roblox's anti-cheat vendor appear outside the license and the credits. The one exception is the
  settings importer, which has to name the launchers whose configuration it reads (three source files and the one
  sentence on the import screen, listed in the guard); the anti-cheat vendor's name has no exception.
- The guard is a safety net, not the policy. Reviewers apply this document.
- Changes to this file and to `Scripts/Policy/` need code-owner review (see `.github/CODEOWNERS`).
- To propose an exception, open an issue that says what is needed, why it is not a red-zone behaviour, and what published
  Roblox statement supports it. If accepted, this document and the allowlist change in the same pull request.

## 8. Disclaimers

Prismstrap is provided as is, without warranty, under the MIT license (the original license notice is preserved in
`LICENSE`). Roblox and its logos are trademarks of Roblox Corporation; the name is used here only to describe
compatibility. Use Prismstrap at your own risk.
