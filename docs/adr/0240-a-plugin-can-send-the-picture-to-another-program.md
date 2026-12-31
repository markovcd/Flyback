# ADR-0240: A plugin can send the picture to another program

**Status:** Accepted · 2026-11-23 · *user-directed* · extends
[0025](0025-platform-io-behind-loadable-plugins.md)

## Context

A VJ uses Flyback as a visualizer for music played elsewhere and wants its
picture in Resolume, layered and mapped like any other clip. VJ software takes a
live picture from another program over Syphon on macOS, Spout on Windows and NDI
over the network. Each is a native library, Syphon and Spout under BSD licenses
and NDI under a proprietary one, and only VJs need any of them. The plan is in
`docs/handoff/vj-output.md`.

## Decision

**A picture output is a plugin's to offer**, through `IPluginRegistry.AddVideoOutput`,
the way a sound backend is. One plugin per protocol keeps the native libraries out
of the app and lets each ship for the platforms it serves; NDI's would load the
user's own runtime, as ffmpeg is run ([0089](0089-ffmpeg-encodes-what-it-can-and-the-avi-is-the-fallback.md)).

**The contract carries pixels and the patch's time.** `IVideoOutput.Create` opens an
`IVideoFeed` for a `VideoFormat` (size and frame rate), and every frame drawn is
handed to `Send` as a `VideoFrame`: BGRA, top row first, with its stride and the
moment of the patch it shows. `VideoFrame` is a ref struct, so the pixels cannot
outlive the call. The time is what lines a picture up with a sound sent alongside,
which for NDI is a sound backend registered by the same plugin through the
existing contract. The contract moves to 1.1.0.

**`flyback-cli send` is how an output is checked**: it plays a patch into one with no
window, paced to the clock unless `--fast`, and says how many frames went.

**In the editor, Settings → Send picks the output**, a tab listed only where a plugin
offers one. The preview's frames are read back off the GPU as a take's are, beside a
take running at the same time, turned round on a thread of their own, and sent at
the preview's size and rate, up to 60 frames a second. A size change opens the
output again. Live, a frame's time is how long sending has run, the one clock that
never jumps back on a rewind. A picture drawn on the CPU is not sent: reading it
back is what is too slow, as it is for a take. The first output is NDI, which
loads the user's own runtime and is offered from the preset site.

## Consequences

- The GPU's own texture is not in the contract yet. Syphon and Spout share one with
  no copy; that is added, tagged by renderer, when the first of them is built, and
  a frame keeps its pixels for an output that takes no texture.
- Store builds load no plugins, so they cannot send the picture.

## Alternatives considered

- **Syphon and Spout built into the app.** Their licenses allow it, but every user
  would carry native code only VJs use.
- **A texture handle from the start.** It is the part that needs a real user to get
  right: which thread, for how long, and which renderer's kind.

## Amendment, 2026-12-24: the sound goes with it

The NDI plugin also registers a sound backend, NDI (network), at a priority below
every backend that plays, so it is used only when picked under Settings → Sound.
Picture and sound sent under one name share one NDI sender, so a receiver sees one
source. The network has no sound card to pull samples, so the backend fills a block
of the asked latency on its own thread and sends it on its own clock, one block
ahead. NDI stamps each block with its own time, and receivers line the two up by
when they arrived.

## Amendment, 2026-12-31: Syphon and Spout from pixels

Syphon (macOS) and Spout (Windows) are a plugin each on the same contract, still at
1.1.0: neither takes a texture yet. Each speaks its protocol itself rather than
bundling the protocol's own library, so a plugin is managed code alone and is built
and packed with the others on Linux.

- **Syphon** announces itself by distributed notification and talks to clients over
  CoreFoundation message ports, as Syphon's framework does, and shares an IOSurface
  each frame is copied into, bottom row first as its clients draw it. macOS hands
  distributed notifications only to a main run loop, which `flyback-cli` has none of,
  so the source also announces itself every second.
- **Spout** shares a Direct3D 11 texture each frame is copied into, puts its name in
  Spout's shared list of senders, and writes the texture's details in memory named
  for it, as Spout's library does.

Each frame is copied from the CPU, which costs a copy Syphon and Spout exist to avoid.
The texture half of the contract stays for when the copy is measured to matter.
