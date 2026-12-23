# Module packs: modules written in the text, for where a DLL cannot load

Planned on 2026-11-16, on `main` at `57aa9ab0`. It is on TODO.md; take it off there, and
delete this file, in the commit that lands the last of it.

- **Kind:** Plan
- **Status:** Open. Packs work on every host, are announced in the guide, the help, the site and
  the changelog, and the Effects plugin's modules are written as one (ADR-0245). What is left is
  the other plugins' modules, listed under How much moves.

## What is wanted

Module plugins in a form that is data, not a .NET assembly, so they install where loading
a DLL is not allowed: iOS (ADR-0211), the web editor, Android (ADR-0184) and the stores.

## The shape

**A pack is text, not raw ops.** A module is a `def` in the patch language, so it compiles
through the same compiler as any patch and runs on the interpreter, IL, GLSL and
JavaScript backends with nothing new. A serialized op list was weighed and set aside: it
ties the format to opcode numbers and register layout, which change between releases
(the `saved-data` skill), and nobody can read or review it.

What the text already expresses:

- **State.** A back-wire is a cell to the ear and a plane to the eye (ADR-0075), which is
  what `UnitRead`/`UnitWrite` and `PlaneRead`/`PlaneWrite` do in C#.
- **Delay lines** through the core `delay` module, **samples and images** through
  `sample` and `picture`, reading files the pack carries.
- **Unrolled work** through `for`, `if`, `sum`, positions and `fold`.

What it cannot, and should not try to:

- **A table worked out in C# as the patch is built**: Speak and Mouth (text into
  phonemes), Path (reading SVG, OBJ and PNG), Text (its font atlas).
- **An editor of its own in the inspector** (the drawing and speech panels). A choice
  setting can be a constant argument.
- **Sound and MIDI backends**, which stay native and linked in.

## What the language needs besides `fold`

Each is marked `NEW` in the Raymarch sketch, `/mnt/project-files/plugin-packs/raymarch.fbks`
in the project's shared files.

1. **A header** (landed, ADR-0241): `pack <id> <semver>` and `language <n>`, read into `LanguageLoad.Pack`.
2. **`module name(...) = { ... }`** (landed, ADR-0241): a def the pack offers by id
   (`<pack id>.<name>`), with `///` lines that become its card, read into `LanguageLoad.Modules`.
3. **Socket ranges and choices** (landed, ADR-0241): `travel = 0 in 0..100`, and
   `steps = 32 in [16, 32, 64]` shown as a setting, one body built for each way they combine.
4. **Named outputs with help** (landed, ADR-0241): `out depth = ... "How far each ray went."`
5. **"Running with memory"** (landed, ADR-0241): the Interval module's `seconds` and
   `remembers`, the values `Emitter.Interval` and `Emitter.HasMemory` give a C# module.

## Placing (landed, ADR-0242)

A pack's module is one module in the catalog, expanded into its body just before the
compiler walks the patch. A panel knob linked to one of its sockets, and MIDI through it,
turns what the body reads there.

## Installing and bundles (landed, ADR-0243)

Each `.fbks` in the packs folder (`packs` in the data folder on a desktop, `Packs` in the
app's own folder on a phone) joins the catalog as `PluginHost.Load` and the device editor
build it. A pack with a mistake adds nothing and is listed with the plugins' problems, by
file and line. A bundle carries each pack its patch uses as `packs/<id>.fbks`, read into
`LoadedBundle.Modules` where the pack is not installed. The editor takes a bundle's packs
into its module list while it runs (`PluginCatalog.Take`). A pack added to the folder, or
written again, joins the list the next time the module list opens, a file opens or a
program driving the editor calls (`PackShelf`). The viewer, the CLI and the web
viewer compile a bundle with its packs too. A pack file opened or dropped on the editor is
installed rather than opened (`PackShelf.Install`): checked, written as `<id>.fbks` over any
earlier version, and its modules join the list. `flyback-cli packs install` and `packs list` do
the same from a script. The preset site takes, checks and lists packs at `/api/v1/packs`; `flyback-cli packs get` and the plugins window's Packs tab (`PackSiteSection`) install from it, and the admin page publishes, unpublishes and deletes them. A patch refused for a module the site's packs offer asks to install them (`PackOffer`, `MissingPacks`) and opens once they are in. The Packs tab lists the installed packs with a Remove button, and `flyback-cli packs remove` does it from a script; a removed pack's modules stay until the next start, so an open patch keeps them. People submit a pack at `submit-pack.html` and browse them at `shared-packs.html`, linked from the plugins page and the tour. The web editor keeps its packs folder in memory and copies it into the browser's storage after each install or removal (`BrowserPacks`), so packs are back at the next visit. Where plugins are not installed, in a page and on a phone, a Packs button is always on the toolbar and opens the same lists in a window of their own (`PackWindow`). The lists say what a pack is and install one from a file (`PackSections`).

## Saving, versioning and checking

- **A `.fbks` or `.fbk` never carries a pack's text** (the user's call, 2026-11-26): the
  module's id names its pack, and a `.fbk` at most notes the pack versions it was saved
  against. **A bundle carries the packs** its patch uses, as `packs/<id>.fbks` beside the
  samples, so a shared patch opens anywhere, offline.
- **A patch whose pack is not installed** opens as one needing a missing plugin does,
  saying which pack it needs and offering it from the preset site where it is there. A newer
  installed version is used, and the editor says so once.
- **A pack has its own semver and names only core modules and sockets**, which saved
  patches already promise to keep working. The plugin contract gains nothing.
- **Building a pack always ends**: loops unroll over written lists, nothing recurses, and
  the 4096-pass limit holds. What it builds runs as any untrusted patch does. File reads
  stay inside the pack (the `outside-input` skill), and the modules a pack may unroll to
  are capped. No "allow this plugin" prompt (ADR-0158) is needed.

## Stores

- **Google Play** allows code run by an interpreter inside the app.
- **Apple 2.5.2** forbids downloaded code that "introduces or changes features", and has
  been enforced harder in 2026. A pack is safest presented as a document the app's own
  engine opens, as Audulus or Pd patches are, never as "plugins that add features".

## How much moves

**Effects (4) moved** (ADR-0245): `src/plugins/Flyback.Plugins.Effects/Modules/flyback.effects.fbks`,
the same sound and picture in all fourteen presets that use it, bit for bit. `EffectsPackTests`
holds each module to recorded samples.

A module moves only if nothing about it is lost. Of the 50 others in Voice, Mastering, Easy,
Figures, Fractals, Picture and Drawings, 12 use nothing the text lacks: Fade, Fold, Arc, Box,
Circle, Combine, Fill, Line, Rotate, Scale, Translate and Perspective. The rest need, most
common first:

| Missing from the text | Who needs it |
|---|---|
| An input that rests on the clock or a coordinate until wired (`NormalledTo`) | Most of Voice, Figures and Fractals, Cells, Fractal, Raymarch, Drum, Synth |
| An input shown as a duration, a note or a whole number (`PortDisplay`) | Crush, Decay, Euclid, Hiss, Compressor, Limiter, Drum, Synth, Plot, Polygon, Posterise, Star |
| A socket that carries a color (`PortKind.Color`) | Julia, Mandelbrot, Orbit, Grade, Hsv, Layer, Palette, Plot, Posterise, Raymarch |
| A module marked as for the sound only (`ModuleSinks`) | Decay, Hiss, most of Mastering |
| A right input that rests on the left one (`NormalledFrom`) | Most of Mastering |
| An editor of its own in the inspector | Overtones, Plate, Fractal, Layer, Text, Path |

Moving a picture module also has to be measured first: a cycle keeps a plane a pixel, and
the ops a body makes are run for every one.

Every one of these plugins is already linked into the phones and the web editor, so moving
them brings a user nothing new there. What the table's first three rows would bring is packs
that feel as finished as the shipped modules.
