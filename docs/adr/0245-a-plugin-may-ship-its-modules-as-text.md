# ADR-0245: A plugin may ship its modules as text

**Status:** Accepted · 2026-12-24 · *user-directed* · follows
[0241](0241-a-module-pack-is-a-text-that-offers-modules-by-id.md) and
[0242](0242-a-pack-module-is-one-module-expanded-before-it-is-compiled.md)

## Context

A module pack holds modules written in the text. The modules in this repository's own
plugins are C#, and moving them into packs was the last step of the plan. An installed pack
is a file in a folder, which a saved patch names and a bundle carries; the shipped modules
are in every copy of Flyback, so they need neither.

## Decision

**`ModuleText.Modules(assembly, resource)` gives a plugin the modules of an embedded
`.fbks`**, as `PresetText.Preset` gives it a patch. The file is a pack, checked by the same
parser, under the plugin's own provider id, so its type ids are what they would be in C#.

**The modules are the plugin's.** No pack is registered for them: a patch records the
plugin, a bundle carries nothing, and the Packs tab does not list them. A setting is filed
under its module's own name.

**A body is built the first time a patch places it.** An installed pack builds every
module, and every way its choices combine, to find a stranger's mistake at the door. A
plugin's text is held by its own tests, and `Register` runs on every start.

**Effects is written this way**: Chorus, Flanger, Phaser and Echo. All fourteen shipped
presets that use them play and draw the same, bit for bit.

## Consequences

- A phaser wired into the picture keeps nine numbers a pixel, where the C# one kept none,
  though it draws the same wire: a cycle in the text is a plane to the eye (ADR-0075).
- A chorus or a flanger holds a two-second buffer a side, the Delay module's, rather than
  one cut to its sweep.
- Echo's settings are called `taps` and `division` in the inspector, their names in the text,
  and `division` is picked from a list of 1 to 16. Saved patches keep their values.
- `NodeCatalog.DelayEchoed`, `ExtraState.Number` and `ModuleCategories.TimeEffects` are
  named by no plugin here any more and stay in the contract, promised in
  `ContractSurfaceTests`.
- The other plugins stay in C#. What the text cannot say yet, module by module, is in
  `docs/handoff/module-packs.md`.

## Amendment · 2026-12-29

**The Phaser costs what the C# one did.** It keeps five numbers rather than nine, since a loop in
a body is cut where the text writes it (ADR-0242), and none on the picture, since what
`interval().remembers` turns off is not worked out there (ADR-0096). Two ops more than the C#
are left on the sound, the level and offset of the Sine it sweeps by.

## Amendment · 2026-12-31

**Voice is written this way too**, all twelve modules: each keeps its sockets, settings and card,
and all sixty-five shipped presets play and draw the same, bit for bit. A module compiles to
within six ops of the C# one. The Crush, the furthest, takes about 3 ns a sample more, and the
sound of the twenty presets that use Voice takes 1% longer in all. A patch that uses many of
them takes about a third longer to compile, a millisecond or two on the largest preset.

- An `out` line with no range gives a number or a color, where a C# output is one number unless
  it says so. Effects shipped that way in 0.15.0; its outputs and Voice's say `in -4..4`, which is
  a C# output's own range, and `ShippedTextTests` holds every socket to what the C# declared.
- Crush holds what it takes up to 16 million either way, since a loop is bounded, where the C#
  held any number.
- Decay's memory is three loops rather than three cells of its own, and they cost the picture
  nothing.
- `ModuleCategories.Timing`, `ModuleCategories.Color` and `NodeCatalog.Freq` are named by no plugin
  here any more and stay in the contract, promised in `ContractSurfaceTests`.

**So are fifteen of Picture's eighteen.** Each draws the same bytes at the same speed as the C# one,
and the sixty-five presets still play and draw the same. Three stay in C#:

- **Text** draws from a font worked out as a table, and **Plot** reads its input at other moments
  than now. The text can say neither.
- **Raymarch** can be written, and draws the same at the same speed, but its body is 1,200 modules
  at 64 steps. Preparing the patch after an edit then takes 6 to 26 ms where
  the C# takes 1 to 2.5, and the first time a third of a second where the C# takes 20 ms.

What a person may notice of the fifteen:

- A setting's choices read "4" and not "4 octaves", under the setting's own name.
- A plain number wired into the color of a Grade or a Layer stays one number where the C# made it
  three equal ones. The picture is the same; the sound, which hears a color's brightness, differs by
  a rounding in the sixteenth decimal place at most.

A setting saved as something the module does not offer takes the nearest number that it does, or the
default, for an installed pack's module too (`ExtraField.Choice`).
