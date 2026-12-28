# Architecture decision records

Each record captures one decision, the situation that forced it, and what it
costs. Format is [Michael Nygard's](https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions):
context, decision, consequences.


## Index

### Scope and shape

| # | Decision |
|---|---|
| [0001](0001-target-net-10.md) | Target .NET 10 and current C# |
| [0002](0002-split-engine-from-shell.md) | Split the engine from the UI shell |
| [0003](0003-cpu-rendering-with-a-gpu-path-left-open.md) | Render on the CPU, leave a GPU backend possible *(user-directed)* |
| [0004](0004-visual-patch-editor-as-the-authoring-model.md) | Author patches in a visual node editor *(user-directed)* |
| [0065](0065-a-text-language-that-parses-to-a-patch.md) | A text language, which parses to a patch *(user-directed; the pipe rule amended by [0144](0144-a-pipe-lands-where-the-text-says.md), the panel added by [0145](0145-the-panel-is-written-in-the-text.md), loops by [0208](0208-the-text-has-loops-that-unroll-as-it-is-built.md), `if` by [0234](0234-the-text-has-if-decided-as-it-is-built.md), positions and names in a block by [0235](0235-a-list-is-read-by-position-and-a-block-reads-names.md), `fold` by [0236](0236-the-text-has-fold-which-carries-a-value-from-pass-to-pass.md), its comment sign by [0224](0224-a-comment-starts-with-two-slashes.md))* |
| [0067](0067-a-module-keeps-its-name-and-its-memory-across-a-rebuild.md) | A module keeps its name, and its memory, across a rebuild *(user-directed)* |
| [0068](0068-the-file-that-was-opened-decides-who-owns-the-patch.md) | The file that was opened decides who owns the patch *(user-directed)* |
| [0119](0119-the-website-shows-a-module-by-photographing-one.md) | The website shows a module by photographing one *(user-directed)* |
| [0123](0123-a-third-program-plays-a-patch-and-writes-nothing.md) | A third program plays a patch and writes nothing *(user-directed)* |
| [0144](0144-a-pipe-lands-where-the-text-says.md) | A pipe lands where the text says *(user-directed)* |
| [0145](0145-the-panel-is-written-in-the-text.md) | The panel is written in the text *(user-directed)* |
| [0208](0208-the-text-has-loops-that-unroll-as-it-is-built.md) | The text has loops, unrolled as it is built *(user-directed)* |
| [0234](0234-the-text-has-if-decided-as-it-is-built.md) | The text has `if`, decided as it is built *(user-directed)* |
| [0235](0235-a-list-is-read-by-position-and-a-block-reads-names.md) | A list is read by position, and a block reads names *(user-directed)* |
| [0236](0236-the-text-has-fold-which-carries-a-value-from-pass-to-pass.md) | The text has `fold`, which carries a value from pass to pass *(user-directed)* |
| [0241](0241-a-module-pack-is-a-text-that-offers-modules-by-id.md) | A module pack is a text that offers modules by id *(user-directed)* |
| [0242](0242-a-pack-module-is-one-module-expanded-before-it-is-compiled.md) | A pack's module is one module, expanded before it is compiled *(user-directed)* |
| [0243](0243-a-bundle-carries-the-packs-a-patch-file-never-does.md) | A bundle carries the packs; a patch file never does *(user-directed)* |
| [0245](0245-a-plugin-may-ship-its-modules-as-text.md) | A plugin may ship its modules as text *(user-directed)* |
| [0218](0218-the-levels-the-text-opens-are-bands-inside-their-box.md) | The levels the text opens are bands inside their box *(user-directed)* |
| [0224](0224-a-comment-starts-with-two-slashes.md) | A comment starts with two slashes *(user-directed)* |
| [0221](0221-a-group-may-hold-one-module.md) | A group may hold one module *(user-directed)* |
| [0160](0160-a-patch-plays-in-a-browser-on-the-engine-compiled-to-webassembly.md) | A patch plays in a browser on the engine compiled to WebAssembly *(user-directed)* |
| [0162](0162-the-editor-runs-in-a-browser-with-the-picture-on-a-canvas-of-its-own.md) | The editor runs in a browser, with the picture on a canvas of its own *(user-directed; a few settings given back by [0182](0182-drag-to-pan-is-a-setting-that-trades-the-left-and-right-buttons.md))* |
| [0163](0163-a-build-draws-every-presets-still-once.md) | A build draws every preset's still once, for every program to show *(user-directed)* |
| [0166](0166-flyback-cli-shot-draws-the-editors-window-with-no-screen.md) | flyback-cli shot draws the editor's window with no screen *(user-directed)* |
| [0183](0183-the-binder-is-one-walk-and-what-it-asks-for-is-handed-nothing-back.md) | The binder is one walk, and what it asks for is handed nothing back *(user-directed)* |
| [0187](0187-the-plate-scrolls-with-the-reading-and-folds-into-a-pinned-header.md) | The plate scrolls with the reading and folds into a pinned header *(user-directed; supersedes [0122](0122-the-panel-wears-the-block-it-is-about.md)'s pinned plate and right-hand name)* |
| [0184](0184-the-editor-runs-on-android-with-its-plugins-linked-in.md) | The editor runs on Android, with its plugins linked in *(user-directed; its runtime moved to CoreCLR by [0223](0223-android-runs-on-coreclr.md))* |
| [0223](0223-android-runs-on-coreclr.md) | Android runs on CoreCLR *(user-directed)* |
| [0211](0211-the-editor-builds-for-ios-as-android-does.md) | The editor builds for iOS as it does for Android *(user-directed; its simulator run made daily by [0212](0212-macos-runs-on-every-push-the-device-and-measuring-runs-daily.md))* |
| [0189](0189-the-architecture-is-a-c4-model-in-structurizr-dsl.md) | The architecture is a C4 model in Structurizr DSL *(user-directed; superseded by [0204](0204-the-c4-views-are-mermaid-flowcharts.md))* |
| [0204](0204-the-c4-views-are-mermaid-flowcharts.md) | The C4 views are Mermaid flowcharts *(user-directed)* |

### The engine

| # | Decision |
|---|---|
| [0005](0005-compile-to-a-flat-register-machine.md) | Compile patches to a flat register machine |
| [0006](0006-scalar-interpreter-parallel-over-rows.md) | Scalar interpreter parallelised over rows, not SIMD |
| [0007](0007-register-slots-with-scalar-broadcast.md) | Values are register slots; scalars broadcast to colors |
| [0008](0008-modules-as-data-in-one-catalogue.md) | Modules are data in a single catalogue |
| [0009](0009-editable-defaults-on-every-input.md) | Every input port carries an editable default *(color ports and Output's `left` exempted by [0084](0084-a-socket-with-nothing-to-dial-gets-no-knob.md); values moved to the tooltip on compact modules by [0149](0149-compact-modules-share-rows-and-tip-their-values.md))* |
| [0010](0010-any-typed-ports-for-polymorphic-maths.md) | `Any`-typed ports make maths modules polymorphic |
| [0011](0011-compile-backwards-from-output.md) | Compile backwards from the Output node *(unread ops inside a reached module swept by [0096](0096-an-op-nothing-reads-is-left-out.md))* |
| [0012](0012-feedback-as-a-module-not-a-cycle.md) | Feedback is an explicit module, not a graph cycle *(cycles superseded by [0075](0075-a-cycle-carries-its-own-delay.md))* |
| [0013](0013-guard-arithmetic-instead-of-propagating-nan.md) | Guard arithmetic instead of propagating NaN |
| [0014](0014-coordinate-and-value-conventions.md) | Coordinate and value conventions |
| [0021](0021-recompile-the-whole-patch-on-every-edit.md) | Recompile the whole patch on every edit |
| [0031](0031-a-sequencer-is-eight-inputs-and-no-memory.md) | A sequencer is eight inputs and no memory *(user-directed)* |
| [0032](0032-the-registers-are-double-precision.md) | The registers are double precision |
| [0035](0035-a-glsl-backend-for-the-video-path.md) | A GLSL backend for the video path *(time carried in two floats by [0137](0137-the-clock-reaches-the-gpu-in-two-floats.md); Windows moved off ANGLE by [0155](0155-windows-draws-through-native-opengl.md); export moved to the GPU by [0157](0157-flyback-cli-render-draws-on-the-gpu.md))* |
| [0137](0137-the-clock-reaches-the-gpu-in-two-floats.md) | The clock reaches the GPU in two floats *(user-directed)* |
| [0155](0155-windows-draws-through-native-opengl.md) | Windows draws through native OpenGL *(user-directed)* |
| [0157](0157-flyback-cli-render-draws-on-the-gpu.md) | flyback-cli render draws on the GPU *(user-directed)* |
| [0214](0214-the-picture-draws-through-metal-on-apples-machines.md) | The picture draws through Metal on Apple's machines *(user-directed)* |
| [0215](0215-a-picture-is-smoothed-fast-live-and-best-on-export.md) | A picture is smoothed fast live and best on export *(user-directed; one setting with Best in it by [0225](0225-smoothing-is-one-setting-and-it-can-be-best.md))* |
| [0225](0225-smoothing-is-one-setting-and-it-can-be-best.md) | Smoothing is one setting, and it can be Best *(user-directed)* |
| [0216](0216-a-macs-installed-plugins-live-outside-the-bundle.md) | A Mac's installed plugins live outside the bundle |
| [0167](0167-the-shader-reads-a-table-as-a-float-texture.md) | The shader reads a table as a float texture *(user-directed)* |
| [0040](0040-a-probe-is-a-second-compile-root.md) | A probe is a second compile root, not a second machine *(user-directed; what a sweep shares amended by [0143](0143-a-module-a-sweep-reads-is-lowered-once-wherever-it-reads-the-same.md))* |
| [0043](0043-a-scan-is-a-probe-read-backwards.md) | A Scan is a Probe read backwards *(user-directed; its Output knob superseded by [0077](0077-the-picture-is-heard-only-through-a-scan.md))* |
| [0056](0056-a-patch-can-be-played-and-what-plays-it-is-one-opcode.md) | A patch can be played, and what plays it is one opcode *(user-directed)* |
| [0048](0048-time-is-seconds-and-nothing-else.md) | Time is seconds, and nothing else *(user-directed)* |
| [0050](0050-normalled-sockets-carry-a-signal-with-no-wire.md) | Normalled sockets carry a signal with no wire *(user-directed)* |
| [0051](0051-a-quantisers-scale-is-a-set-on-the-node.md) | A quantiser's scale is a set on the node *(user-directed)* |
| [0052](0052-a-patch-names-its-samples-rather-than-carrying-them.md) | A patch names its samples rather than carrying them *(user-directed; a built preset carries its own by [0151](0151-a-built-preset-carries-its-files-in-its-assembly.md); drawn on the GPU by [0167](0167-the-shader-reads-a-table-as-a-float-texture.md))* |
| [0059](0059-a-picture-comes-in-as-a-texture.md) | A picture comes in as a texture *(user-directed)* |
| [0053](0053-a-scope-records-what-the-speakers-played.md) | A Scope records what the speakers played *(user-directed)* |
| [0058](0058-the-picture-is-told-how-loud-the-sound-is.md) | The picture is told how loud the sound is *(user-directed)* |
| [0238](0238-a-bridge-carries-a-sound-value-into-the-picture.md) | A Bridge carries a sound value into the picture *(user-directed)* |
| [0073](0073-an-analyzer-is-a-scope-filled-with-a-spectrum.md) | An Analyzer is a Scope filled with a spectrum *(user-directed)* |
| [0203](0203-a-plot-draws-a-pitch-function-as-a-curve-in-the-picture.md) | A Plot draws a pitch function as a curve in the picture *(user-directed)* |
| [0213](0213-a-raymarch-is-its-scene-written-out-once-a-step.md) | A Raymarch is its scene written out once a step *(user-directed)* |
| [0181](0181-a-beam-draws-two-taps-against-each-other-on-phosphor.md) | A Beam draws two taps against each other on phosphor *(user-directed)* |
| [0185](0185-a-drawing-is-played-by-a-plugin-as-three-tables-gone-round-once-a-cycle.md) | A drawing is played by a plugin as three tables gone round once a cycle *(user-directed)* |
| [0054](0054-what-a-module-carries-is-a-part-not-a-subtype.md) | What a module carries is a part, not a subtype *(user-directed)* |
| [0055](0055-a-plugins-extra-declares-its-editor.md) | A plugin's extra declares its editor *(user-directed; a fourth shape, text, added by [0104](0104-a-formula-is-one-block-and-exactly-the-modules-it-names.md) and given several lines by [0105](0105-text-is-a-shape-baked-into-a-picture.md))* |
| [0061](0061-what-a-module-carries-is-kept-in-one-store.md) | What a module carries is kept in one store *(user-directed)* |
| [0062](0062-indexed-polyphonic-midi-voices.md) | MIDI input is polyphonic through indexed voices *(user-directed; a voice can belong to one channel, and a busy voice keeps what it held, by amendment)* |
| [0099](0099-the-computer-keyboard-can-be-laid-out-by-scale.md) | The computer keyboard can be laid out by scale, and the patch says how *(user-directed)* |
| [0086](0086-panel-knobs-are-read-as-live-values.md) | Panel knobs are read as live values, and a MIDI controller turns a knob rather than a socket *(user-directed; a learn walks the panel and keeps a drum machine's channel by amendment)* |
| [0170](0170-the-knob-panel-randomizes-and-a-held-knob-sits-it-out.md) | The knob panel randomizes, and a held knob sits it out *(user-directed)* |
| [0209](0209-a-module-rolls-its-own-knobs-as-an-undo-step.md) | A module rolls its own knobs, as an undo step *(user-directed)* |
| [0205](0205-a-panel-knob-can-be-played-as-a-switch-or-a-button.md) | A panel knob can be played as a switch or a button *(user-directed)* |
| [0139](0139-a-patch-keeps-to-an-instruments-clock.md) | A patch keeps to an instrument's clock *(user-directed; the Ableton Link session added by [0237](0237-flyback-speaks-ableton-link-itself.md), the heard beat by [0246](0246-a-clock-in-follows-the-beat-the-line-in-hears.md))* |
| [0237](0237-flyback-speaks-ableton-link-itself.md) | Flyback speaks Ableton Link itself *(user-directed)* |
| [0246](0246-a-clock-in-follows-the-beat-the-line-in-hears.md) | A Clock In follows the beat the Line In hears *(user-directed)* |
| [0179](0179-a-midi-file-plays-as-tables-read-by-the-clock.md) | A MIDI file plays as tables read by the clock *(user-directed)* |
| [0140](0140-an-instrument-is-known-by-a-profile-file.md) | An instrument is known by a profile file *(user-directed)* |
| [0057](0057-a-shape-is-a-distance-and-one-module-inks-it.md) | A shape is a distance, and one module inks it *(user-directed)* |
| [0105](0105-text-is-a-shape-baked-into-a-picture.md) | Text is a shape, baked into a picture *(user-directed)* |
| [0095](0095-a-module-may-be-a-handful-of-others-if-it-is-exactly-them.md) | A module may be a handful of others, if it is exactly them *(user-directed; the Bell it left out counted again and added by [0097](0097-a-wrapping-module-carries-a-setting-where-what-it-wraps-differed.md); its "the engine's own presets may not need a plugin" reused for six primitives by [0128](0128-filter-random-slew-drive-delay-and-reverb-are-the-engines-own.md))* |
| [0097](0097-a-wrapping-module-carries-a-setting-where-what-it-wraps-differed.md) | A wrapping module carries a setting where what it wraps differed *(user-directed)* |
| [0130](0130-an-auto-remap-reads-its-ranges-off-its-wires.md) | An Auto remap reads its ranges off its wires *(user-directed)* |
| [0104](0104-a-formula-is-one-block-and-exactly-the-modules-it-names.md) | A formula is one block, and exactly the modules it names *(user-directed)* |
| [0106](0106-a-sum-in-the-text-is-one-expression.md) | A sum in the text is one Expression *(user-directed; its printing of every Expression as a call replaced by [0107](0107-an-expression-is-printed-as-the-sum-it-is.md))* |
| [0107](0107-an-expression-is-printed-as-the-sum-it-is.md) | An Expression is printed as the sum it is *(user-directed; a sum with a pipeline for an operand made a call by [0108](0108-a-preset-arrives-with-its-arithmetic-folded.md))* |
| [0108](0108-a-preset-arrives-with-its-arithmetic-folded.md) | A preset arrives with its arithmetic folded into Expressions *(user-directed; what it leaves alone narrowed by [0109](0109-the-expression-stands-for-the-small-maths-modules.md))* |
| [0109](0109-the-expression-stands-for-the-small-maths-modules.md) | The Expression stands for the small Maths modules *(user-directed)* |
| [0064](0064-a-pixel-runs-only-what-a-pixel-changes.md) | A pixel runs only what a pixel changes |
| [0074](0074-a-cell-is-a-plane-on-the-video-path.md) | A cell is a plane on the video path *(user-directed)* |
| [0075](0075-a-cycle-carries-its-own-delay.md) | A cycle carries its own delay *(user-directed)* |
| [0126](0126-a-bus-is-a-wire-with-no-cable.md) | A bus is a wire with no cable *(user-directed)* |
| [0174](0174-a-polyphonic-wire-is-lowered-once-per-voice.md) | A polyphonic wire is lowered once per voice *(user-directed)* |
| [0076](0076-the-processor-runs-a-program-as-il-once-it-is-built.md) | The processor runs a program as IL once it is built *(user-directed; its whole program emitted leg by leg by [0230](0230-the-sound-runs-in-legs-on-several-cores.md))* |
| [0230](0230-the-sound-runs-in-legs-on-several-cores.md) | The sound runs in legs on several cores *(user-directed)* |
| [0096](0096-an-op-nothing-reads-is-left-out.md) | An op nothing reads is left out *(user-directed)* |
| [0143](0143-a-module-a-sweep-reads-is-lowered-once-wherever-it-reads-the-same.md) | A module a sweep reads is lowered once wherever it reads the same |
| [0077](0077-the-picture-is-heard-only-through-a-scan.md) | The picture is heard only through a Scan *(user-directed; its aspect table's shell-export row retired by [0078](0078-export-leaves-the-shell-for-the-cli-that-already-writes-it.md); its Live-engine row amended by [0083](0083-the-live-engines-aspect-follows-the-preview.md))* |
| [0083](0083-the-live-engines-aspect-follows-the-preview.md) | The live engine's aspect follows the preview *(user-directed)* |
| [0084](0084-a-socket-with-nothing-to-dial-gets-no-knob.md) | A socket with nothing to dial gets no knob *(user-directed)* |

### The shell

| # | Decision |
|---|---|
| [0015](0015-avalonia-for-the-ui-shell.md) | Avalonia for the UI shell |
| [0016](0016-build-the-ui-in-c-sharp-without-xaml.md) | Build the UI in C#, without XAML |
| [0017](0017-draw-the-node-editor-in-one-control.md) | Draw the node editor in one custom control |
| [0018](0018-never-render-frames-on-the-ui-thread.md) | Never render frames on the UI thread |
| [0039](0039-one-window-class-across-a-file-per-region.md) | One window class, across a file per region *(superseded by [0148](0148-the-window-is-its-hubs-and-the-regions-around-them.md))* |
| [0044](0044-lay-patches-out-in-layers-not-with-springs.md) | Lay patches out in layers, not with springs *(user-directed; what becomes of a drawing too large for the canvas settled by [0092](0092-a-drawing-too-wide-for-the-canvas-shuts-a-box.md); runnable over a selection by [0110](0110-the-layout-can-be-given-the-selection-instead-of-the-patch.md))* |
| [0045](0045-what-is-copied-is-a-patch-file.md) | What is copied is a patch file *(user-directed)* |
| [0046](0046-the-module-list-is-a-gesture-not-a-panel.md) | The module list is a gesture, not a panel *(user-directed; a left-drag pan offered as a setting by [0182](0182-drag-to-pan-is-a-setting-that-trades-the-left-and-right-buttons.md); a Mac's scroll pans by [0217](0217-on-a-mac-a-scroll-pans-and-a-pinch-zooms.md))* |
| [0182](0182-drag-to-pan-is-a-setting-that-trades-the-left-and-right-buttons.md) | Drag to pan is a setting that trades the left and right buttons *(user-directed)* |
| [0217](0217-on-a-mac-a-scroll-pans-and-a-pinch-zooms.md) | On a Mac a scroll pans and a pinch zooms *(user-directed; a mouse wheel zooms by [0226](0226-on-a-mac-a-mouse-wheel-zooms-and-a-trackpad-pans.md))* |
| [0226](0226-on-a-mac-a-mouse-wheel-zooms-and-a-trackpad-pans.md) | On a Mac a mouse wheel zooms and a trackpad pans *(user-directed)* |
| [0070](0070-a-preset-declares-no-coordinates.md) | A preset declares no coordinates *(user-directed)* |
| [0071](0071-two-undo-stacks-and-which-one-a-press-lands-on.md) | Two undo stacks, and which one a press lands on |
| [0078](0078-export-leaves-the-shell-for-the-cli-that-already-writes-it.md) | Export leaves the shell for the CLI that already writes it *(user-directed; its Output-panel `Record…` row moved to the toolbar by [0080](0080-record-moves-to-the-toolbar-with-a-glyph-and-ctrl-r.md); playing without the editor is [0123](0123-a-third-program-plays-a-patch-and-writes-nothing.md))* |
| [0080](0080-record-moves-to-the-toolbar-with-a-glyph-and-ctrl-r.md) | Record moves to the toolbar, with a glyph and Ctrl+R *(user-directed; its Output-panel `Rewind` row moved to the toolbar by [0081](0081-rewind-moves-to-the-toolbar-beside-record.md); its press given a count-in by [0090](0090-a-take-is-counted-in-and-starts-at-zero.md))* |
| [0081](0081-rewind-moves-to-the-toolbar-beside-record.md) | Rewind moves to the toolbar, beside Record *(user-directed; every take does it first by [0090](0090-a-take-is-counted-in-and-starts-at-zero.md))* |
| [0164](0164-volume-is-on-the-toolbar-too.md) | Volume is on the toolbar too *(user-directed)* |
| [0082](0082-the-output-settings-move-to-the-settings-window.md) | The Output settings move to the settings window, and are kept *(user-directed; its next-launch latency made immediate by [0085](0085-a-sound-backend-declares-its-own-settings.md); kept in one file with every other setting by [0171](0171-every-setting-is-kept-in-one-file.md))* |
| [0220](0220-settings-tabs-are-grouped-by-what-they-change.md) | Settings tabs are grouped by what they change *(user-directed)* |
| [0171](0171-every-setting-is-kept-in-one-file.md) | Every setting is kept in one file *(user-directed)* |
| [0087](0087-the-assistant-moves-to-a-column-beside-the-patch.md) | The assistant moves to a column, beside the patch *(user-directed)* |
| [0090](0090-a-take-is-counted-in-and-starts-at-zero.md) | A take is counted in, and starts at zero *(user-directed; its fixed three seconds and unconditional rewind made settings by [0091](0091-how-a-take-begins-is-two-settings.md))* |
| [0091](0091-how-a-take-begins-is-two-settings.md) | How a take begins is two settings *(user-directed)* |
| [0092](0092-a-drawing-too-wide-for-the-canvas-shuts-a-box.md) | A drawing too wide for the canvas shuts a box, and one that cannot fit moves nothing *(user-directed)* |
| [0110](0110-the-layout-can-be-given-the-selection-instead-of-the-patch.md) | The layout can be given the selection instead of the patch *(user-directed)* |
| [0093](0093-a-startup-preset-is-a-graphics-setting.md) | A startup preset is a Graphics setting *(user-directed; its row moved to Files by an amendment)* |
| [0103](0103-unsaved-work-outlives-a-crash.md) | Unsaved work outlives a crash *(user-directed)* |
| [0111](0111-the-panels-actions-are-a-row-of-glyphs.md) | The panel's actions are a row of glyphs *(user-directed)* |
| [0116](0116-a-module-is-drawn-as-its-category-and-a-standout-as-itself.md) | A module is drawn as its category, and a standout as itself *(user-directed; the wash and the mark superseded by [0219](0219-the-editor-looks-like-an-instrument-on-the-bench.md))* |
| [0219](0219-the-editor-looks-like-an-instrument-on-the-bench.md) | The editor looks like an instrument on the bench *(user-directed)* |
| [0117](0117-a-module-switched-off-is-a-wire.md) | A module switched off is a wire *(user-directed)* |
| [0118](0118-a-plugin-paints-its-own-module-background.md) | A plugin paints its own module's background *(user-directed)* |
| [0121](0121-the-window-is-left-as-it-was-left.md) | The window is left as it was left *(user-directed)* |
| [0129](0129-full-screen-on-another-monitor-is-a-window-of-its-own.md) | Full screen on another monitor is a window of its own *(user-directed)* |
| [0122](0122-the-panel-wears-the-block-it-is-about.md) | The panel wears the block it is about *(user-directed; the face it borrows is [0116](0116-a-module-is-drawn-as-its-category-and-a-standout-as-itself.md))* |
| [0124](0124-what-two-shells-draw-with-is-a-project-of-its-own.md) | What two shells draw with is a project of its own *(user-directed)* |
| [0147](0147-a-socket-says-what-it-is-for-in-words-the-panel-and-the-assistant-share.md) | A socket says what it is for, in words the panel and the assistant share *(user-directed)* |
| [0148](0148-the-window-is-its-hubs-and-the-regions-around-them.md) | The window is its hubs and the regions around them *(user-directed; the layout and the keys handed to `EditorView` by [0162](0162-the-editor-runs-in-a-browser-with-the-picture-on-a-canvas-of-its-own.md))* |
| [0150](0150-the-editor-is-composed-in-a-container.md) | The editor and the viewer are each composed in a container *(user-directed)* |
| [0194](0194-the-editors-folders-stand-on-a-footing-that-names-no-feature.md) | The editor's folders stand on a footing that names no feature *(user-directed)* |
| [0149](0149-compact-modules-share-rows-and-tip-their-values.md) | Compact modules share rows and put their values in the tooltip *(user-directed)* |

### Sound

| # | Decision |
|---|---|
| [0022](0022-audio-and-video-are-two-sinks-over-one-patch.md) | Audio and video are two sinks over one patch |
| [0023](0023-oversample-the-audio-path.md) | Oversample the audio path rather than band-limiting modules *(2× and a setting by [0168](0168-the-sound-is-oversampled-2x-and-a-setting.md))* |
| [0168](0168-the-sound-is-oversampled-2x-and-a-setting.md) | The sound is oversampled 2× by default, and the factor is a setting *(user-directed)* |
| [0024](0024-audio-device-in-the-shell.md) | Sample generation in the engine, the audio device in the shell |
| [0178](0178-a-line-in-hears-the-microphone-while-the-sound-plays.md) | A Line In hears the microphone while the sound plays *(user-directed; opened for a Clock In on the heard beat too by [0246](0246-a-clock-in-follows-the-beat-the-line-in-hears.md))* |
| [0027](0027-delay-lines-give-the-audio-path-a-memory.md) | Delay lines give the audio path a memory *(user-directed)* |
| [0029](0029-linux-sound-through-alsa.md) | Linux sound through ALSA, on a thread of our own |
| [0190](0190-linux-sound-goes-through-jackd-when-one-is-running.md) | Linux sound goes through jackd when one is running |
| [0191](0191-the-sound-tab-picks-the-backend-where-more-than-one-can-play.md) | The Sound tab picks the backend where more than one can play |
| [0192](0192-windows-sound-plays-through-asio-when-it-is-picked.md) | Windows sound plays through ASIO when it is picked *(user-directed)* |
| [0030](0030-oscillators-accumulate-their-phase.md) | Oscillators accumulate their phase on the audio path |
| [0036](0036-export-video-as-motion-jpeg-in-an-avi.md) | Export video as Motion JPEG in an AVI *(user-directed; demoted to the fallback by [0089](0089-ffmpeg-encodes-what-it-can-and-the-avi-is-the-fallback.md))* |
| [0089](0089-ffmpeg-encodes-what-it-can-and-the-avi-is-the-fallback.md) | ffmpeg encodes what it can, and the AVI is the fallback *(user-directed)* |
| [0154](0154-an-mp3-sample-is-read-by-ffmpeg.md) | An MP3 sample is read by ffmpeg *(user-directed)* |
| [0049](0049-record-the-gpu-frame-not-the-interpreter.md) | Record the GPU frame, not the interpreter *(user-directed)* |
| [0038](0038-a-sequencers-notes-are-a-list-on-the-node.md) | A sequencer's notes are a list on the node *(user-directed)* |
| [0153](0153-an-arrangement-is-a-grid-of-parts-on-the-node.md) | An Arrangement is a grid of parts on the node *(user-directed; chaining added by [0227](0227-arrangements-chain-by-handing-on-their-parts.md))* |
| [0227](0227-arrangements-chain-by-handing-on-their-parts.md) | Arrangements chain by handing on their parts *(user-directed)* |
| [0229](0229-a-patch-has-one-song-shown-in-the-sequence-pane.md) | A patch has one Song, shown in the Sequence pane *(user-directed)* |
| [0037](0037-one-output-block-that-every-patch-has.md) | One Output block, which every patch has *(user-directed; its `gain` socket renamed `volume` by [0079](0079-the-gain-knob-becomes-volume-and-nought-is-off.md); its picture settings moved to the settings window by [0082](0082-the-output-settings-move-to-the-settings-window.md))* |
| [0041](0041-a-plugin-can-hold-state-without-a-new-opcode.md) | A plugin can hold state without a new opcode *(user-directed; the filter itself, and five more like it, moved into the engine by [0128](0128-filter-random-slew-drive-delay-and-reverb-are-the-engines-own.md))* |
| [0042](0042-the-clock-and-the-memory-flag-belong-to-the-emitter.md) | The clock and the memory flag belong to the emitter |
| [0079](0079-the-gain-knob-becomes-volume-and-nought-is-off.md) | The gain knob becomes Volume, and nought is off *(user-directed)* |
| [0100](0100-mastering-is-a-plugin-of-stateful-primitives.md) | Mastering is a plugin of stateful primitives *(user-directed)* |
| [0101](0101-a-one-knob-maximizer-is-a-module-of-its-own.md) | A one-knob maximizer is a module of its own *(user-directed)* |
| [0125](0125-a-duck-is-a-sidechain-with-the-depth-on-a-knob.md) | A Duck is a sidechain with the depth on a knob *(user-directed)* |
| [0239](0239-hits-hears-the-drums-as-three-gates.md) | Hits hears the drums as three gates *(user-directed)* |
| [0128](0128-filter-random-slew-drive-delay-and-reverb-are-the-engines-own.md) | Filter, Random, Slew, Drive, Delay and Reverb are the engine's own *(user-directed)* |
| [0142](0142-figures-is-three-modules-that-are-each-a-picture-and-a-sound.md) | Figures is three modules that are each a picture and a sound *(user-directed)* |
| [0146](0146-fractals-is-three-modules-about-one-point-c.md) | Fractals is three modules about one point c *(user-directed)* |
| [0152](0152-easy-is-a-synth-and-a-drum-that-cannot-be-set-wrong.md) | Easy is a synth and a drum that cannot be set wrong *(user-directed)* |

### Boundaries

| # | Decision |
|---|---|
| [0019](0019-no-third-party-dependencies-in-the-engine.md) | No third-party dependencies in the engine *(read as being about dependencies rather than about programs by [0089](0089-ffmpeg-encodes-what-it-can-and-the-avi-is-the-fallback.md))* |
| [0020](0020-json-patch-files-keyed-by-string-type-ids.md) | JSON patch files keyed by string type IDs |
| [0060](0060-a-bundle-is-a-patch-and-what-it-names.md) | A bundle is a patch and what it names *(user-directed)* |
| [0131](0131-shared-presets-live-on-a-site-that-only-reads-its-media.md) | Shared presets live on a site that only reads its media *(user-directed)* |
| [0136](0136-a-letter-goes-to-the-author-through-the-preset-site.md) | A letter goes to the author through the preset site *(user-directed)* |
| [0138](0138-the-preset-site-starts-with-presets-kept-as-files.md) | The preset site starts with presets kept as files *(user-directed)* |
| [0151](0151-a-built-preset-carries-its-files-in-its-assembly.md) | A built preset carries its files in its assembly *(user-directed)* |
| [0141](0141-the-preset-site-starts-with-a-plugin-its-build-packs-and-the-release-key-signs.md) | The preset site starts with a plugin its build packs and the release key signs *(user-directed)* |
| [0175](0175-the-preset-site-is-a-worker-and-github-reads-what-is-submitted.md) | The preset site is a Worker, and GitHub reads what is submitted *(user-directed)* |
| [0176](0176-the-preset-site-lives-at-flybackmodular-app-alone.md) | The preset site lives at flybackmodular.app alone *(user-directed)* |
| [0177](0177-the-net-site-is-gone.md) | The .NET site is gone *(user-directed)* |
| [0222](0222-the-website-is-built-by-hugo-from-one-layout.md) | The website is built by Hugo from one layout *(user-directed)* |
| [0025](0025-platform-io-behind-loadable-plugins.md) | Platform I/O behind plugins loaded at run time |
| [0026](0026-modules-from-plugins-with-provenance-in-the-file.md) | Modules may come from plugins, and the file records which *(user-directed)* |
| [0028](0028-publish-one-platform-at-a-time.md) | Publish one platform at a time, with only that platform's plugins |
| [0063](0063-one-plugin-per-platform-for-sound-and-midi.md) | One plugin per platform, carrying its sound and its MIDI *(user-directed)* |
| [0240](0240-a-plugin-can-send-the-picture-to-another-program.md) | A plugin can send the picture to another program *(user-directed)* |
| [0102](0102-a-plugin-is-compiled-against-a-contract-with-a-version-of-its-own.md) | A plugin is compiled against a contract with a version of its own *(user-directed)* |
| [0132](0132-a-plugin-package-says-what-it-is-and-installs-only-when-asked.md) | A plugin package says what it is, and installs only when asked *(user-directed)* |
| [0134](0134-a-plugin-declares-its-modules-and-is-refused-for-one-it-did-not.md) | A plugin declares its modules, and is refused for one it did not *(user-directed)* |
| [0133](0133-a-shared-plugin-is-unpublished-until-the-admin-publishes-it.md) | A shared plugin is unpublished until the admin publishes it *(user-directed)* |
| [0135](0135-a-patch-that-names-a-plugin-you-do-not-have-offers-it.md) | A patch that names a plugin you do not have offers it *(user-directed)* |
| [0158](0158-a-plugin-loads-only-once-somebody-said-yes-and-never-holds-a-key.md) | A plugin loads only once somebody said yes, and never holds a key *(user-directed; the secret store grant removed by [0233](0233-secret-stores-are-built-in.md))* |
| [0033](0033-patches-authored-by-an-agent-behind-the-plugin-boundary.md) | Patches may be authored by an agent, behind the plugin boundary *(user-directed; its all-or-nothing prose budget replaced by [0098](0098-the-briefing-has-a-budget-and-a-list-that-outranks-it.md), the plugin boundary by [0231](0231-assistants-are-built-in-not-plugins.md))* |
| [0034](0034-settings-in-a-file-the-key-in-the-operating-system.md) | Settings in a file, the key in the operating system's store *(user-directed; the file made the one every setting shares by [0171](0171-every-setting-is-kept-in-one-file.md), the stores built in by [0233](0233-secret-stores-are-built-in.md))* |
| [0088](0088-a-release-installs-itself-at-the-next-start.md) | A release installs itself at the next start, if its signature says it is ours *(user-directed)* |
| [0127](0127-the-person-chooses-what-opens-a-flyback-file.md) | The person chooses what opens a Flyback file *(user-directed)* |
| [0120](0120-every-change-passes-the-gate-a-release-passes.md) | Every change passes the gate a release passes |
| [0193](0193-the-pages-are-checked-in-a-headless-chromium-the-gate-carries.md) | The pages are checked in a headless Chromium the gate carries |
| [0195](0195-ci-runs-on-githubs-runners-on-every-os-self-hosted-by-hand.md) | CI runs on GitHub's runners on every OS; the self-hosted ones are by hand *(user-directed; superseded by [0212](0212-macos-runs-on-every-push-the-device-and-measuring-runs-daily.md))* |
| [0198](0198-a-release-ships-the-android-editor-as-an-apk-signed-with-the-release-key.md) | A release ships the Android editor as an APK signed with the release key *(user-directed)* |
| [0197](0197-dependabot-updates-arrive-as-one-pull-request-and-merge-when-build-passes.md) | Dependabot's updates arrive as one pull request and merge when Build passes *(user-directed; what follows a bot's Build corrected by [0244](0244-ci-restarts-a-job-github-dropped-and-a-bots-build-starts-what-follows-it.md))* |
| [0199](0199-the-microsoft-store-gets-an-msix-the-store-signs-and-updates.md) | The Microsoft Store gets an MSIX the Store signs and updates *(user-directed)* |
| [0200](0200-macos-runs-by-hand-and-before-a-release.md) | macOS runs by hand and before a release, not on every push *(user-directed; superseded by [0212](0212-macos-runs-on-every-push-the-device-and-measuring-runs-daily.md))* |
| [0212](0212-macos-runs-on-every-push-the-device-and-measuring-runs-daily.md) | macOS runs on every push; the device runs and the measuring run daily; no self-hosted runners *(user-directed)* |
| [0244](0244-ci-restarts-a-job-github-dropped-and-a-bots-build-starts-what-follows-it.md) | CI restarts a job GitHub dropped, and a bot's Build starts what follows it *(user-directed)* |
| [0196](0196-a-tutorial-step-is-a-patch-the-editor-checks-against.md) | A tutorial step is a patch the editor checks against |
| [0094](0094-a-run-says-what-it-played-and-nothing-about-who-played-it.md) | A run says what it played, and nothing about who played it *(user-directed; two more events and a wait at the end added by [0103](0103-a-run-says-how-it-ended-in-bands.md))* |
| [0103](0103-a-run-says-how-it-ended-in-bands.md) | A run says how it ended, in bands *(user-directed; the modules picked and more of the editor added 2026-09-28)* |
| [0047](0047-the-agent-may-listen-where-the-model-can.md) | The agent gets an ear, which is a second model *(user-directed)* |
| [0066](0066-a-second-wire-format-so-one-model-can-hear.md) | A second wire format, so one model can hear what it built *(user-directed)* |
| [0069](0069-an-assistant-declares-its-own-settings.md) | An assistant declares its own settings *(user-directed; its field vocabulary shared with every plugin by [0085](0085-a-sound-backend-declares-its-own-settings.md))* |
| [0085](0085-a-sound-backend-declares-its-own-settings.md) | A sound backend declares its own settings *(user-directed; the backend itself picked by [0191](0191-the-sound-tab-picks-the-backend-where-more-than-one-can-play.md))* |
| [0072](0072-a-conversation-is-saved-with-the-patch-it-is-about.md) | A conversation is saved with the patch it is about *(user-directed)* |
| [0098](0098-the-briefing-has-a-budget-and-a-list-that-outranks-it.md) | The briefing has a budget, and a list that outranks it *(user-directed; its default raised to 100,000 by [0101](0101-a-one-knob-maximizer-is-a-module-of-its-own.md))* |
| [0113](0113-the-workbench-does-not-limit-how-large-a-patch-is.md) | The workbench does not limit how large a patch is *(user-directed)* |
| [0115](0115-the-assistant-may-read-the-presets.md) | The assistant may read the presets *(user-directed)* |
| [0156](0156-a-conversation-follows-its-patch-while-the-modules-and-wires-hold.md) | A conversation follows its patch while the modules and wires hold *(user-directed)* |
| [0159](0159-a-turn-pays-only-for-what-is-new.md) | A turn pays only for what is new *(user-directed)* |
| [0180](0180-a-conversation-is-bounded-by-how-large-it-has-grown.md) | A conversation is bounded by how large it has grown *(user-directed)* |
| [0161](0161-a-turn-is-the-hosts-and-a-provider-writes-only-its-format.md) | A turn is the host's, and a provider writes only its format *(user-directed)* |
| [0169](0169-the-hosts-side-of-a-conversation-is-a-project-of-its-own.md) | The host's side of a conversation is a project of its own *(user-directed)* |
| [0172](0172-claude-code-is-an-assistant-by-running-the-program-the-person-signed-in.md) | Claude Code is an assistant by running the program the person signed in *(user-directed; superseded by [0201](0201-claude-code-is-not-an-assistant-until-anthropic-says-it-may-be.md))* |
| [0173](0173-codex-is-an-assistant-the-same-way-and-gemini-is-not.md) | Codex is an assistant the same way, and Gemini is not *(user-directed; superseded by [0228](0228-codex-drives-the-editor-over-mcp-and-has-no-plugin.md))* |
| [0201](0201-claude-code-is-not-an-assistant-until-anthropic-says-it-may-be.md) | Claude Code is not an assistant until Anthropic says it may be *(user-directed)* |
| [0202](0202-a-coding-assistant-the-person-runs-edits-the-open-patch-over-mcp.md) | A coding assistant the person runs edits the open patch over MCP *(user-directed; its tools changed by [0210](0210-the-assistant-edits-the-patchs-text.md))* |
| [0228](0228-codex-drives-the-editor-over-mcp-and-has-no-plugin.md) | Codex drives the editor over MCP and has no plugin *(user-directed)* |
| [0231](0231-assistants-are-built-in-not-plugins.md) | Assistants are built in, not plugins *(user-directed)* |
| [0210](0210-the-assistant-edits-the-patchs-text.md) | The assistant edits the patch's text *(user-directed)* |
| [0186](0186-a-decision-model-answers-typed-questions-behind-the-plugin-boundary.md) | A decision model answers typed questions behind the plugin boundary *(user-directed; the plugin boundary superseded by [0232](0232-decision-models-are-built-in-and-the-keyed-client-leaves-the-contract.md))* |
| [0232](0232-decision-models-are-built-in-and-the-keyed-client-leaves-the-contract.md) | Decision models are built in, and the keyed client leaves the contract *(user-directed)* |
| [0233](0233-secret-stores-are-built-in.md) | Secret stores are built in *(user-directed)* |
| [0188](0188-what-every-host-reads-is-a-project-of-its-own.md) | What every host reads is a project of its own *(user-directed)* |
| [0206](0206-the-gate-has-a-ten-minute-time-budget.md) | The gate has a ten-minute time budget *(user-directed)* |
| [0207](0207-mutation-testing-plants-bugs-in-each-commits-diff.md) | Mutation testing plants bugs in each commit's diff *(user-directed)* |
