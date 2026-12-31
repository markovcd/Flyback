# ADR-0241: A module pack is a text that offers modules by id

**Status:** Accepted · 2026-11-26 · *user-directed* · the language pieces of the plan in
`docs/handoff/module-packs.md`, after
[0236](0236-the-text-has-fold-which-carries-a-value-from-pass-to-pass.md)

## Context

A module pack is a `.fbks` whose modules a patch can place by id, so it installs where a
DLL cannot load (iOS, Android, the web, the stores). The text has to say that a file is
a pack, which release of it, and which version of the text it was written in, so a later
Flyback reads an older pack and an older Flyback refuses a newer one instead of
misreading it. It also has to say which of its defs are modules, and what each one's
card says, which a plugin declares in C#.

## Decision

**Two lines open a pack:**

```
pack ada.echoes 1.2.0
language 1
```

- **`pack <id> <version>`.** The id is two or more lower-case words joined by points, the
  shape a plugin's provider id has, so a pack's type ids (`ada.echoes.tape`) cannot
  shadow a built-in's `category.name`. The version is three whole numbers joined by
  points, a token of its own (`TokenKind.Version`); anywhere else it is a malformed
  number that says where a version goes.
- **`language <n>`** names the version of the text, a whole number from 1
  (`PatchLanguage.Version`). A file written for a later one is refused with a message
  rather than half-read. Left out, it is this build's. An ordinary patch may say it too.
- **They open the file.** Either order, each once, before any other line and outside
  every block.

**`module name(...) = body` is a def the pack offers**, as `<pack id>.<name>`:

```
/// A tape echo: what goes in comes back later, quieter each time.
/// category: Effects · words: delay, tape, repeat
/// glyph: M3,3 L27,27
module tape(in = 0, time = 0.25, feedback = 0.5) = { ... }
```

- **It is a def in every other way**: the same parameters, body and result, and the
  pack's own text calls it as one.
- **Only a pack offers one, and only at the top** of the file, outside every block. A
  helper the pack does not offer is a `def`.
- **Its name is lower case**, letters, digits and `_`, so its type id is one.
- **Every parameter has a default**, since every socket a module has does (ADR-0009).
- **The unbroken run of `///` lines above it is its card**: `category:`, `words:` and
  `glyph:` where a line is made only of those, apart by `·`, and every other line its help.
- **`pack`, `language` and `module` are words only where what they head follows**, so
  `let pack = 1` and `let module = 2` still read as names.

What the text reads goes to `LanguageLoad.Pack` and `LanguageLoad.Modules`; the header
changes nothing the file builds.

**A socket's range and a setting's choices follow its default after `in`**:
`travel = 0 in 0..100` turns the socket from 0 to 100, and `steps = 64 in [16, 32, 64]`
makes `steps` a setting rather than a socket, since a choice decides which modules the body
is built from. `in` reads as it does in `for`, and a list as it does anywhere else; `|` was
weighed and set aside, since the text already reads a lone `|` as a mistyped pipe. Each way
a module's choices combine is built when the pack loads, so a mistake on any branch is
found there, and at most 64 ways are allowed. The text picks a setting by name, a number or
a text, as it does a plugin module's.

**A module's body may end with `out` lines naming its outputs**, each with its help:

```
out color "The lit scene, fogged."
out depth = mix(1, t / FAR, hit) "How far each ray went."
```

A bare name gives the binding of that name, `= value` gives anything else, and the text in
quotes is the socket's help. The lines come last, so nothing but `}` follows them, and no
two share a name; a patch then wires `raymarch().depth`. Without them the outputs are `out`,
or `out_1` onward for a bracketed list. `out` heads such a line only where a name follows it,
which the Output module (`out.left`) never has, and only a module's body takes one.

**A body that runs with memory asks the Interval module**, whose `seconds` and `remembers`
are what `Emitter.Interval` and `Emitter.HasMemory` give a C# module, from the same shared
cells. A cycle is the memory itself (ADR-0075); mixing on `remembers` gives the picture a
wire, as ADR-0041 has a C# module do. It is a core module in the palette rather than words
only a pack may write, since a canvas patch building a filter by hand needs the same two
numbers.

## Consequences

- It lands dark: nothing reads `Pack` or `Modules` yet, and the language guide and the
  editor's completions leave the words out until a patch can place a pack's module.
- A module's body is checked where it is called, as a def's is. Placing one in a patch,
  which will expand and so check every module, is the next step of the plan.

## Amendment · 2026-12-24

**A text after an input is its help**, `rate = 0.8 in 0.02..8 "In hertz."`, as a text after
an `out` line is an output's. A plugin's socket has it, and a pack's module is meant to read
as a plugin's does. A plain `def` refuses one: its parameters are no sockets anybody rests on.

**A range that starts above nought and reaches a hundred times as far turns in decades**,
its knee at its low end. It is read off the range rather than written, since a range that
wide is a frequency or a time, and a linear knob leaves its bottom tenth unreachable.

**A socket with a range carries one number**, so a color wired into it is narrowed to its
brightness, as a plugin's scalar input narrows it. A bare socket takes a color as it comes.

**The card's `glyph:` is drawn** in the category's accent, at most 2000 characters: it is
drawn on every frame of the canvas, and a pack may come from anybody.

The words are in the language guide, the completions and the coloring.

## Amendment · 2026-12-28

**What a default is written as says what its socket is.** A plugin's socket can be a note, a
length of time, a whole number, a color, or rest on the clock or a coordinate, and a pack's
module is meant to read as a plugin's does. The text already had a spelling for most of it:

- `pitch = A3` is a note and `release = 100ms` a length of time (`PortSpec.Display`), so no
  word says it a second time. `as note` after a plain number was weighed and set aside for that.
- `in = t`, `x = x` and `far = radius` read the clock or the coordinate until wired
  (`PortSpec.NormalledTo`). An input may take one of those words as its name only where it
  rests on that very source, so the word still means one thing in the body.
- `tint = color` is a color input, which has no number to write.
- `as whole` after a range is the one new word, since `1..16` is also how a level is written.

A default outside these, or one that mixes a time with plain numbers, is refused where it is
written. An unwired input reaches its source through one module the expansion places for every
pack module that rests on it. The `language` number stays 1: an older Flyback refuses these
words rather than misreading them.

## Amendment · 2026-12-31

**What the modules of Voice and Picture say in C#, the text now says too.** They were written in it
one by one, and each thing they could not say is a word:

- `as decades`, `as decades from 10` and `as even` override the turn read off a range: a pitch
  sweep starts at nought, and a curve from 0.1 to 16 is no frequency.
- `as open` is `PortSpec.Lenient`, for a phase or a fold that means something past its range, and
  `as any` keeps a range on an input that takes a color.
- `out level = held in 0..1` gives an output a range, which Auto maps from, and makes it one number.
- `out ink = tint * 0.5 as color` gives an output `PortKind.Color`, as `tint = color` does an input.
- An input may be named for a source it does not read, `radius = 0.5`, as Circle's is. Resting on
  another source, `x = y`, stays refused: the word would say one thing and read the other.
- `name: FM` on the card is for a name no identifier spells, and an underscore in an input's or
  an output's name is a space on the canvas, as `gate_length` already reaches "gate length".
- `only: sound` and `only: picture` are `NodeDef.Sinks`. It is a mark for whoever picks the
  module and changes nothing about how it runs, so it sits on the card with the category rather
  than among the words that build.
- `standard` in place of an input's or an output's help is `PortSpec.Standard`: the words every
  socket of that name has. It is asked for rather than filled in, since a stranger's `mix` or
  `right` may mean something else.

A choice's options are shown with a capital, as a C# one's are, unless two would then read the
same. The `language` number stays 1: an older Flyback refuses the words after an input or an
output, but reads `name:` and `only:` on a card as help.
