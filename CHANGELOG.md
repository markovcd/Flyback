# Changelog

## Unreleased

### Modules

### Presets

### Assistant

### Editor

### Viewer

### Command line

### Installing

### Performance

### Fixes

## 0.16.0 — 2027-01-01

44 commits since 0.15.0.

### Modules

- Clock In can follow the beat in the music the Line In hears, with or without a kick: pick "The beat the Line In hears".
- Settings on the Voice, Picture, Easy and Plate modules show shorter choices, such as "4" for "4 octaves". Saved patches keep what they chose.

### Assistant

- A program that gives up while it is still connecting to the editor no longer keeps other programs from driving it.

### Editor

- On a Mac, the Syphon plugin from the preset site shares the picture with VJ software on the same Mac as a Syphon source, with nothing else to install: pick Syphon under Settings → Send.
- A module pack's inputs can be notes, times, whole numbers and colors, or follow the clock or a coordinate. Its outputs can have a range or a color, and a module can be for the sound or the picture only.
- Four more tutorials: A drum machine, Switches and buttons, Ring a bell, and Fly down a tunnel.

### Command line

- Added `flyback-cli beats`: the tempo of a sound file and when each beat in it falls.

### Performance

- The picture skips work that modules such as the Phaser do only for the sound, and loops inside pack modules cost less.

### Fixes

- A sound or picture that passes through more than 128 modules in a row plays and draws, where it came out as 0.
- A minus before a note or a time, `rise: -100ms`, is refused in the text.
- A module pack with a number too large to hold, or more settings than can be counted, is refused, where the second froze the editor.
- Chorus, Flanger, Phaser and Echo give one number whatever is wired into them, as they did before 0.15.0.
- A shared preset opens with a module pack put into the packs folder while the editor runs, where it was refused.
- Piping an empty list into a module, or a level too large to hold in an Arrangement, is said in the text, where it broke the text view.
- A sequencer, scale, Arrangement or Song emptied of everything stays empty in the text, and a step between two notes keeps its pitch.
- A WAV file written by a program to a pipe is read, where it was refused as not a sound.
- A float WAV file with a damaged sample in it plays, where every filter after it went silent.
- A damaged patch file, or one saved with another version of a module, opens and shows as text with whatever in it still makes sense, where some stopped with an error.
- `flyback-cli` given an empty path says so, where it stopped with a stack trace.
- Installing a newer version of a module pack copied into the packs folder by hand replaces it, where the old one stayed in use.
- A module pack whose download breaks off says so, where the editor stopped with an error.
- A shared preset replaced on the site opens as it is now, not as the copy kept from an earlier look.
- Saving a patch on a phone says when a sound or picture chosen for it is left out, and that a bundle keeps it.
- In a patch kept as text, a change to what a panel knob does to a socket, or a knob removed, is written into the text, where the next edit lost it.
- The tutorials "A song in sections" and "Music that writes itself" can be finished, where each had a step that could not be passed.
- `flyback-cli info` names the plugins a patch written in text needs.

## 0.15.0 — 2026-12-24

130 commits since 0.14.0.

### Modules

- Echo's settings read `taps` and `division`, and `division` is picked from a list.
- Added Interval: the time since the sample before, and whether the program remembers across samples, so a filter or a glide built from a cycle can turn hertz and seconds, and stand aside on the picture.
- Added Counter: counts the rises on a trigger and comes round to 0 every `length`, with `phase` and a `wrap` that passes every `length`th trigger, so Counters chain into beats, bars and phrases.
- A Bridge carries a value the sound works out, such as an envelope, a count or a phase, into the picture.
- Beat Follow keeps a beat to the kicks a microphone hears, with the tempo, the phase and a trigger on every beat, and carries on through a break.
- Hits hears the drums in a sound: patch a Line In into it and its `kick`, `snare` and `hats` gates open on each hit, at any volume, so music from outside can drive the picture.
- A Clock In can follow the Ableton Link session on the network, keeping a patch to the tempo and bars of Live, Bitwig or a phone app on the same Wi-Fi, on the desktop and on Android.

### Assistant

- The assistant can look at the picture in up to eight frames at once and as wide as 1280 pixels.

### Editor

- Module packs: modules written in the text language, one `.fbks` file that every patch can use, on the desktop, on a phone and in the web editor. Install one from the plugins window's Packs tab, from PACKS on the toolbar where there are no plugins, by opening its file or with `flyback-cli packs`, and share yours on the preset site.
- The text language has `if`: `if k % 4 == 0 { kick() } else { hat() }` builds one branch as the text is read, deciding on the numbers, notes and texts it writes down.
- The text language reads a list by position, `chords[i]` counted from one, and counts it with `len(chords)`.
- The text language has `fold`, a loop whose passes each take what the last ended with: `fold 1..4 from 1 with n { n * 2 }` is 16.
- A sequencer's block reads names with `$`: `notes() [ $root C3 ]`, and a list writes in all its notes, so a loop can vary a pattern.
- Play → Check the Mix (Ctrl+Shift+H) listens to a few seconds from the playhead and flags clipping, DC, a missing sub, muddy low mids, a wide low end, a loudness far off, a missing master chain and silent sound sources. Desktop only; `flyback-cli mix` and the assistant's `check_mix` do the same.
- The knob panel holds up to 128 knobs, switches and buttons, and the canvas's list of knobs scrolls when it is taller than the view.
- Settings → Send sends the picture live to VJ software such as Resolume over NDI, and picking NDI under Settings → Sound sends the sound with it as one source, with the NDI plugin from the preset site and NDI's runtime installed; `flyback-cli send` sends the picture without a window.

### Command line

- `flyback-cli ableton` joins the Ableton Link session for a while and prints its tempo, its beat and how many other apps are in it.

### Installing

- Flyback runs on .NET 11; building it from source or building a plugin takes the .NET 11 SDK.

### Fixes

- On Linux, a user with no `~/.config` folder yet has settings, plugins and packs kept there rather than in the folder Flyback was started from.
- Speak in Sing sings its tune from where its trigger rises and again only as `every` asks, once when `every` is 0, rather than round and round from the start of the patch.
- A tooltip near the bottom of the window no longer opens over the pointer and swallows the click.
- Dropping a file on the web editor over a slow connection opens it instead of stopping the page.
- In the web editor on a Mac, Cmd+C, Cmd+X, Cmd+V, Cmd+A and Cmd+Z work in the text view.
- Turning a value on the canvas no longer puts the split between the picture and the inspector back where it started.
- Saving over a patch, a kept group or a preset keeps the old one when the save fails, such as on a full disk.
- A module switched off no longer multiplies what follows it by the voices on an input it does not pass on.
- Taking a note, an octave or another whole-number value off a panel knob keeps the step it was playing.
- A range warning and an Auto remap look past modules switched off, to what really arrives.
- The text refuses a number on an input that carries another, such as `out.right`, instead of ignoring it, and the canvas names what it carries.

## 0.14.0 — 2026-11-12

91 commits since 0.13.0.

### Modules

- A Note Sequencer's rest keeps the note before it on 'out' instead of dropping to note 0, so a glide or a long release after it stays on pitch. Patches with rests may sound different.

### Assistant

- The chat-completions and Gemini assistants are part of Flyback rather than plugins, and a plugin can no longer add one. The plugins window no longer marks the plugin the assistant sends to. The Decision server is part of Flyback too, and a plugin can no longer add a decision model. So are the Windows, macOS and Linux key stores, and a plugin can no longer add one, so the plugin contract is modules, presets and sound and MIDI backends. `flyback-cli plugin allow --secrets` is gone, since no plugin keeps keys.
- `measure` says when a signal was clipped: held flat at its highest or lowest, and for how much of the window, as a Desk's master is when its sum passes the rails.
- The assistant's briefing lists every module by category before describing each, so a model that reads only part of it still knows what there is.
- The assistant, and a program driving the editor over MCP, are told to read presets only for their techniques and to leave unread the preset in the genre asked for, unless the person names it.

### Editor

- The status bar shows the sound's oversampling as a short "2×" beside five rungs that light the further ahead of real time the sound renders, instead of a line of text. Before them a short level bar shows how close the sound peaks to clipping, after the Volume: the warning color within 3 dB of full scale, red on a clip, with a dot that stays lit after a clip until clicked. The rungs turn the color scheme's new warning color when the sound only just keeps up and red when it falls behind; the exact speed is in their tip, or said on a tap.
- Swapping the picture and the canvas leaves the side column as it was, so with every panel put away a swap no longer brings it back.
- A window too narrow for two columns keeps the picture and the canvas swapped: the picture shows, and the side button trades it for the canvas. Swap works in such a window too.
- The splash on a slow start and the web editor's loading screen show the Flyback banner.
- A group's panel has a die that randomizes the knobs of every module in the box, as one undo step.
- The module die and the menu say randomize instead of roll.
- The phone and tablet editors leave out Measure, and Record and its settings.
- The Record button turns red while a take is recording.
- The assistant column's note that nothing is set up to send to is drawn in the warning color, not the accent.

### Viewer

- Two lines of HTML put a patch's highlighted code on any web page, with a Play button that opens the web viewer over the page or beside it.

### Command line

- `flyback-cli render` draws on the GPU through Metal on a Mac, where it drew on the processor.

### Installing

- For plugin authors: a sound input's capture no longer has `Stop`; disposing it lets go of the device.

### Performance

- A heavy patch's sound renders on several cores, 1.6 to 2.5 times as fast and sample for sample the same, with Settings → Sound → Cores and `flyback-cli render --sound-cores` to say how many; a phone shares it across two.

### Fixes

- `flyback-cli mcp --editor` started by Claude's desktop app finds the open editor on a Mac.
- `flyback-cli mcp --editor` finds the editor again after it closes and reopens, and a call the client gives up on stops in the editor and frees it for the next one. A program turned away is told which program holds the editor.
- The toolbar's menu of folded buttons lists only what is folded now: once opened, it kept the list from the first time, so a phone turned sideways offered buttons back on the bar again, with stale checkmarks.

## 0.13.0 — 2026-11-07

33 commits since 0.12.0.

### Modules

- Arrangements chain, for a piece longer than 32 sections: wire one's `next` into the next one's `in` and each of its parts into the next one's part, and the second picks up where the first ends, fading from the first's levels into its own. Turn `loop` off on the first and it stays on its last section once it ends, rather than starting over underneath. Before it starts an Arrangement hands on what comes into its parts, and its first section comes from them the first time through.

- The Song: a patch's one sequence of sections, shown in the Sequence pane under the canvas. Its parts are named, `song.kick`, and each loops at its own length, so a 12-section bass comes round against a 16-section drum line. In the pane a click switches a level, a double-click makes it glide, a drag up or down turns it and a drag along paints it; each part's handle sets its length, the ruler seeks, and the pane collapses to one strip. In the text a part is a line, its name and a colon first.

### Presets

- The Clip and Picture in presets are gone. Their Sample and Picture modules are still in the module list.
- Escape Time, in the Fractals plugin: four minutes of generative IDM in the Iwato scale, one machine of cuts tearing a Julia set and the drums alike, with Basho's words spoken over it.
- Acid has a sine sub on the chord's root under the gallop, whose saw is cut under 60 Hz to make room, and is mastered as the other songs are: a gentle compressor, an EQ, width kept mono under 150 Hz and a limiter.

### Assistant

- A program driving the editor over MCP works on its own copy of the patch, as the assistant's column does: only `propose` puts it on the canvas, as one edit Ctrl+Z undoes. Knobs turned meanwhile are kept, and modules or wires changed meanwhile are replaced, with the column saying so.
- `reset` from a program driving the editor goes back to the patch as it was last proposed or as the person last opened or changed it, never to the patch that was open when the program first called.
- `propose` is refused while the last edit failed, so its summary can't describe a patch that isn't there; an edit that lands, or `describe_patch`, lets it through again.
- `measure` takes `module.output` for one output, or a `let` name that stands for one, and lists the values a stepped output holds, notes by name.
- With the editor open, `flyback-cli mcp` hands the client the editor's own briefing, plugin modules and all, however `flyback-cli` was built.
- After a proposal on a drawn patch, a program driving the editor goes on editing the text it wrote, comments and all, rather than a printing of the canvas. Its next call after the person changes the canvas opens with what they changed.
- `measure` with no modules named shortens a long window over a big patch to answer in seconds, and says so. It names sockets as the language does, `bus_left`.
- `write_patch` with an empty source clears the patch, and the cleared patch can be proposed.
- The Codex assistant is gone from the column. Codex drives the editor over MCP instead, with the setup lines in Settings, Assistant.

### Editor

- Phosphor, the green of the Beam module's trace on blue-gray, is the editor's color scheme until another is chosen in Settings, Canvas, Colors. A scheme already saved there is kept.
- The text view colors `for` loops, `panel`, `requires`, `keyboard` and `length` lines, `...`, `_`, notes, durations and step notation.
- A comment in the text starts with `//`; a `#` comment is refused, with a message saying to write `//`.
- Settings, Picture, Smoothing offers Best, four samples a pixel, in the preview and in a recorded take.
- A module's glyph is back on the canvas: small in its color before its name, and larger over the name when zoomed out. A shut box shows the group glyph.
- A renamed module shows its type after its name on the canvas, quieter, and under it when zoomed out, and the inspector names it beside the family, so clearing the name is no longer the way to see what it is.
- On a Mac a mouse wheel zooms the canvas again, while two fingers on a trackpad still pan it. Settings, Canvas, Scroll can make every scroll pan or every scroll zoom instead.
- The web editor's settings choose the oversampling the sound starts at and which edge the transport takes over a full-screen picture, and keep both for the next visit.
- With the picture swapped onto the canvas's place, the side button puts the canvas and the inspector away too, leaving the picture the whole width beside the assistant and with the knobs under it.

### Viewer

- The web viewer wears Phosphor, as the editor does, and the web editor's loading screen does too: blue-gray grounds and the green of the Beam module's trace instead of amber and blue.
- `flyback-viewer --smooth best` draws four samples a pixel.

### Command line

- `flyback-cli render` smooths as Settings, Picture, Smoothing says unless `--smooth` is given, rather than always at best.
- `flyback-cli shot --gallery` waits for the preset pictures in sight before it draws, rather than leaving their tiles blank.

### Performance

- A picture whose modules keep a phase, such as Plasma, builds after an edit as fast as it did before 0.12.0, about twice as fast as in 0.12.0.

### Fixes

- `edit_patch` echoes each line it changed once, numbered where it now stands and in order, and a complaint in its answer ends in one period.
- The Arrangement's grid in the inspector draws a run of equal levels without seams.
- The Loudness meter reads right after a seek, a loop or a measurement started partway into a piece, rather than tens of decibels too loud.

## 0.12.0 — 2026-11-05

142 commits since 0.11.0.

### Presets

- Tranquility, on the preset site, has a clean sine sub under its rolling bass, so a subwoofer plays the bass and not only the kick; the master trim is lowered so the limiter does not pump on it.
- Fracture has a sub bass a subwoofer carries: the Reese is cut under 110 Hz so a louder sine sub has the low end to itself, its notes under 41 Hz play an octave up where a subwoofer still answers, and the drums sit a little lower in the mix. It is mastered as the other songs are: a gentle compressor, an EQ, width kept mono under 150 Hz and a limiter, about 4 LU louder than before.

### Editor

- Settings → Sound offers 8× oversampling, and on Android and iOS the sound starts with none; Settings → Sound raises it.
- Android and iOS have no Plugins button, and a patch that needs a plugin no longer offers one from the site there: a phone runs only the plugins built into the app, so there was nothing to install or update.
- Settings, Privacy no longer shows Keep Flyback up to date on Android, iOS or a Microsoft Store copy, where the store or the APK you install updates Flyback and the switch did nothing.
- On Android and iOS, Settings leaves out the rows a phone never acts on: Open with, Drag empty canvas to pan, the full-screen Monitor, the ffmpeg encoder and the video and sound formats only ffmpeg writes; takes there are Motion JPEG AVI and WAV. On iOS the switch that lets a program edit the open patch is gone too, as on Android.
- A setting that takes effect only at a start (new colors, or Direct3D in place of OpenGL on Windows) puts a ticked Restart Flyback box beside Save in Settings, and a sound device at another rate asks to restart now or later. On the desktop the restart opens the patch on screen again, Android starts the app afresh, and on iOS the settings say how to restart by hand.
- On a touch screen, a tap on the dots over a full-screen picture opens the transport or the knobs, and they stay for four seconds after the last touch; before, a finger could not open them at all.
- A click or tap on the picture no longer pauses it, in the editor and the desktop viewer, so a stray click while live patching keeps the patch playing; the transport's pause button and Space pause, and a double-click still goes full screen and back. The web viewer is unchanged.
- While live patching, selecting a module that carries more than knobs (a Quantiser's scale, a sequencer's steps, a file, a plugin's choices) puts a [ ] button on the transport over the picture; it or Ctrl+I opens a card under the module (beside it where there is no room) with controls sized for a finger: a keyboard for a scale, a row of buttons for a short choice. What is changed there is written into the text when the text owns the patch. Over the text, the module is the one the caret is in. Zoomed out too far for rows to read, there is nothing to open.
- The web editor says why when it cannot start, rather than staying on Starting.
- The knob panel holds at most 32 knobs, switches and buttons: at 32 the + button greys out and the canvas's list of knobs drops New knob, a 33rd `panel` line in the text is `too-many-controls`, and a saved patch with more opens with all of them and says none can be added.
- The knob panel's randomize takes one narrow column: a die ringed as far round as the amount reaches, and under it Back with the number of randomizes it can step through, drawn as a clock rather than the undo arrow. The amount, the glide and the controller button that fires it are in the die's flyout, opened by a right-click or a long press, with their values written beside them.
- Settings, Canvas, Colors offers Paper, a light scheme of ballpoint blue on cream. A scheme of your own can be light too, with `"light": true` in its file: the controls turn light, module, socket, wire and syntax colors darken just enough to read on the pale ground, and titles on module bands turn black.
- In the letter to the author and the preset report, the send button is filled with the scheme's accent so it stands apart from Cancel.
- Endless, in Settings → Playing and a page's settings: a patch with no length plays on until paused rather than stopping at three minutes, with the seek bar and loop set aside, pause, rewind, the clock and the length box left on the transport row, and a length typed there bringing the bar back.
- A module's buttons under its name stand in one row while the inspector has room for them, and wrap onto a second only when it does not.
- On a Mac, two fingers scrolling on the trackpad move the canvas and a pinch zooms it, as in other Mac programs; Cmd with the wheel zooms, for a mouse. A scroll over a picked value adds up to whole nudges instead of one per tiny step. Elsewhere the wheel zooms as before.
- Three more tutorials: knobs you can play, a song in sections brought in and out by an Arrangement, and text that builds itself with a def and a loop.
- Zoomed out too far for a module's rows to be read, as a patch framed on a phone is, each module and box shows its name large across its middle instead; a double tap or double-click on one brings it up to a size that reads, and one on bare canvas looks at the whole patch again.
- The text lets blocks nest: a def inside a def, a group or a loop, in sight only inside that block and reading what it sees, and a group inside a group or a loop. A group inside a group is drawn as part of the outer one, and a named group in a loop is a box a pass, "Voice 1", "Voice 2".
- A box the text filled with groups, def calls or loop passes opens shut like any other, and opening it shows each laid out as a band under a chip naming it, left to right as the wires run; pressing a chip selects every module in it.
- A shut box lists the levels inside it as chips along its foot, and a loop pass's box the pass it is, `1/3 pitch = 110`. Zoomed far out, only each box's outermost chips show, large enough to read.
- Pressing a level's chip shows the level in the inspector: what a call or a loop pass was given, what is inside it, the wires leaving it, the other calls of its def, and Show in text to open the text at its line. A module the text placed inside a group, a def call or a loop shows those levels at the top of the inspector, `Bass › voice`; pressing one selects every module in it.
- A value being turned can move to another input on the same module without letting go: Tab or Shift+Tab, or the wheel, with a mouse or trackpad; a second finger tapped below or above the turning one by touch. A finger held anywhere on a module turns the input on the row beside it rather than switching the module off while held (Bypass in the inspector does that); zoomed out past the rows, a right-drag or a held finger anywhere on a module turns its first input, and the input turning is ringed and named beside its socket, and its card points at it.
- A group can hold a single module: Ctrl+G and the group button work on one module, a group worn down to one by a delete or a move stays, and a `group` block in the text round one module draws its box. Clicking that module shows its own panel; the strip above an open box, or the shut box, shows the group's.
- Live patching shows only the view that owns the patch: its text when the text is the document, its modules otherwise. F2 no longer swaps them over the picture, and the transport over the picture has no text button.
- The text view offers what may be typed where the caret is, as you type or on Ctrl+Space: a module's sockets inside its brackets, its outputs after a dot, the names in sight and the modules there are. Inside a call its sockets stand above the caret with the one being filled in bold, and resting the pointer on a word says what it is.
- The editor has a look of its own: an orange accent on charcoal (the Graphite color scheme) instead of the system blue for selection, toggles and readings, square corners, toolbar buttons with no fill until pointed at or switched on, numbers set in a mono face, modules drawn as flat panels with a rule in their family's color along a dark title band and no glyph behind their rows, and the canvas ruled like a scope's graticule. Settings, Canvas, Colors offers more color schemes from the next start: Amber, Midnight, Phosphor (the green of the Beam module's trace) and any of your own saved as JSON in the schemes folder. Every panel follows the scheme: the value wells, the turn readout, the knob chooser, the step bar, socket tags and the keyboard drawing, the assistant's column, links and tutorial steps no longer keep Phosphor's grays or a module family's color, and a fault is shown in one red of its own.
- A panel knob is a ring of dots lit up to its value, the lit end glowing and the trail behind it fading like a phosphor's afterglow, and the knob panel no longer prints each knob's value under it: resting the pointer on a knob says it. A panel button is a ring of the same dots that all light while it is held, and a switch is a short pointer turned to one of two lamps, off and on.
- The toolbar's symbols are drawn like the marks printed on a hardware panel, each with its name in small capitals under it. Settings, Canvas, "Label the toolbar buttons" turns the names off for a lower bar. With the names on, a window too narrow for every named button, a phone among them, folds buttons into the More menu and keeps the names; they go only when the bar cannot fit even then.
- The inspector starts with the values: a module's name and family share one line, its buttons stand in one row under it, and its description comes after the outputs. Its rows stand at one height, with thin bar thumbs and each value in amber mono instead of a box.
- A module's title on the canvas sits centered in its band.
- Settings is regrouped and quieter: its tabs are listed in groups, full screen and live patching have a tab of their own, MIDI is now Playing and holds Endless, every tab is cut by small headings, and explanations moved from under the switches into their tooltips. On a phone, Settings is a list of its tabs to tap into, each then full width with its names above their controls, instead of a sheet wider than the screen.
- A pinch over the text view, by two fingers on a screen or on a trackpad, makes its text larger or smaller in whole points, the size Ctrl+scroll and the A− and A+ buttons set; Ctrl+0 still puts it back.
- On a desktop, a start that is slow to open its window shows Flyback's mark while it does.
- While the text owns the patch, a value turns in its well on the canvas as it does in the inspector, and letting go writes it into the text; a value the text says as a sum, or through a def used more than once, shows no well.
- A knob turned past halfway and then played as a button no longer starts lit, as if held, until it is pressed once.
- While the text owns the patch, a tag in the canvas's corner says so, with F2 beside it; pressing it opens the text.

### Command line

- `flyback-cli levels` lists the groups, def calls and loop passes a text patch opens, inside one another, with their modules; `--of` names the ones a module sits in, and `--json` gives each call's arguments and the wires leaving each level.
- `flyback-cli shot --open` draws every box open, its modules showing, and `--shut` draws every one shut; `--select` takes a level by the label `levels` prints.
- `flyback-cli complete song.fbks --at 4:12` lists what may be typed at one place in a text patch, as the text view offers it; `flyback-cli hover` says what the word there is and the sockets of the call it is in.

### Performance

- The desktop editor opens its window about a second sooner, its code compiled ahead of time; the web editor shows its logo and a loading bar while it downloads, and the iPhone and iPad editor opens on its logo in its own colors rather than a white screen.
- Panning and zooming a large patch is smoother, most of all on a phone: the canvas skips modules and wires out of view, looks up what it draws once a frame, and keeps wire shapes, pens and laid-out text from one frame to the next.
- On Android the sound runs ahead of the screen's drawing, so a busy canvas no longer starves it, and its thread tells the system how long it has to fill each block, so a heavy patch is given the clock it needs rather than falling behind on a slowed core.
- The Android app runs on the same .NET runtime as the desktop and works the sound out about a third faster: Mycelium plays at 1.5× real time on a Pixel 9 Pro rather than 1.2×. The app is about twice the download it was.
- A heavy patch's sound takes about a third less work to render, sample for sample the same.

### Fixes

- Linking sockets to a panel knob stops on going full screen, adding or removing a module, opening a patch, undo or redo, showing the text and learning a controller, and does not start while the text owns the patch.
- Live text set to wake on keys only keeps clicks to itself while faded, so they no longer pause the picture or leave full screen, and it comes back at a key wherever the keys had gone.
- One input no longer does two things: a touch on faded live modules only brings them back; Escape over the text's completion list shuts the list rather than leaving full screen; Ctrl+D in the text duplicates as on the canvas instead of deleting the line; a trackpad scroll that is panning or zooming the canvas goes on doing so over a picked value; a trackpad turns a panel knob by whole notches; and on a Mac, Cmd+Ctrl+F no longer also frames the patch.
- macOS: an update no longer fails to sign the app when a plugin from the preset site is installed. Installed plugins now live in `~/.config/Flyback/plugins` rather than inside `Flyback.app`, and the ones already inside it are moved there. An update whose signing fails says it is installed rather than that it will try again.
- Noise read past about two billion draws the same on the graphics card, on the processor and in the browser.
- `render --quality` refuses a number outside 1 to 100 instead of quietly clamping it.
- On a Mac, a paused picture shows the patch as it is now: opening another patch, an edit, a rewind or a seek while paused no longer leaves the frame before it on screen.

## 0.11.0 — 2026-10-27

100 commits since 0.10.1.

### Modules

- A Speech plugin on the preset site: Speak says or sings the words typed into it in a voice made from filters, with `~` for a rest between sung notes, and Mouth draws lips that move with it and the words as they are said, with a Daisy Bell preset that sings.
- Raymarch, in the Picture plugin: a lattice, a tunnel or a gyroid in 3D for the camera to fly through, drawn by marching a ray from every pixel, with Flythrough, a techno track flying through a lattice that pulses with the kick.

### Presets

- Every preset is tagged from ten topics, so the gallery's topic row is short: basics, song, playable, drums, melody, ambient, synthesis, effects, scope and patterns; a preset's card shows the description and tags written in its file, and a plugin registers one with `PresetText.Preset` in place of `PresetText.Embedded`.

### Editor

- Live patching: Shift+F11, the transport row's Live button, or Tab over a full-screen picture puts the patch over the picture to edit while it plays, as modules that fade while nobody touches them or as text with F2, outlined to stand out against a picture of any color, with no keyboard needed and its look set in Settings → Picture.
- An unwired input's value sits in a well to drag, pick, nudge, reset or type, with a card over the module reading it out; Alt+L links it to a panel knob; on a touch screen a tap gives buttons to step it and a held finger slides it; a shut box's inputs work the same.
- macOS menu bar: Flyback's own app menu and File, Edit, View, Play, Window and Help menus, with Measure moved to Ctrl+Shift+M (⇧⌘M); on Windows and Linux, Settings → Canvas → Show a menu bar puts the same menus along the top of the window.
- Settings → Picture → Smoothing smooths the picture's jagged edges on every renderer, on by default; `render` smooths at four samples a pixel, and `--smooth fast` or `--smooth off` overrides it for one run.
- The desktop editor's first start asks whether to share anonymous usage counts.
- An Expression's inputs that its formula doesn't read are drawn faint.
- On a phone the web editor's transport and status bars stay on screen, and added to the home screen it opens full screen.

### Command line

- `ask`, `measure` and `shot` list the shipped presets with `--presets`, as the other commands that take `--preset` do.

### Performance

- The sound on an iPhone or iPad plays about 40% faster.
- On a Mac, an iPhone or an iPad the picture draws through Metal, and a large patch no longer holds the window while its shader builds; Settings → Picture's Renderer box, or the viewer's `--driver` for one run, picks Metal or OpenGL on a Mac and OpenGL or Direct3D on Windows.

### Fixes

- Vigil's and No Sense Dub's descriptions are no longer cut off.
- The Settings window scrolls a long tab with one scroll bar instead of two.

## 0.10.1 — 2026-10-21

16 commits since 0.10.0.

### Presets

- Every shipped preset, the engine's own included, is written in the text language, its modules named for what they do.

### Fixes

- On macOS the picture is drawn by the graphics card again, not the processor.

## 0.10.0 — 2026-10-19

102 commits since 0.9.0.

### Modules

- A Plot in the Picture plugin draws a pitch function as a glowing curve across beats with a dot at now, and Plots chain through `under` for a song made of functions.
- A Line In hears the microphone on Windows and macOS.

### Presets

- A plugin can ship a preset written in the text language with `PresetText.Embedded`, and Mycelium now is one.

### Assistant

- The assistant changes a patch by editing its text with `edit_patch`, in place of a tool per knob, wire and module; a patch written as text keeps its comments and `def`s through the assistant's edits.
- Your own Claude Code or Codex can build patches: `flyback-cli tool` runs the assistant's tools one call at a time, with undo, and `tool --skill` prints the skill that teaches it; `flyback-cli mcp --editor` edits the patch open in the editor once Settings → Assistant lets it, and the column shows each call.
- The Claude Code assistant is gone: Anthropic does not allow another program to use a Claude plan. Use the OpenAI-compatible assistant with an Anthropic API key.

### Editor

- Ctrl+Shift+D, or the die on a module's panel, rolls its unpatched knobs somewhere new; Ctrl+Z steps back through the rolls.
- The text language has loops: `for (pitch, level) in [(A2, 0.5), (E3, 0.3)] { ... }` stamps out its body per item, with lists, `...list` and `sum(list)`.
- A panel knob can be played as a switch or a button, on screen and from a controller's button or pad: `panel drop = 0, switch`.
- Seven more tutorials: seeing a sound, drawing with shapes, playing from the keyboard, music that writes itself, echo and space, turning any music into a picture, and the patch as text.
- The About box and the website credit Potato Smasher, the name Flyback is published under.
- In the web editor, a sound, picture or MIDI file chosen for a module travels in the patch, and View it plays it.

### Command line

- A still from `flyback-cli render --at` has a feedback loop's history: a Trails has its trails.
- `flyback-cli modules <module> --json` gives the `knee` of a knob that turns in decades.

### Installing

- Each release carries the Android editor as a signed arm64 APK.
- Each release carries an MSIX for the Microsoft Store, where Flyback is listed as Flyback Modular; the Store updates a copy installed from it.

### Fixes

- The stutters of starting up no longer lower the sound's oversampling: it gets five seconds after Play first.
- Codex calling a tool with a key written twice is asked to send the call again, rather than the turn failing.

## 0.9.0 — 2026-10-14

65 commits since 0.8.0.

### Modules

- Feedback's `age` output is the seconds since the frame it reads.
- A Window is 1 between two points and 0 outside, hard or soft edged, and a Dice throws the same random for a whole number every time it comes round; a formula calls them as `window()` and `dice()`.

### Presets

- A Drawings plugin on the preset site plays an SVG, an OBJ model or a PNG's outlines as sound that draws it on a Beam, with Rotate 3D, Translate 3D, Scale 3D and Perspective to turn and project a model, and a Wireframe preset that spins a cube.
- A Wandering tune preset plays a melody nobody wrote and draws it as a scrolling score.
- A Visualizer preset draws whatever the Line In hears as a turning kaleidoscope the kick flashes.

### Assistant

- With a decision model chosen under Settings → Decisions, a word a module is known by finds it in the module list (a Slew by portamento), a phrase that names no module finds the ones it describes, a message that surely asks a question is answered rather than built from, and the status line's complaints come likeliest first; `flyback-cli modules --find` and `check --triage` do the same.
- Asked to listen, an assistant with no model able to hear, such as Claude Code or Codex, says it cannot hear.
- The assistant's replies draw their bold, lists, headings and code rather than showing the Markdown as typed.
- The assistant's column names the model it is set to before anything has answered.
- Claude Code's model box offers Fable.

### Editor

- Usage statistics are off until switched on under Settings → Privacy, including for anyone who had them on before.
- Tutorials in the editor: Tutorials, at the left of the status bar, opens a column that walks you through building a patch, from a first picture, a first sound or a beat you can see, ticking off each step as your patch does what it asks; `flyback-cli tutorial` checks a patch against one.
- On Windows, Flyback plays through an ASIO driver and on Linux through a running JACK server; where more than one way of playing sound is installed, the Sound tab asks which, and the status bar, the full-screen stats line, `flyback-viewer --report` and a page's state name it.
- A MIDI In the computer keyboard plays can be played from a row of keys along the foot of the window: an octave of a piano or the patch's scale, moved by octaves, up by itself under a finger and from the toolbar's keys button otherwise.
- The editor works under a finger: the inspector scrolls instead of moving a control, pins its header on a short screen and has Bypass, Duplicate, Delete and More buttons; a held button reads its tip; a wobbling tap still switches an Arrangement's cell; the code view waits for a tap before the keyboard; and every splitter takes a fingertip either side of its gap.
- In a page, a phone's keyboard shrinks the editor rather than covering the field being typed into, and an iPhone no longer zooms in on it.
- Over the editor's full-screen picture, Space pauses and F11 gives the window back, as in the viewer.
- A saved patch holds only what was set, not what Flyback works out from it.
- A dialog too tall for its window scrolls only its contents, keeping Save, Cancel and its other buttons in view.
- The unsaved-work and assistant-working questions carry a glyph: a disk, or the assistant's star.
- On Android, the editor has the Flyback mark as its home-screen icon and opens on it.
- A def call in the text is drawn on the canvas as a shut group of the modules it made, named after the `let` that binds it or else the def.
- The plugin contract no longer offers what only Flyback itself calls, such as `NodeCatalog.Install` and `PatchWorkbench.Edits`.

### Viewer

- A Line In in `flyback-viewer` hears the sound input, as it does in the editor.

### Command line

- `flyback-cli decide` asks a decision model typed questions about some text and answers each with a probability; `--set`, `--for` and `--save` set the model up, as Settings → Decisions does, and it, `modules --find` and `check --triage` take `--settings`.
- `flyback-cli render --size` takes `720p`, `1080p` or `square` beside WIDTHxHEIGHT.
- `flyback-cli render` of a clip whose picture listens to the sound plays that sound even where none of it reaches the speakers.
- `install.sh --no-links` writes only the copy, leaving the command links, menu entry, shortcut and PATH as they were.

### Fixes

- A patch opened on a busy Windows machine starts as soon as it is compiled, instead of standing silent for up to ten seconds.
- Opening a patch that plays a long sound file, saving a preset or a bundle, installing a plugin, saving the file settings on Linux and typing in the assistant's settings no longer hold up the window.
- A Trails' tail is as long in a 30 fps export as in a 60 fps preview.
- Picking a model from the list no longer crashes the editor when the saved model is not on it, and a model name pasted with a space around it is read without the space.
- The Claude Code and Codex assistants no longer flash a console window on Windows.
- What the canvas says of an edit, a group declined or modules ungrouped, reaches the status bar.
- The editor starts with an assistant chosen and a prose budget too small to describe every module, instead of failing to open.
- A tall window gives the picture only the height its shape fills.
- A patch stays framed when the window or the screen changes size before anything has moved the view.
- A MIDI file with thousands of tempo changes opens at once instead of freezing the editor.
- A Beam fed a signal too large for a number draws instead of failing every frame, and draws on its gallery tile while the preset is tried.
- On Android, the web editor's sound stops other playback, as the web viewer's does.
- On Linux, forgetting a key that was never kept no longer reports an error.
- A patch file with no knob values for a module opens with the module's defaults instead of crashing.
- An OpenAI-compatible or Gemini endpoint that answers with an error page says so, and probing a chat-completions endpoint says when a rate limit left a model's senses unsure.
- A number Flyback cannot use is refused where it is typed, in a flag such as `--seconds`, `--fps`, `--at` or `--context`, or on a knob, a knob's range or a setting in the code view, instead of overflowing, crashing, running for ever or stopping the patch from saving.
- A patch nested deeper than Flyback follows, an Expression's formula or a chain of more than 128 modules, says so instead of freezing or closing the editor.
- `flyback-cli render` writes a sound longer than an hour and a half through ffmpeg instead of failing.
- A damaged thumbnail in the gallery's cache is drawn again instead of running out of memory.
- A `settings.json` or `allowed-plugins.json` with a key written twice reads as damaged: the next save replaces the one, and the other allows nothing instead of stopping Flyback from starting.
- The Echo's help no longer says its right tap lands on the beat after the left.

## 0.8.0 — 2026-10-07

154 commits since 0.7.1.

### Modules

- A Beam module draws two signals against each other as an X-Y oscilloscope does, so oscilloscope music wired left to `x` and right to `y` shows as it was made to be seen.
- A MIDI File module plays a `.mid` file on the patch's clock, a voice and a channel of it at a time, so it sounds the same in an export as on the speakers.
- A Line In module plays what the microphone hears, on Linux and in the web editor and viewer.
- A MIDI In plays chords down one chain: give it several `voices` and every module its wires reach plays once per voice.

### Presets

- A Lissajous preset: two sines a fifth apart, one to each speaker, drawn against each other on a Beam.
- The preset gallery narrows by heading, by sound or picture and by topic, and a click shows a card larger.
- With an assistant set up, the preset gallery has a card to type an idea in: Start opens an empty patch, has the assistant write the idea out as a detailed brief and sends it.
- The preset gallery's pictures are sharper, without the smudge around their edges.
- A preset opened from the gallery stops counting as the open preset once the patch is edited.

### Assistant

- The assistant can run on the Claude Code or the Codex you are signed in to, with no API key.
- The assistant's column is redrawn as a conversation, with Expand beside Send to write a short message out in full, and it ends at a context limit in tokens, set under Settings → Assistant.
- The assistant reads a sound's spectrum, looks, listens and measures from any point on the timeline, and can set how long a patch plays for.
- The Claude Code assistant hits the prompt cache between requests.

### Editor

- Settings → Canvas → Drag empty canvas to pan moves the view with the left button, for a mouse with no middle button; the web editor has it too.
- The settings window is wide enough that no option is cut short.
- Fingers on the canvas no longer lose a wire to the socket beside the one meant, or edit the patch when two land together to pan.
- A note held while the patch is edited no longer pops: dragging a slider mid-chord keeps it sounding.
- On Linux, Flyback shows its icon in the applications menu after install.sh, and in the entry it writes when it opens your files.

### Viewer

- The web viewer hides the Loop button for a patch with no length.
- `flyback-viewer --trace <file>` and `flyback --trace <file>` write every stall over 100 ms into the file, with the step it was in.
- `flyback-viewer --report` prints, when the run ends, the frames a second it held, the slowest frame, what the sound cost, and what drew the picture.

### Command line

- `flyback-cli render --from <seconds>` starts a clip or a sound at that second, the patch played up to it unrecorded.
- `flyback-cli render` of a still plays the sound up to it, and `--input <file>` gives a render a sound file for a Line In to hear.
- `flyback-cli render --mute <group>` switches a named group off for the run, and `--solo <group>` plays it alone with what feeds it and carries it to the Output.
- `flyback-cli info --by-group` lists the picture and sound ops each group adds, with `--json` for a script.
- `flyback-cli shot --assistant` draws the assistant's column open, at the end of the conversation the patch carries.
- `flyback-cli ask --expand` prints a short message written out in full, as Expand does in the editor, and builds and saves nothing.
- `flyback-cli ask` refuses a flag it does not have rather than sending it to the assistant as the message.

### Site

- The website and the preset site are at flybackmodular.app. Editors up to 0.7.1 can no longer reach shared presets, plugins or letters until they update.
- The preset site's plugin shelf lists a plugin once, at its newest published version, with the older versions linked from its page.
- `install.sh` makes the macOS app startable: it clears the download quarantine and signs the bundle for this Mac.

## 0.7.1 — 2026-10-03

28 commits since 0.7.0.

### Editor

- The web viewer shows who made a patch under its title, and an author row with their initial and the patch's tags above its description.
- The status bar and the full-screen stats line no longer count picture and sound ops.
- The web viewer no longer says the sound's oversampling or how many times real time it renders at, and the notices that its sound keeps falling behind, is too slow to keep up or is turned on anyway go to the browser's console, not the page.
- A module or shut box is lifted off the canvas while it is carried: it shifts a little up and left, casts a soft shadow, and passes over everything else.
- A wire running back past a shut box goes round the box, not round the modules inside it.
- In the editor and the viewer, on the desktop and in a browser, a click or tap on the picture plays and pauses.
- On a phone, a patch's sound in the web editor and viewer stops other music and is not muted by the ringer switch (Safari; other browsers play as before).
- On Android, the web viewer's sound plays through an audio element, so other playback stops.
- With nothing selected, the inspector lists the canvas's gestures in folding groups, each row with its keys drawn as caps.
- With nothing selected, the inspector is headed with the patch's name. Its tags are chips with a cross to take one off, and a dashed one that opens a box for one more.
- Who made the patch is a card with an initial, a pencil and a cross, and a button to say who when nobody is credited.
- A click on the patch's description opens a box with Save and Cancel, the text staying where it was.
- A paused picture redraws at the new size when the editor goes full screen or comes back.

### Plugins

- Every public member of the plugin contract has its description in the `.xml` files that ship beside `Flyback.Core.dll` and `Flyback.Plugins.dll`.

## 0.7.0 — 2026-10-02

112 commits since 0.6.0.

### Assistant

- `flyback-cli ask` talks to the assistant from a terminal or a script, as the editor's column does, and writes the answer back into the patch file with the conversation, so the next `ask` or the editor carries it on.
- The assistant's `listen` reports the clip's integrated loudness in LUFS and its true peak, so it can hit a loudness it is asked for.
- A rate limit that resets within a minute is waited out rather than ending the turn, and the transcript says how long it is waiting.
- A pipe into a module whose sockets are all given says to write `_` for the one it fills.
- The assistant's `measure` says what any output carries, as numbers, wired or not, so it can check a knob or an LFO without a picture or a clip.
- `flyback-cli ask` ends each turn with what it cost: requests, tokens in, cached and out, and time spent waiting out a rate limit.

### Command line

- `flyback-cli check` says which plugins it ran with, in `--json` too.
- `flyback-cli measure` runs a patch offline for a few seconds and says what every output carried, wired or not, to the speakers and to the screen: its value, or its range and how fast it moves.

### Editor

- A patch opens paused on its first frame, in the desktop and web editors alike, and plays when Play is pressed.
- A text patch reads the same whichever plugins are installed: a plugin's module no longer takes a built-in's short name, so `hsv` is still `color.hsv` with the Picture plugin loaded.
- A text patch that does not open says which line and column, and what is wrong there.
- Measure, on Ctrl+M at the end of the top toolbar, runs the patch for a few seconds from the playhead and pins what each output carries beside its socket, for the selected modules or every one; hovering or the inspector, on a module or a group, gives the sound and the picture apart, and an edit greys them until the next.
- A measured color, or a number that varies across the screen, shows the picture it made at the playhead; the inspector turns to the one at the end of the window, and holding the mouse on it shows the end. Settings → Canvas sets how long Measure runs and whether its picture grid is small, medium or large.
- Record sits beside Measure at the end of the top toolbar.
- Pause, rewind, the seek bar, length, loop and Volume have a row of their own along the foot of the window, with finger-sized buttons, the time beside a window-wide seek bar and a toolbar button to put it away.
- A touch screen has buttons for what keys did alone: select all and paste on the toolbar, copy, cut and laying out only the selection on the inspector, and A+ and A− for the code view's text size.
- The toolbar keeps one row however narrow the window, with what does not fit in a menu at its end.
- A panel knob dragged onto another swaps places with it; dropped between two, it slips in there as before.
- Settings → MIDI keeps the panel knobs in a fixed grid of columns and rows, so each stays in its controller knob's row and column at any width, in the editor, over the picture and in the desktop viewer (`--knob-grid 8x2`).
- The settings are regrouped: Graphics is Picture, the startup patch is under Files, Updates and Usage share a Privacy tab, and Recording lists a video's rate and quality after its format.
- Every setting is kept in one `settings.json`; settings saved by an earlier version are not read, so they start over from the defaults.
- The knob panel randomizes: a die, Ctrl+Shift+K or a learned controller button or pad sends every knob not held somewhere new, within an amount and over a glide set on the panel, and an arrow goes back.

### Sound

- A drum machine or sequencer the patch listens to plays it from the top on Start, pauses it on Stop and plays on on Continue; Settings → MIDI turns it off.
- A Clock In runs ahead by the sound device's latency, so a patch's kick lands with the drum machine's rather than just after it, and its `nudge` takes up whatever latency the device cannot report.
- Latency can be set as low as 5 ms, and on Windows anything under 10 ms plays in the low-latency shared mode of a device that has one.
- The Maximizer's style is a dropdown in the inspector instead of a socket.

### Web

- The web viewer's panel knobs are rotary knobs in a column beside the picture, found by name and put back all at once; on a phone they sit in a sheet under the picture, beside keys to play the patch on and what it is for.
- The web viewer has a Loop button beside the clock, as the desktop viewer does, to play a patch's length round and round; `flyback.loop(on)` sets it for a script.
- The preset site keeps a shared patch brotli-packed, a seventh the size, and sends it that way to a browser that takes it.

### Fixes

- A MIDI device Windows registers again under a number ("2 - Elektron Syntakt") is still the same device, so its learned knobs and MIDI Ins keep hearing it.
- The assistant no longer offers a patch whose wired sound is silent, unless it says the patch starts silent.
- Asked to listen or for a loudness while it cannot hear, the assistant says so rather than quoting a level it never measured.
- An assistant that built a patch and stopped without offering it is asked once to offer it, so the work reaches the canvas.
- A new conversation opens with the patch, so the assistant no longer spends a request asking for it.
- Frames and clips sent back to the assistant say they come from Flyback, so a model no longer thanks the person for them and waits instead of offering the patch.
- A warning the assistant is told names its module (`output1`), so it no longer tries to add a second Output.
- An OpenAI account out of credit is reported at once rather than retried.
- Dialogs fit a narrow window: the margin around one shrinks to nothing before its content is cut off, and a dialog wider than the window scrolls sideways.

## 0.6.0 — 2026-10-01

128 commits since 0.5.1.

### Presets
- Machine Room, on the preset site: techno to jam on, with twenty-four panel knobs that move the picture as well as the sound, a keyboard split into the groove's key and chord stabs, a held low key that builds to a drop, and a drum machine's MIDI clock followed while it runs.
- Flyback Theme is a showcase preset: Flyback's own song, three minutes of synthwave in A minor on a two-channel scope.
- Overworld's verse is on Em Am G Bm, rather than the chords Flyback Theme opens with.
- Whole band, Acid, Mycelium, Bronze, Outrun, Phase, Fracture, Overworld and Vigil last one pass of their arrangement, so they loop where they come round, and Phase goes through its canons again the second time.
- Every shipped preset carries tags, shown and searched on the presets page and in the gallery.
- The preset gallery shows the shipped presets by stills the release drew, rather than drawing each one.
- Presets are listed by name under each heading, the same on the desktop and the web.
- With no startup preset chosen, or one this run does not offer, the editor and the viewer open on Plasma.

### Sound
- The sound is oversampled 2× by default, at half the cost, and Settings → Sound picks none, 2× or 4×; a take, `flyback-cli render` and `flyback-viewer` follow it, and `--oversample` overrides it for one run.
- Sound that keeps falling behind while it plays is worked out a step lower, 4× to 2× to 1×, rather than stuttering; Settings → Sound turns it off, and the web viewer and web editor always do it.
- A Clock In left to follow whatever is plugged in says nothing when no instrument is.
- Time says how long the patch plays for and how far through it the patch is, as `length` and `progress`; the text reads them as `t.length` and `t.progress`.

### Interface
- The status bar and the full-screen stats line name what draws the picture (OpenGL, Direct3D, WebGL or CPU) and what oversampling the sound runs at, and say how many times real time the sound renders at; the op count reads as picture/sound, and modules and wires are no longer counted. Settings → Graphics picks the renderer in one Renderer box.
- A patch with no sound has no Volume on the toolbar, no sound button over a full-screen picture, and nothing of oversampling or render speed anywhere.
- The Output's Volume is on the toolbar, beside the seek bar.
- Emptying the length box beside the seek bar takes the patch's length away; the viewer and the web viewer show no seek bar for a patch that does not say its length, and play it on past three minutes.
- The toolbar's side button puts the preview and the inspector away, giving the canvas their width.
- The editor works on a touch screen: two fingers pan and zoom, a finger held still is a right-click, and the toolbar and panel gain buttons for adding a module, framing the patch and duplicating; the module list and the preset gallery wait for their box to be tapped before bringing up the on-screen keyboard.
- A window too narrow for the canvas beside the preview and the inspector, a tablet or a phone held upright, shows one at a time by the side button, and its toolbar wraps onto more rows.
- The editor starts again with a library folder set under Settings → Files.

### Web
- The presets page lists the presets Flyback ships with, marked as built in, beside the shared ones, and on GitHub Pages alone; a search and the tags narrow both; Play opens one in the web viewer and Edit in the web editor. A shared preset's card has Play as well.
- A shared preset needing a plugin Flyback in a browser lacks is offered only as a download, the presets page naming the plugin; the web viewer refuses one rather than playing it in part, and the gallery lists it with the plugin it needs.
- A shared preset opened once is kept with its still, its stars and everything the preset site said of it, so the gallery lists it and it opens while the site does not answer; one the site has taken down is forgotten.
- The web editor on the preset site sends a letter to Flyback's author, and its gallery opens presets shared there; the copy on GitHub Pages offers neither.
- The web editor's toolbar leads with the Flyback mark, back to the site, and the browser asks before leaving an edited patch; the web viewer's header shows the mark in place of its name.
- Dragging a knob in the web editor recompiles at a pace the page keeps up with, rather than stuttering the sound.
- The web editor's View it plays the patch as edited in the web viewer, in a tab of its own, and the web viewer's Edit it opens what it plays in the web editor.
- The web viewer offers 1920 × 1080 and Picture off, which plays the sound alone; it turns a phone sideways when it goes full screen and keeps the screen on while it plays.
- A Scope, an Analyzer or a Sample in the picture is drawn on the GPU rather than the processor, and in the web viewer and web editor rather than as a flat line.

### Command line
- `flyback-cli save` saves a patch or a shipped preset as `.fbk`, `.fbks` or `.fbkb`, by the extension it is saved to.
- `flyback-cli shot` draws the editor's window with a patch open into a PNG, its picture at the second `--at` names, with no screen and no sound; `--crop` keeps only the canvas around the modules.
- `flyback-cli stills` draws the shipped presets' stills.
- `flyback-cli info` says how long a patch plays, and whether it sets its length.
- `flyback-cli pack` and `check` take `--preset`, and a preset name nobody shipped is answered with the ones there are.
- `flyback-cli plugin describe` says what a `.fbkp` package is and what its code reaches, as the install dialog would, without running it.

### Fixes
- A patch file with a null where a module or a wire belongs is refused on opening; one saved with a byte order mark opens on the preset site and in the web viewer and editor.
- A name, author or description cut to length no longer splits an emoji in two.
- The preset site's search ignores case beyond ASCII.
- Printed as text, a patch keeps its very small numbers, fractional counts, very low notes and quoted descriptions exactly, and names a plugin's module in full where a built-in shares its short name.
- A knob, `off` or back-wire statement inside a def's braces is read as one.
- Turning a knob on the canvas no longer rewrites a number the text shares with other knobs.
- The assistant cannot remove the Output, set a knob past what a float holds, or take a handle the text cannot print; it reads an endpoint's refusal however it is shaped and a token count written with a fraction, and a saved conversation with a field written twice opens as none.
- A key pasted with a trailing space is still kept out of messages, and one pasted into a message stays out of the conversation log.

## 0.5.1 — 2026-09-29

10 commits since 0.5.0.

- The editor finds shared presets and plugins, and sends letters, on the preset site at flyback.nasik2137.uk.
- The web viewer plays on the computer keyboard, with a seek bar, a volume slider, a slider per panel knob, a line saying what the patch is for, resolutions up to 720p, full screen and the editor's preset groups; a preset site preset plays there alone.
- The preset site refuses a bundle that unpacks past 128 MB, keeps its admin cookie to HTTPS, counts an IPv6 visitor by its /64, and `render-presets` reads only the files a preset carries.

## 0.5.0 — 2026-09-29

528 commits since 0.4.0.

### Sharing and plugins
- Presets and plugins people make are shared on a preset site linked from the website, with a picture, a sound, star ratings and a report button; the preset gallery and the plugins window list what it offers.
- A plugins window beside the settings button searches the installed plugins and the shared ones together, says what failed to load, and installs, updates or removes a plugin; opening a `.fbkp` package shows the plugin, its modules and what it reaches, and installs it.
- The shipped plugins have a name, author, description, tags and a preview picture.
- A patch that will not open for want of a plugin offers the one the site has, and opens again once it is installed.
- A plugin folder loads only once you allow it, and a patch or bundle from somebody else reaches only its own files.
- A plugin's preset can carry the sound files and pictures it plays.

### Modules
- The preset site starts with Easy, a plugin of two modules that sound good with nothing wired and never clip: Easy Synth, a whole synth, and Easy Drum, nine drum sounds that each play their own rhythm; Warehouse, three minutes of acid house, is played on both.
- The preset site starts with Figures, three modules that are each a picture and a sound: Plate, Harmonograph and Overtones; Vigil, dark ambient in D phrygian dominant, is played on all three.
- The preset site starts with Fractals, three modules about one point c: Mandelbrot, Julia and Orbit, its sound, with Dive and Julia walk as presets.
- Added Arrangement: up to eight parts get a level in each of up to thirty-two sections of a piece, gliding where asked.
- Added Chord, one of 23 chords on a root, and Auto Chord, the seventh chord on a played note or a step of one of 26 scales; the computer keyboard's Scale layout plays a tonic and one of those scales.
- Added Chance: each note on a gate plays on `gate` as often as a knob says and on `else` the rest of the time.
- Added Arc, part of a ring filled like a dial by its `sweep`.
- Added Crush, a bitcrusher.
- Added Auto remap, a Remap whose ranges are read off its wires; a wire between two different ranges has a mark that puts one in, and a wire swinging past its socket's range is drawn in orange.
- A Sample plays an MP3 as well as a WAV.
- Frequency and delay-time knobs sweep in decades, an oscillator's `freq` reaches from a slow wobble up to 20 kHz, and a panel knob can sweep logarithmically from its menu.
- The Frequency module is gone, and Random is now Noise and the old Noise is Clouds; a patch holding any of the old ones no longer opens.

### MIDI
- Added Clock In, which keeps a patch's beats, tempo and transport to an instrument's MIDI clock.
- The module list adds a plugged-in instrument Flyback knows by name, its clock and a MIDI In per track; the Elektron Syntakt ships known.
- A MIDI In can listen to one channel of its instrument, and a note played over a busy voice gives the voice back when let go.
- A knob's menu learns it and every knob after it in one pass, keeping an instrument's channel.

### Presets
- Dub is now No Sense Dub, roots dub in A minor: a one drop at 74 BPM, a drop to Patois and silence, steppers at 148, a drawbar organ and six panel knobs.
- Tranquility, on the preset site: psytrance in G sharp with Apollo 11 on the radio and alien FM chatter on three panel knobs.
- Irrational: seven orbits, each on a knob, drawing together into an alignment never quite exact.
- Beat you can see and Two echoes join the teaching presets, Mycelium speaks, Slow weather has six panel knobs and thirty minutes, and Plasma is three drifting fields in blue, cream and amber.

### Text patches
- A patch's groups, knob panel, needed plugins, author, tags and description are written in its text and read back.
- A patch written out as text follows its own chain and keeps its arithmetic as arithmetic.
- A pipe lands on `in`, a module's only socket, a position, a module's one color socket, or the socket written `socket: _`, and a def takes its arguments by name, with defaults and a pipe on its `in`.
- Patch text pastes onto the canvas as its modules and groups, and modules copied off a canvas paste into the text view as text.
- A mistake in a text patch is said as what it is and where.

### Command line
- `flyback-cli render` draws the picture on the graphics card with no window, and takes what it is not given from the editor's settings.
- `flyback-cli render`, `print` and `info` take a shipped preset with `--preset`, and `--presets` lists them.
- `flyback-cli modules <module>` describes one module, socket by socket.
- `flyback-cli compare` says whether two patches are the same instrument.
- `install.sh` installs, updates or uninstalls the latest release on Linux, macOS and Windows.

### Viewer and full screen
- A web viewer plays a shipped preset or a patch file in a browser, picture and sound, and each preset on the preset site plays there from its page.
- A patch's knobs can be played over the full-screen picture, which Settings → Graphics sends to another monitor.
- F11 switches the viewer to full screen, and a patch with no picture opens as just its buttons and knobs.
- F3 over a full-screen picture, or `flyback-viewer --stats`, shows its frames a second.
- Settings → Graphics → Controls, or `flyback-viewer --transport bottom`, puts the transport at the bottom and the knobs at the top.

### Assistant
- The assistant keeps its conversation when a knob is turned or an edit undone; only adding or removing a module or a wire starts a new one.
- Stopping the assistant mid-turn no longer breaks the conversation, and it spends fewer tokens.
- Settings → Agent is now Settings → Assistant, where what the assistant is told and what it looks up can each be shown in its conversation.
- An admin key is refused, an exported key is not sent over plain http to another machine, and a message with your key in it is not sent.

### Canvas and interface
- A seek bar on the toolbar and the transports moves the patch's clock along its own length, and stops or loops at its end.
- Every socket and setting on a module says what it is for, in the panel.
- A patched socket in the panel names the socket at the other end of its wire, and a group's socket is its module's own row.
- Shift+drag moves modules into or out of a group, Ctrl+G keeps the one group name among them, and a box's socket is named for the socket inside.
- Double-clicking a box looks inside it without opening it.
- Ctrl+drag takes a wire off an output with any number of wires on it.
- Settings → Canvas → Compact modules puts each input beside an output on one row.
- Dragging the right button on an unpatched input turns its value, and a turning knob holds the pointer still.
- Settings → Files → Library sets a folder where a patch's sound files and pictures are also looked for.
- Saving a preset under a name already saved asks first.
- The status bar's envelope writes to Flyback's author.
- A dragged side panel comes back at the width it was left at.
- Patches, bundles, text files and plugin packages each have an icon, and on macOS a file opened from Finder or the Dock opens in Flyback.
- Usage statistics also count which modules are picked and which editor features a run uses.

### Performance
- Windows draws through the graphics card's own OpenGL, and Settings → Graphics → Driver goes back to Direct3D.
- A large patch's sound runs more than twice as fast, in the editor, the preset gallery and a render.
- A large patch no longer freezes the window while its picture is rebuilt, and an opened patch starts its sound and picture together.
- The preset gallery opens faster, and keeps its pictures between runs.
- AVI clips encode three times faster.

### Fixes
- Noise no longer sticks at full level after a day of playing, and the picture no longer stutters after hours.
- Fracture's sparks light the right squares.
- A malformed text patch is refused instead of closing the editor.
- Renaming a module or a group puts the caret beside the name.

## 0.4.0 — 2026-09-21

256 commits since 0.3.0.

### Updates
- Flyback updates itself: it checks for a signed release at startup, installs it the next time it starts and shows what changed. On by default, in the new Settings → Updates tab.
- Settings → Files picks what opens a .fbk, .fbkb or .fbks file: nothing, the editor or the viewer.
- Flyback counts how it is used, and nothing about you, your machine or your patches. On by default, in the new Settings → Usage tab.

### Plugins
- A plugin built for a Flyback that has since moved on is left out at startup, and About says whether the plugin or Flyback is the one to update.
- A plugin can paint its own module's background, in the new Settings → Canvas tab.
- Settings → Sound and Settings → MIDI name the plugin playing the sound and hearing the keyboard.

### Modules
- Added Stroke, Fade, Wander, Drum, Hiss, Bell and FM to Voice.
- Added Desk (a four-channel mixer), Duck (a sidechain) and Echo (a delay counted in steps of the tempo).
- Added Send and Receive, which carry a signal across the patch on a named bus.
- Added Expression, one block that computes a formula you type over its four inputs. Arithmetic in the text view is one, and Add, Multiply, Floor and the other one- and two-input Maths modules are Expressions now.
- Added Trails, Blur, Transform, Ink and Vignette for the picture, and Tune, a Quantiser and a Note in one.
- Added Text to Picture: lines of text in one of two pixel fonts, typed out by a signal.
- Euclid has a `stroke` output, and Tempo has `beats`.
- Added the Mastering plugin: EQ, Width, Crossover, Compressor, Limiter, Maximizer and a LUFS meter.
- The computer keyboard can be laid out by scale, chosen on any MIDI In, and Settings → MIDI picks what the first MIDI In gets.
- Filter, Random, Slew, Drive, Delay and Reverb are built into Flyback, so a patch can use them with no plugin installed.
- Mixer, Desk, Send and Receive have a section of their own, Routing.

### Presets
- Mycelium: a psybient track of ninety-six bars, and the largest preset.
- Bronze: a gamelan in a five-note pelog tuning, with a mandala struck by the same beats.
- Outrun: a synthwave track under a drawn scene of a sun, a ridge and a grid.
- Phase: phase music after Steve Reich, with a picture of two dials.
- Fracture: drum and bass at 170 with a synthesized break, chopped and reversed.
- Dub: dub techno to play, with four keys of chord and eight panel knobs.
- Overworld: a chiptune track under a side-scroller drawn a pixel at a time.
- Captions, Dodge (a game played on the keys Z to M) and Duck join the Picture and Effects plugins.
- Acid is a whole track of a hundred and twenty-eight bars, Whole band is a whole song, and Slow weather is rebuilt around five feedback loops.
- The other presets are rebuilt on the new modules, a seventh to a third fewer modules in the big ones, sounding and looking the same, and the teaching presets are updated.
- The preset button opens a gallery of tiles that filters as you type and plays a preset when the pointer rests on it, sorted under headings, with your own presets saved at the end.
- Settings → Graphics picks which preset Flyback opens on.

### Recording and export
- Recording counts in and starts at zero, and exports MP4, WebM, MOV, MP3, M4A and FLAC through ffmpeg; `flyback-cli render` takes the format from the extension, and `--loudness` reports LUFS.
- A Scope or an Analyzer is drawn in an exported clip.

### Viewer
- A third program, `flyback-viewer`, opens a patch and plays it: picture and sound, no editor, nothing written.

### Assistant
- The assistant is told what every module does again, within a budget Settings → Agent sets.
- Settings → Agent has a Probe this model button.
- The assistant can change the largest presets and read the presets for ideas.
- A long block in the transcript arrives folded, every frame the assistant renders is shown under its caption, and the panel is a column beside the patch.

### Canvas and interface
- Ctrl+scroll, Ctrl+plus and Ctrl+minus change the text view's font size, and Ctrl+0 resets it.
- A module wears its category's color and a mark of its own, drawn the same on the canvas, in the module list and in the panel.
- Ctrl+Shift+L, or Ctrl+click on Tidy, lays out only the selected modules.
- A toolbar button swaps the preview and the canvas.
- Ctrl+P pauses and plays the patch, and the full-screen preview has the viewer's controls.
- An Expression's formula is red while it does not read, and says what stopped it.
- Unsaved work survives a crash and is restored at the next start.
- Ctrl+B switches a module or a box off, and holding the right button does it until you let go.
- About has a bitcoin address to donate to, as a QR code.
- Flyback reopens as you left it: window, panels, text view and swapped preview.
- Ctrl+O and Ctrl+S open and save, and Ctrl+D duplicates the selection.
- Esc backs out of a drag on the canvas.
- The status bar shows the time as minutes and seconds, as in 1:05.25.

### Performance
- An output with no wire on it no longer costs anything, and the big presets run 2–19% fewer operations a sample.

### Fixes
- Opening a patch takes the sound back to zero along with the picture.
- A list on a module's panel keeps a pick back to the option it opened on.
- A filter, reverb, delay or loop with silence going into it no longer costs more than one with a signal, which could make a patch with resting parts crackle.
- Tidy no longer mislays modules on a patch too tall or too wide for the canvas.
- A bundle saved by a newer Flyback, or using a module you do not have, is refused rather than opened as a partial patch that the next save would write over it.
- Answering "Save…" and then saving a text copy no longer closes the patch as if it had been saved.
- Fading Volume to zero during a recording no longer stops the file there.
- A module moved with a middle-button pan or a zoom in the middle of the drag stays under the pointer, and the move can be undone.
- In text, `tempo(bpm: 104).beats` is read rather than dropped for the first output, anything left on a line after its statement is a complaint, and `%` takes the remainder Modulo does.
- Flyback no longer closes while the settings window is open.
- A corrupt sample or picture, a number too large for a number box, Escape after "Learn MIDI controller" found no device, and a frame too large for `flyback-cli render --size` are reported rather than crashing.
- Sign answers 0 for a value that is not a number, and agrees with the GPU about an infinite one.
- The macOS bundle carries the real version.
- A Flyback built from a source archive or a plain `docker build` no longer updates itself or counts its use.
- Several other bugfixes.

## 0.3.0 — 2026-09-17

71 commits since 0.2.0.

### Feedback loops
- Loops now draw as well as sound. A loop carries each pixel's value from the previous frame, on both the CPU renderer and the GPU shader.
- Removed the Unit Delay module. The wire that closes a loop is the delay, and the canvas draws it dashed.
- A module can be wired to itself, and the wire is drawn beneath the module.
- The wire a loop is cut at no longer changes when a module is dragged. Wires whose input sits left of their output are drawn as a U-turn.

### Knobs and MIDI
- A patch carries a panel of knobs, shown under the canvas with Ctrl+K. Knobs can be added, renamed and removed, and reordered by dragging their names or from their menu.
- Any unwired socket can follow a knob over its own range: click the knob's name, then socket rows on the canvas. The inspector shows a linked socket's knob and range.
- Turning a knob on screen or on a bound MIDI controller changes the playing patch without a recompile. A knob learns its controller from its menu, and the MIDI settings tab chooses whether a controller jumps or picks up.
- The panel wraps knobs onto more rows and is resized by dragging the splitter above it.

### Modules
- Added Random (white and pink noise, stepped or drifting values), Slew, Decay and Euclid to Voice.
- Added String, a Karplus-Strong plucked-string voice.
- Added Layer (eight blend modes through a mask) and Line (distance to a segment) to Picture.
- Added Analyzer, which charts the spectrum of the audio output on a log frequency axis.
- Added the Euclid kit preset. Played is rebuilt as four plucked strings into a reverb and moves to the Effects plugin.
- The Output loses its scan knobs, and the speakers are always evaluated at the origin. The picture is heard through a Scan instead, and Coordinates gains an `aspect` output.
- The Output's gain is renamed Volume. Turning it to zero closes the audio device, which replaces the Audio on/off toggle.
- Color inputs, and the Output's left and right, lose a slider that could only offer a grey or a hum, and take a wire only.

### Performance
- The CPU runs a patch as compiled IL once it has been built, and interprets it until then with no audible or visible hand-over. Frames run 1.5–2.1x faster and audio callbacks about 1.7x. A knob move rebinds without recompiling, and `--interpreted` keeps a run on the interpreter.

### Settings
- The settings window has a tab per section (Graphics, Recording, Sound, MIDI and Agent) with Save and Cancel. Choices are kept in `output.json` beside `assistant.json` and applied at startup.
- Graphics: output size, now with 1440p, 4K, 4:3, square, portrait and ultrawide; GPU or CPU rendering; and an optional cap on the preview's frame rate. The live sound's aspect follows the chosen size.
- Recording: a take's frame rate and JPEG quality.
- Sound: latency and the output device, applied on Save while the sound carries on. WASAPI, CoreAudio and ALSA list their devices, and System default follows the system's default device when it changes.
- Agent: how many turns a conversation may have.

### Recording and playback
- Record and Rewind move from the Output's panel to the toolbar, with glyphs, and Ctrl+R starts or stops a take.
- Removed the Output panel's Export button. `flyback-cli render` writes the same files.
- Rewind clears the playing program's memory on the audio thread, so it no longer sets off a loud, clipped burst.

### Assistant
- Conversations are saved with their patch: inside a bundle, or alongside a `.fbk`/`.fbks` in the user's data folder.
- Added a New conversation button that starts over on the same patch.
- None can be picked as a provider, and a saved provider that fails to load falls back to None.

### Opening files
- Open a patch by dropping it on the window or passing it on the command line.
- macOS opens `.fbk`, `.fbkb` and `.fbks` from Finder. Linux gets a `.desktop` file and MIME package for "Open With".

### Command line
- Added `print`, which writes any patch as text, with `--check` to confirm the printing compiles to the same program.
- Added `modules`, which lists the installed modules by provider, with `--json`.
- `check --strict` fails on warnings, `pack` supports `--json`, and the CLI supports shell completion.

### Canvas and interface
- The middle button pans while a wire or other drag is in progress, and the drag carries on afterwards.
- A dialog raised while the window is in the background flashes the taskbar, dock or window-list entry. Every dialog casts a shadow.
- The status bar shows the preview's frames per second and which renderer is actually drawing.
- The layout places a group as a single block, and a tidied patch is centered on the canvas.
- The canvas is 15000×10000, and zoom goes out to an eighth.
- Ctrl+E opens every group in the selection, and Ctrl+Shift+E closes them.
- Plugin information moves from the status bar into About. The status bar shows the report on the left and wires and time on the right.
- A printing of a patch with no bindings starts on its first statement rather than a blank line.

## 0.2.0 — 2026-09-10

76 commits since 0.1.0.

### Text language and live coding
- Added a text language that parses to a patch: lexer, parser, binder and step notation, specified in `docs/language.md`.
- Added a printer that writes any patch back out as text, with line breaks laid out automatically.
- Added the `.fbks` source format, and patches can be saved as it. Bundles are now `.fbkb`.
- Added a code view built on AvaloniaEdit, with line numbers, error highlighting, current-line marking and syntax coloring.
- The opened file decides who owns the patch. With a `.fbks` the text is the document and Ctrl+Enter builds it onto a locked canvas. With a `.fbk`, bundle or preset the graph owns it and the text view shows a read-only printing.
- Added "Edit on the canvas" to hand ownership back from the text to the graph without saving a file.
- Modules keep their names and their state across a rebuild, so editing a playing patch no longer restarts every voice or empties every delay line.
- The caret selects a module in the inspector. Knob changes, sequencer tunes, scales, files and plugin fields are written back into the text where it already says them, and number boxes update the text as you type or scroll.
- Plugin fields are now part of the language, so printing a patch no longer loses them.
- Picking a preset while the text view is showing opens it as text, and loading a document no longer switches views.

### Undo
- One undo covers one action, whether that was a drag, a word typed or a document arriving, across both the text and the canvas.
- Ctrl+Z waits for a drag on the canvas to finish. Redo after an undo that crosses between text and canvas uses whichever stack still has the step.

### Assistant
- The assistant now builds patches by writing the text language rather than through graph calls.
- Added a Gemini adapter. Gemini models hear the patch's sound themselves instead of relying on a second model to describe it.
- Providers declare their own settings (text, list or switch), and the shell only draws them.
- Model lists come from probing the endpoint rather than a hardcoded list, which also replaces a default model that no longer accepted new keys.
- Added an optional setting that logs each conversation to its own file.
- Closing Settings any way other than Save restores the previous values.
- Tools are now defined as single entries of name, description, handler and availability.

### Performance
- Video rendering splits the program into per-frame, per-row and per-pixel stages, so work that can't vary between pixels runs once per frame or row. Renderer speedups range from 1.22x to 4.61x on the bundled presets, and audio is 3–8% faster.

### Modules
- Scope: the window is no longer capped at two seconds.
- Sequencer: the gate length now stops at half a step whether set by knob or wire.
- RGB starts out white instead of black.
- Knobs that count things now snap to whole numbers.
- Scan no longer asks for a wire into its clock socket.
- Fixed the descriptions of MIDI In's voice field and the Probe's LFO window.

### Interface
- The inspector gives a knob's reading its own wider column to the left of its number box, with bar widths matched across a module.
- The preview box hides when it could only show black, and gives its space to the inspector.
- The assistant footer no longer repeats a stale notice once a key is present.
- The computer keyboard stops acting as an instrument while the code editor has focus.
- Opening or saving a patch clears the preset list's selection.
- Added a glyph button in front of the preset picker, and moved the program group next to the patch controls.
- Added shared typography steps next to colors, and a single grey for secondary text.

### Presets
- Shipped presets no longer store module coordinates. They're placed by the automatic layout.

### Platform and internals
- Merged the sound and MIDI plugins into one plugin per platform: `WinIO`, `MacIO` and `LinuxIO`.
- Split the node editor into one class across a file per region.
- Unified the five routes by which a patch document arrives: its name, file kind and asset lookup now travel together.
- Renamed `PatchIo` to `PatchIO`, and added tests for the CLI patches, live values, choice fields and the image library.

## 0.1.0 — 2026-08-31

First release.

### Engine

- One patch makes both a picture and a sound, compiled to one flat program run per pixel and per sample, on the GPU where there is one.
- A patch may loop back on itself, and feedback modules read the previous frame.

### Modules

- Sources, oscillators, patterns, space, color, maths, envelopes, sequencers and output, with time and coordinates normalled into the sockets that want them.
- Sequencer, Mixer, ADSR, Quantizer, Sample & Hold, a sample player, Noise, Scan, Scope and Probe.
- Picture, Voice and Effects plugins: shapes, fractals, cells and palettes; filter, drive, fold and supersaw; reverb, delay, chorus, flanger and phaser.
- MIDI In plays up to eight voices from a keyboard on Windows, macOS and Linux.

### Presets

- Twenty presets, from one-idea teaching patches like Plasma and Loop to the Nebula, Played and Whole band showcases, plus Acid, Space and Marble from the plugins.

### Editor

- A node editor with re-patching, wire-to-add, marquee select, copy and paste, groups, automatic layout, and undo and redo.
- Live preview, full screen, live recording, and export to AVI, JPEG and WAV.
- A patch saves as `.fbk`, or as a `.fbkp` bundle with its samples and pictures.

### Assistant

- An OpenAI assistant that edits the patch and can hear it, with its key kept in the system's secret store.

### Command line

- `flyback-cli` renders an image, a movie or a WAV, and checks, inspects and packs a patch.

### Platforms

- Self-contained builds for Windows and macOS on x64 and arm64, and for Linux on x64.
