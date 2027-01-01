# Threat model

Where input or code from outside crosses into Flyback, what stands at the door, and where to read why. The rules are in [security.md](agents/rules/security.md) and the [outside-input skill](../.claude/skills/outside-input/SKILL.md); the systems are in the [C4 model](diagrams/README.md). A new boundary is added here in the commit that opens it.

## Assets

- **A user's API key.** Lives in the operating system's store (ADR-0034); never in a file.
- **The release signing key.** Signs `SHA256SUMS` and the preset site's plugins (ADR-0088). Only in the `RELEASE_SIGNING_KEY` secret.
- **A user's patches and takes.** Cannot be regenerated ([saved-data](../.claude/skills/saved-data/SKILL.md)).
- **The user's machine.** Flyback loads code and opens files other people wrote.
- **The preset site's data.** Presets, plugins, module packs, letters and reports in D1 and R2.

## Boundaries

| Boundary | Hostile input | What stands at the door | Read |
|---|---|---|---|
| Opening a patch, bundle or sample | A crafted file: huge lengths, deep nesting, a path in a bundle's name | Readers cap every length against what the input could hold; parsers report and never throw; a bundle is read into memory and writes no path | `PatchIO`, `PatchBundle`, `PatchPaths` in `Flyback.Engine`; ADR-0020 |
| A color scheme in the schemes folder | A crafted file: huge, deeply nested, a name meant to mislead | At most 200 files of 64 KB each; nesting capped; every color six hex digits or the default scheme's; a name of at most 40 characters with no control characters; a file that fails is skipped and named in the report bar | `SchemeFile`, `SchemeLibrary` |
| A module pack in the packs folder, a bundle's `packs/`, or a pack file opened or installed | A crafted text: huge, a module clashing with another, a build that never ends, an id that names a path | At most 256 files of 1 MB each in the folder, and a bundle's unpacked limit; a pack is installed only once it reads cleanly, over the file that holds its id or as `<id>.fbks`, its id lower-case words and points; read by the patch language, which reports and never throws and whose passes are capped; its bodies are built from the engine's modules alone, at most 256 of them made of 10,000 modules in all, and one that names what a body is built around is refused; a module id already offered is refused; a pack with any mistake adds nothing and is named with the plugins' problems | `InstalledPacks`, `PatchBundle`, `PackModules`, `PackShelf` |
| Command-line flags | `--size`, `--seconds`, `--fps` large enough to overflow | A ceiling on each, overflow checked | `flyback-cli`; [outside-input](../.claude/skills/outside-input/SKILL.md) |
| An Ableton Link session | Any device on the local network sending crafted announcements, pings or pongs; one claiming an absurd tempo or answering for another | Joined only while a playing patch follows the session; every message capped at 512 bytes, every entry's length checked against the packet and every value against its size, a tempo held to 20-999 bpm, a ping answered only if it is a ping's size; a reader never throws. What a peer can do is what Link lets any app do: set the tempo and the beat | `AbletonWire`, `AbletonSession`, `AbletonHub`; ADR-0237 |
| Loading a plugin | Code that runs with the user's rights | Loads only if shipped or allowed, and only while every file hashes as it did | `PluginTrust`, `PackageSigner`; ADR-0158 |
| Loading an ASIO driver | Native code a sound card's installer registered, run in Flyback's process | Only the driver picked on the Sound tab, from those `HKLM\SOFTWARE\ASIO` lists, which only an administrator writes | `AsioDrivers`; ADR-0192 |
| An assistant or decision model | Reads or leaks the key; redirects it to another host | It holds no key; the host puts it on a request for one origin and follows no redirect | ADR-0158 |
| Installing a package | A tampered or unsigned `.fbkp` | Signature verified against the committed key before install | `PluginInstalls`, `PackageSigner`; ADR-0102 |
| An update | A forged or replayed release | One signature over the list that names every package; list checked before download, package before unpack; nothing unverified written outside `.partial` | ADR-0088; `release-key.pem` |
| A program driving the editor | Another user's process connecting; a peer that never ends a line; a hostile patch | Off until "Let a program on this computer edit the open patch" is on; a pipe or socket opened for the current user only, in the user's runtime folder on Linux, their caches on a Mac, created owner-only; one program at a time; lines capped at 32 MB; each call is a workbench edit, checked like the assistant's | `EditorChannel`, `ChannelServer`, `DrivenEditor`; ADR-0202 |
| The assistant's reply | A model that writes a hostile patch or asks for a file outside the patch | A reply is a patch edit, checked like any opened patch | ADR-0033 |
| An embed on another site | A page that frames the web viewer with a hostile patch in its address, or posts it messages | The patch in `#fbks` is capped at 512 KB and opened like any patch file; the viewer heeds only a play-or-pause message from its parent, and `embed.js` only messages from its own frame on its own origin | `embed.js`, the viewer's `main.js` |
| The preset site's forms | Injection, an oversized upload, one user reaching another's data | Checks at the Worker; parameters, not concatenation; rate limits; uploads unpublished until the admin publishes | `worker/src/checks.ts`, `limits.ts` |
| The admin page | A request that skips Access | The Worker verifies the Access token itself | `worker/src/access.ts` |
| A submitted plugin | A package that runs when reviewed | Decompiled and read, never run | `/review-plugin` |
| A submitted module pack | Text that will not build, or names modules a pack may not | The Worker takes a `.fbks` of UTF-8 text up to 1 MB; Validate reads it against the engine's own modules, and the admin publishes it; the app downloads one only from the site's own host, held to the listed hash and 1 MB, and checks it again before installing | `worker/src/packs.ts`, `PackCheck`, `PackSite` |
| CI | A fork's pull request reaching a secret or a machine of ours | Every job runs on GitHub's hosted runners, none self-hosted; workflows pinned to SHAs, least permission; secrets reach Release and Site only | [pipeline](../.claude/skills/pipeline/SKILL.md) |
| Usage statistics | Identifying a person | Counts what was played and nothing of who; `Usage.cs` is the whole list | ADR-0094 |
| Dependencies | Code nobody here read | The engine takes none; restores are locked to `packages.lock.json`; a Dependabot update merges unread once Build passes, and the job that writes to its branch runs none of its code | ADR-0019, ADR-0197 |

## Not defended

- **A plugin the user allowed.** It runs with their rights and can read what any code in the process can. A spending limit would cap accidents, not this (see TODO).
- **A user who loads a Debug build.** It loads every folder (ADR-0158).

## Keeping it true

- A change that opens a boundary adds a row; one that moves a defense edits its row.
- The row names where to read the check, not a test count. A defense with no test is a TODO item, not a row.
