# Switches and buttons

From: Empty

A kick, a bass note and a drum roll you bring in by hand: a switch for what stays on, a button for what lasts as long as you hold it.

## A kick

Add a Tempo, a Stroke and a Drum. Wire the Tempo's beats into the Stroke's in, the Stroke's out into the Drum's level, and the Drum's out into the Output's left: a kick on every beat.

```fbks
tempo().beats |> stroke() |> drum(level: _) |> out.left
```

## A switch for it

Add a Mixer, wire the Drum into its in 1 and the Mixer into the Output's left. Show the knob panel with Ctrl+K, add a knob with +, click the Mixer's level 1 on the canvas and press Esc. Then open the knob's menu with the dots under it and pick Play as → Switch. Click it: the kick goes at one click and comes back at the next.

```fbks
panel kick = 1, switch
tempo().beats |> stroke() |> drum(level: _) |> mixer(in_1: _, level_1: kick) |> out.left
```

## A bass note, switched on its own

Add a Saw with its freq at 55 and its amp at 0.3, and a Filter with its cutoff at 300. Wire the Saw into the Filter and the Filter's low into the Mixer's in 2. Add a second knob for the Mixer's level 2 and play it as a switch too. Two switches are a small arrangement: kick alone, bass alone, both, or neither.

```fbks
panel kick = 1, switch
panel bass = 0, switch
let hits = tempo().beats |> stroke() |> drum(level: _)
let low = saw(freq: 55, amp: 0.3) |> filter(cutoff: 300)
mixer(in_1: hits, level_1: kick, in_2: low, level_2: bass) |> out.left
```

## A button for a roll

Add a second Stroke on the Tempo's beats with its rate at 4, and a Hiss with its level wired to it and its cutoff at 3000. Wire the Hiss into the Mixer's in 3. Add a third knob for the Mixer's level 3 and pick Play as → Button. A button is on only while you hold it, so the roll lasts as long as your finger does.

```fbks
panel kick = 1, switch
panel bass = 0, switch
panel roll = 0, button
let beat = tempo().beats
let hits = beat |> stroke() |> drum(level: _)
let low = saw(freq: 55, amp: 0.3) |> filter(cutoff: 300)
let fill = beat |> stroke(rate: 4) |> hiss(level: _, cutoff: 3000)
mixer(in_1: hits, level_1: kick, in_2: low, level_2: bass, in_3: fill, level_3: roll) |> out.left
```

## The button turns the picture too

Add a Checker and wire it into the Output's color. Click the button's name on the panel, click the Checker's size on the canvas and press Esc. In the Checker's inspector, have the size follow the button from 4 to 16: the first number is the button let go, the second the button held. The squares shatter while the roll plays and close up again after it.

```fbks
panel roll = 0, button
checker(size: roll(4..16)) |> out.color
```

## Play them by hand

With a pad controller plugged in, open a switch's menu, pick Learn MIDI controller and hit a pad. The pad now flips the switch, or holds the button, and the patch saves which pad it was. Without one, click them with the mouse, or go full screen and show the knobs over the picture.
