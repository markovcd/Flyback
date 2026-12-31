# ADR-0242: A pack's module is one module, expanded before it is compiled

**Status:** Accepted · 2026-11-26 · *user-directed* · follows
[0241](0241-a-module-pack-is-a-text-that-offers-modules-by-id.md)

## Context

A pack offers `module` defs by id. Placed in a patch, one could arrive as a def call does
today, the modules it is made of in a shut box, or as one module the way a plugin's does.
The user chose one module: the modules being moved out of plugins keep their look, their
knobs stay on the module, and a saved patch holds one instance rather than its insides.

The compiler lowers each module through its `EmitFn`. A pack's module has none of its
own: its body is text, built from modules that do.

## Decision

**A pack's module is one `NodeDef` in the catalog**, its type id `<pack id>.<name>`, its
inputs the parameters with their defaults, its outputs what its body ends with (`out`, or
`out_1`, `out_2` for a tuple), and its name, category, help and words from its card.
`PackModules.Into` adds a pack's modules to a catalog under the pack's id as their
provider, as a plugin's are; a pack with any mistake in it adds none.

**Each module is built once, around stand-ins**, when its pack is added: the pack's text
and a call to the module whose arguments are stand-in sockets and whose results go into
stand-in sinks (`flyback.pack.socket`, `flyback.pack.result`, in a provider only the
stencil's build sees). What the results reach back to is the module's stencil. Building
it is what checks the module's body, so a mistake in it is said on the pack's own line.

**The compiler never sees one.** `PatchCompiler` expands a patch before walking it
(`PackExpansion`): each placed pack module is swapped for a copy of its stencil, a wire
into a socket runs to wherever the body reads it, an unwired socket's knob is written
into those places, and the wires out of each output leave from what its body ended with.
A copy is made only where the patch holds a pack module, and the patch itself is never
changed. A module inside has an id derived from the placed module's and its own, so
oscillator phases and delay lines carry over from one compile to the next. A module
switched off hands its `in` on, as any module does.

## Consequences

- A pack's module costs exactly the modules its body is made of, on every backend.
- The editor, the inspector and saved patches see one module; only compiling looks inside.
- Not yet covered: a panel knob or MIDI linked to a pack module's socket, a probe or a
  meter on the module itself, and a bundle carrying the packs its patch uses. They are the
  next steps in `docs/handoff/module-packs.md`.

## Amendment · 2026-12-24

**A loop round a placed module is delayed on the wires that close it on the canvas**, never
on a wire inside. Expanded, a module with two outputs is several modules, and finding the
loop afresh among them cut it between the first output and the second, so the second ran an
evaluation behind. `PackExpansion` finds the backward wires in the patch as drawn and hands
their sockets to the walk (`Expansion.Delayed`); only a loop wholly inside a module is found
after expanding.

**A body is built from the engine's modules alone.** A stencil is never expanded again, so a
module of another pack inside one would reach the compiler, and a plugin's would tie the pack
to it. Naming a stand-in is refused for the same reason.

**Building is capped.** Every way a module's choices combine is built whenever Flyback starts:
at most 64 for a module, 256 for a pack, and 10,000 modules made in all.

**Ranges are read from the patch as drawn.** An Auto remap beside a pack's module fits the
range on its card, not the range of whatever inside takes the wire.

**Expanding decides nothing about a socket.** Which wire feeds one past the modules switched
off is `LiveWire`'s to say, and what one rests on is `Resting`'s; the compiler and
`PackExpansion` both ask them. So a placed module switched off stays in the patch for the
compiler to pass by, and an input nothing arrives at rests on its own number, however many
wires are drawn into it.

**A body's buses are its own.** The stencil keeps a Send and its Receives as the wire they stand
for, so two copies of a module never hear each other's, nor the patch's. A Receive with no Send
in the body is refused, since a module is fed through its sockets.

## Amendment · 2026-12-29

**A loop inside a body is delayed where the text writes `<-`.** `Cycles.Backwards` cuts a loop
where it leaves the module nearest the Output, so a value held in one module and read by two was
kept twice, once for each reader: a lowpass kept two numbers where the same one in C# keeps one.
A stencil now carries the sockets its body closes a loop into (`Cycles.Closing`, `PackStencil.Delayed`),
and the walk is handed them with the ones the canvas draws. The wires are taken in the order
written, and one that closes no loop with those before it is a wire like any other, so a ring
written with two is still one evaluation deep. What a module hears is searched for once for all
the wires written from it in a row, so a pack at the caps opens no slower than it did.

A patch's own text is cut as the canvas draws it, as before: there the dashed wire is what is seen.

## Amendment · 2026-12-31

**An ordinary chain is followed to its end, however long.** The walk stopped 128 modules behind the
Output and gave nought there, since each is a call deep and a stack that overflows ends the program.
One module on the canvas can now be a chain of thousands, so past that depth the walk lowers what is
further back first, in the order it feeds, found with a stack of its own (`PatchWalk.Behind`). A
module that reads its input at moments of its own, as a Scan does, cannot have what feeds it lowered
ahead; more than 32 of those in a row past the depth are still refused, by name.

**Compiling looks modules and wires up instead of searching for them** (`WiringIndex`,
`ExpressionFusion`'s own tables, numbers in `Cycles.Backwards`), and a body is never laid out for a
canvas nobody sees it on. Both were time that grew with the square of a body's size.
