# Flyback glossary

One word for each thing, and the same word everywhere a person reads: the UI,
the site, the docs, ADRs, comments, test names and commit messages.

- **Say** is the word. Use it in prose, whatever the code calls the thing.
- **Code** is the name in source. Where it differs from **Say**, it differs
  because it is part of the plugin contract or the file format, and renaming it
  would break a plugin or a saved patch. A comment on it still uses **Say**.
- **Not** lists words that must not stand for the thing. Some of them mean
  something else here, and that is the reason.

The words come from the instrument rather than the framework, so a person who
has patched a hardware synthesizer should already know most of them.

- [The patch](#the-patch)
- [Picture and sound](#picture-and-sound)
- [Inside a program](#inside-a-program)
- [The editor](#the-editor)
- [Playing and recording](#playing-and-recording)
- [Files](#files)
- [Plugins](#plugins)
- [The text language](#the-text-language)
- [Spelling](#spelling)

---

## The patch

| Say | Means | Code | Not |
|---|---|---|---|
| **patch** | Everything a person builds: modules, wires, groups and the knob panel. One patch makes one picture and one sound. | `Patch` | graph, project, program |
| **module** | One thing on the canvas: a Sine, an Add, the Output. Both the kind and the one placed in a patch are "a module". | `NodeDef` (the kind), `NodeInstance` (one in a patch) | node, unit, component, block (but see [block](#the-editor)) |
| **type id** | A module kind's permanent name: `category.name` for a built-in, `<provider id>.name` for a plugin's. Never changes once shipped, because saved patches name it. | `TypeId` | id alone, where a module's instance id could be meant |
| **name** | What a module is called on the canvas. Its kind's name until renamed; renaming never touches the type id. | `NodeDef.Name`, `NodeInstance.Name` | label, title |
| **category** | The family a module is listed and drawn under: Sources, Oscillators, Math, Output and the rest. | `ModuleCategories` | family, section, group |
| **catalog** | Every module this run knows: the built-ins plus what plugins added. | `NodeCatalog` (built-ins), `ModuleCatalog` (the whole set) | catalogue |
| **socket** | An input or an output on a module. | `PortSpec`, `PortKind`, a port index | port, jack, pin, inlet, outlet |
| **input**, **output** | The two kinds of socket. | `Inputs`, `Outputs` | — |
| **description** | What a module is for and how its sockets work together. It heads the inspector and follows the module in the assistant's briefing. | `NodeDef.Description` | summary, blurb |
| **help** | What one socket is for, in words that stand alone: the tip on its row in the inspector, and the line after its name the assistant reads. | `PortSpec.Help` | tooltip (that is where it shows), hint, doc |
| **standard socket** | A socket that means the same on every module, described once: `x`, `freq`, `mix` and the rest, and every domain input. A socket opts in with `Standard = true`, and asking for a name with no standard is refused. | `SocketHelp` | common port, default help |
| **Output** | The one module every patch has. Its `color` goes to the screen; its `left`, `right` and `volume` go to the speakers. Capitalized, because it is a module's name. | type id `output` | output block, master, sink (see [sink](#picture-and-sound)) |
| **wire** | Joins an output socket to an input socket. | `Connection` | connection, cable, edge, link, patch cord |
| **knob** | The value an input socket holds when nothing is wired into it, dialed on the canvas and in the inspector. | `InputValues`; its starting value is `PortSpec.Default` | parameter, param, setting, value alone |
| **well** | The box at the right of an unwired input's row that holds its knob's value over a level line, dragged up or down to turn it. | `ValueWell` | slider, field, value box |
| **normalled** | An input with no wire that still carries a signal: from a hidden module such as `time`, or from an earlier input, as the Output's `right` carries `left`. | `NormalledTo`, `NormalledFrom` | normaled, default-connected |
| **switched off** | A module that passes its first input straight through, as if it were a wire. | `Off` | bypassed, muted, disabled |
| **group** | A named set of modules drawn as one box. | `NodeGroup` | subgraph, macro |
| **box** | A group as it is drawn: open, showing its modules, or shut, drawn as one. | — | frame, container |
| **bus** | A named connection between a Send and every Receive that shares its name: a wire with no line drawn. | `Buses` | channel, send (the module is the Send) |
| **Expression** | The module that computes a typed formula over four inputs. Arithmetic in the text language and in presets arrives as one. | type id `math.expression` | formula module |
| **what a module carries** | Anything a module holds that is not a knob: a sequencer's steps, a quantizer's scale, an Arrangement's parts, a Sample's file, a plugin's fields. Named by what it is ("its scale", "its file") wherever possible. | `NodeExtra`, `NodeInstance.State` | extra, state, payload |
| **part**, **section** | An Arrangement's or the Song's rows and columns: a part is one thing brought in and out, a section one stretch of the piece. | `PartLevel`, `ArrangementExtra`, `SongPart` | track, lane, scene |
| **the Song**, **Sequence pane** | The patch's one sequence of named parts, each looping at its own length, and the pane under the canvas that shows it. | `SongModule`, `SongExtra`, `SequencePane` | timeline, arranger |
| **field** | One thing a plugin's module carries, edited in the inspector. | `ExtraField` | property, attribute |
| **preset** | A patch that ships with Flyback or with a plugin, picked from the gallery. | `PatchPreset`, `Presets` | example, template, demo |
| **shared preset** | A preset from the preset site rather than from Flyback. | `PresetSite` | community preset, online preset |
| **kept** shared preset | A shared preset opened before, kept on this machine with its file, its still and everything the site said of it, to list and open while the site does not answer. | `KeptSharedPresets`, `KeptPreset` | cached, offline copy |

## Picture and sound

The code says video and audio; prose says picture and sound. "Video" is right
only for a file format, and "audio" only where a platform or a device API is
meant.

| Say | Means | Code | Not |
|---|---|---|---|
| **picture** | What the screen shows. | "video" in identifiers: `CompileForVideo`, `SynthRenderer` | video, image, visuals, graphics |
| **sound** | What the speakers play. | "audio" in identifiers: `CompileForAudio`, `AudioRenderer` | audio (in UI and prose) |
| **the screen**, **the speakers** | Where the picture and the sound go: the two ends a patch is compiled for. | — | display, monitor (those are hardware the window sits on) |
| **sink** | The screen or the speakers, from the compiler's side. An engineering word; the UI never says it. | — | output, destination |
| **preview** | The live picture in the editor's window. | `PreviewHost`, `IPreviewSurface` | viewer, monitor, canvas |
| **live patching** | The patch drawn over a full-screen picture, as whichever of modules or text owns it, and edited there, for playing it in front of people. | `LivePatching` | performance mode, overlay |
| **Scope**, **Analyzer** | The two meters: what the speakers played over time, and its spectrum. | type ids `ScopeTypeId`, `AnalyzerTypeId` | oscilloscope, spectrum view |
| **Beam** | The X-Y display: what the speakers played on two inputs, drawn against each other as a beam on phosphor. | `BeamTypeId` | oscilloscope, XY scope, vectorscope |
| **Path**, **drawing** | The Drawings plugin's module that plays a drawing as sound, and the SVG, OBJ or PNG it plays, read as one closed path. | `PathModule`, `DrawingExtra`, `LoadedShape` | vector, model (for an SVG or a PNG) |
| **Measure**, **measurement** | Running the patch offline for a few seconds and saying what each output carried; one output's value or range and rate is a measurement. | `Measurements`, `Measurement` | debug, watch, reading (a knob's display), survey |
| **Plot** | The Picture plugin's module that draws a pitch function across beats as a curve in the picture, with a dot at now. | `PlotModule` | lane, piano roll |
| **Probe**, **Scan** | A module that reads a signal across a domain it substitutes, and a Probe read backwards, which is how a picture is heard. | `ProbeTypeId`, `ScanTypeId` | — |
| **voice** | One of the notes MIDI plays at once, and the copy of a chain that plays it down a polyphonic wire. | `MidiVoice`; `EmitContext.Voice` | channel, note, lane |
| **polyphonic wire** | A wire carrying one signal per voice, so one chain plays a chord. Every module it reaches runs once per voice until a Merge or the Output adds the voices into one. | `VoiceCounts` | poly cable, multichannel wire, bus |
| **live value** | A panel knob, a MIDI voice or a meter reading, which the program reads without being rebuilt. | `LiveValues` | parameter |
| **sample** | One value of sound at one instant. A sound file is a **sound file**, and the module that plays one is a **Sample**. | `ISampleLibrary` holds the files | sample for the file |

## Inside a program

Engineering words. They appear in docs, ADRs and comments, not in the UI.

| Say | Means | Code | Not |
|---|---|---|---|
| **program** | What a patch compiles to: one for the screen and one for the speakers. | `CompiledPatch` | patch, shader, script |
| **compile**, **rebuild** | Turning a patch into its programs, on every edit. | `PatchCompiler` | build (that is the text language's word, below) |
| **op**, **opcode** | One instruction of a program, and which instruction it is. | `Op`, `OpCode` | instruction, node |
| **register**, **slot** | A number a program holds; a register or three of them holding one value. | `Slot` | variable |
| **backend** | What runs a program: the interpreter (which is the specification), IL, or GLSL. | `CompiledPatch.Evaluate`, `IlProgram`, `GlslEmitter` | engine, runtime |
| **evaluation** | One run of a program: one pixel, or one sound sample at four times the rate. | — | tick, step |
| **frame** | One whole picture. | — | image |
| **stage** | When an op needs rerunning: once a frame, once a row, or once a pixel. | `FramePlan` | pass, phase |
| **domain** | The input a module is read across, such as `x` for an oscillator. | `PortSpec.Domain` | — |
| **delay line**, **cell**, **plane** | What a program remembers: a ring of past samples, one remembered number, one number per pixel. | `DelayState`, `PlaneState` | buffer, memory alone |
| **cycle** | A loop of wires, which carries one evaluation's delay. | `Cycles` | feedback (that is the Feedback module) |
| **leg** | A run of a sound's ops that one core works through while another runs the run after it. | `SoundLegs` | thread, chunk, shard |
| **knot** | Ops that one evaluation ties to the next, which a cut between legs never separates. | — | cycle (that is a loop of wires) |
| **relay** | One renderer's legs running on several cores, each handing on to the next. | `SoundRelay` | pipeline, pool |

## The editor

| Say | Means | Code | Not |
|---|---|---|---|
| **the editor** | The window a patch is built in, and the program that opens it. | `MainWindow`, `Flyback.exe` | the app (except for the whole product), the node editor (except as the type's name) |
| **Store copy** | Flyback installed from the Microsoft Store as an MSIX package, listed as Flyback Modular: read-only, updated by the Store, its installed plugins kept under the data folder. | `StoreCopy` | Store app, packaged app, UWP app |
| **canvas** | Where modules and wires are drawn. | `NodeEditor` | graph, board, workspace, node editor |
| **block** | A module as it is drawn: its face, header and mark. Only for the drawing. | `ModulePlate`, `ModuleWash` | block for the module in any other sense |
| **standout** | A module drawn as itself rather than as its category. | — | — |
| **skin** | A plugin's own drawing of its module. | `ModuleSkin` | theme |
| **color scheme** | The grounds, text, accent and warning the editor is drawn in, chosen in Settings, Canvas, Colors: a shipped one or a file in the schemes folder. | `Scheme`, `SchemeFile`, `SchemeLibrary` | theme, skin, palette |
| **inspector** | The panel that shows and edits what is selected. | `Inspector` | properties, sidebar |
| **palette** | The module list that opens on right-click or Space. | `ModulePalette` | module list, menu, browser |
| **tutorial** | A lesson in the editor's left column: a preset to start on and steps, each checked against the patch as it is edited. The videos on the site are tutorials too. | `Tutorial`, `TutorialPanel` | lesson, walkthrough, guide, onboarding |
| **step** | One thing a tutorial asks for, with the patch that shows it done (its goal). | `TutorialStep`, `TutorialStep.Goal` | task, lesson |
| **knob panel** | The row of panel knobs, turned by hand or from a MIDI controller. | `ControlsPanel` | controls panel, mixer |
| **panel knob** | A knob on the knob panel. It moves every socket linked to it, and a MIDI controller can be learned for it. | `PatchControl`, `Patch.Controls` | control, macro, fader |
| **switch** | A panel knob played as off or on: a click or a press flips it, and it stays. | `ControlKind.Switch`, `PanelSwitch` | toggle |
| **button** | A panel knob that is on only while it is held, on screen or on a controller. | `ControlKind.Button` | momentary, gate (a socket) |
| **latching** | A controller button that holds itself down, sending on at one press and off at the next. | `MidiBinding.Latching` | toggle mode |
| **link** | A socket following a panel knob over a range. | `ControlLink` | binding, mapping |
| **randomize** | Send every panel knob not held somewhere new, gliding there; **back** returns them. A **held** knob sits it out. | `KnobRandomizer`, `PatchControl.Held` | shuffle, dice, roll, locked |
| **text view** | The patch as text, over the canvas. | `SourceView` | code view, source view, editor |
| **the document** | Whichever of the canvas and the text owns the patch, decided by the file that was opened. | `Document` | — |
| **notice** | A fact one part of the editor announces, which any part may react to by declaring it. | `Flyback.Editor.Notices`, `IReactTo<T>`, `Reactions` | event (that is a control talking to its owner), message, signal |
| **assistant** | The AI that edits a patch through the workbench, in a column beside it. | `IPatchAssistant`, `AssistantPanel` | agent (that is the one building Flyback), AI, copilot, bot |
| **decision model** | What answers typed questions about some text with a probability rather than with prose. | `IDecisionModel`, `Decisions` | classifier, System One, oracle, judge |
| **question**, **answer** | What a decision model is asked, of three kinds: a **choice** of options, a **score** on a scale, a **yes-no**; and what it says back, with a **confidence**. | `Question`, `Answer`; the wire spells yes-no `noul` | prompt, label, prediction |
| **workbench** | Everything an assistant may do to a patch, and its limits. | `PatchWorkbench` | tools |
| **conversation** | What was said to an assistant, saved with the patch it is about. | — | chat, thread, session |
| **Settings** | The settings window and its sections: Picture, Full screen, Sound, Recording, Playing, Canvas, Files, Assistant, Decisions, Privacy. | `MainWindow` builds it | preferences, options |

## Playing and recording

| Say | Means | Code | Not |
|---|---|---|---|
| **the viewer** | `flyback-viewer`: plays a patch, picture and sound, and writes nothing. | `Flyback.Viewer.Desktop`; its transport is `ViewerPlayer` | player (a Sample is the only player) |
| **the web viewer** | The viewer in a browser: the engine compiled to WebAssembly behind a page. | `Flyback.Viewer.Web`; the page's door is `WebExports` | web player, web app |
| **transport** | Play, pause and rewind. | `Transport`, shared by `Playback` and `ViewerPlayer` | — |
| **rewind** | Take the patch back to zero seconds, in the picture and the sound. | — | reset, restart |
| **sound input** | The microphone or line input the machine hears, which a Line In plays. Opened only while a playing patch holds a Line In or follows the heard beat. | `IAudioInput`, `IAudioCapture`, `LineIn` | audio in, mic input; capture (a take is a recording) |
| **Ableton Link session** | The apps on one network keeping one tempo and one beat over Ableton's Link protocol. A Clock In can follow it; Flyback joins only while a playing patch does. | `MidiSources.Ableton`, `AbletonSession`, `AbletonHub` | link (a socket following a knob), sync, network clock |
| **heard beat** | The beat Flyback finds in the music the sound input hears, kick or none. A Clock In follows it as it does an instrument; `flyback-cli beats` finds it in a file. | `MidiSources.LineIn`, `HeardBeat` | beat tracker, tempo detection, beat detection (a hit is what Hits detects) |
| **Beat Follow** | The module that hears a tempo and a beat in a gate of hits, such as a kick the sound input hears, and keeps the beat through a break. | `BeatFollowModule`, type id `seq.follow` | beat tracker, tempo detector, tap tempo (a tap is only one gate it can follow) |
| **record**, **take** | Recording the patch live from the editor (Ctrl+R), and the file one recording makes. | `Takes`, `LiveRecorder` | capture, clip |
| **render** | Writing a patch to a file from the command line, exactly and at any speed. | `RenderCommand` | export (except as the menu's word for it), record |
| **still**, **clip** | What a render writes: one picture, or picture and sound over a length of time. | — | screenshot, video |

## Files

| Say | Means | Code | Not |
|---|---|---|---|
| **patch file** | `.fbk`: the patch as JSON. | `PatchIO` | document (unless the document is meant), project file |
| **bundle** | `.fbkb`: a patch file with the sound files and pictures it names, and optionally its conversation. | `PatchBundle` | archive, package |
| **text** | `.fbks`: the patch written in the Flyback language. | `PatchLanguage` | script, source |
| **module pack**, **pack** | A text opening with a `pack` line, whose `module` defs a patch places by id, as a plugin's. | `PackHeader`, `PackModule`, `PackModules` | plugin (a pack holds no code), library, bundle |
| **plugin package** | `.fbkp`: a signed plugin, ready to install. | `PluginPackage` | bundle |
| **library folder** | The folder set under Settings → Files where a sound file or picture a patch names is looked for when it is not beside the patch. | `OutputSettings.Library`, `SampleLibrary.Library` | search path, assets folder |
| **recovery** | The snapshot of unsaved work each window keeps, reopened after a crash. | `Recovery` | autosave, backup |

## Plugins

| Say | Means | Code | Not |
|---|---|---|---|
| **plugin** | A folder under `plugins/` holding one class that registers modules, presets, or sound or MIDI backends. | `IFlybackPlugin` | extension, add-on |
| **provider**, **provider id** | Who a plugin's modules belong to, and the prefix of their type ids. | `ModuleProvider` | vendor, namespace |
| **contract** | What a plugin is compiled against, with a version of its own. | `PluginContractVersion` in Directory.Build.props | API alone, SDK |
| **plugin problem** | A plugin, or a part of one, that was refused, and why. | `PluginProblem` | error, failure |
| **allowed** | A plugin folder somebody said yes to, by installing its package or with `flyback-cli plugin allow`, as its files stood then. | `PluginAllowances`, `PluginTrust` | trusted, whitelisted, approved |
| **plugin site**, **preset site** | Where shared plugins and shared presets are published and found. | `PluginSite`, `PresetSite` | store, marketplace, repository |
| **letter** | What somebody writes to Flyback's author from the status bar, and the site takes. | `SiteLetters`, the worker's `letters.ts` | feedback (that is the Feedback module), comment, ticket |

## The text language

Its own words are in [language.md](language.md); these are the ones that meet
the rest of Flyback.

| Say | Means | Code | Not |
|---|---|---|---|
| **short name** | A module's name in text: the last segment of its type id. | — | alias |
| **binding** | `let NAME = …`: a name given to a module. | `let` | variable |
| **pipe** | `a \|> b`: `a` into `b`'s `in`, its only socket, its leading `x` and `y`, its one color socket for a color, or the socket written `_`. | `\|>` | chain |
| **placeholder** | `_` as an argument, `adsr(gate: _)`: the socket a pipe lands on. | `_` | hole, wildcard |
| **def** | A subgraph with holes in it, written once and used many times. Exists only in text; building it leaves modules, each outermost call shut in a group of its own. | `def` | function, group (a group is on the canvas) |
| **build** | Text into a patch. Exact. | `Binder.Build` | compile (that is a patch into programs), parse |
| **print** | A patch into text. Lossy on purpose. | `PatchPrinter` | export, serialize |

## Spelling

American, in every surface. The ones this repo gets wrong most:

| Say | Not |
|---|---|
| catalog | catalogue |
| center, centered | centre, centred |
| gray | grey |
| quantize, quantizer | quantise, quantiser |
| math | maths |
| color | colour |
| canceled | cancelled |
| zero | nought |

Two exceptions. **Normalled** is the synthesizer term of art, so it keeps its
double *l*. And a shipped **type id** keeps its spelling forever
(`audio.quantiser`), because saved patches name it: its display name moves,
the id does not.
