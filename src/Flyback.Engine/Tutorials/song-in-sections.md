# A song in sections

From: Empty

A kick, a clap and a bass line, brought in and out by an Arrangement across an intro, a break and a drop, with a picture that follows the song.

## A kick

Add a Tempo, a Stroke and a Drum. Wire the Tempo's beats into the Stroke's in, the Stroke's out into the Drum's level, and the Drum's out into the Output's left. A Stroke is one hit for every beat it is handed, so this is a kick on every beat at 120 bpm, heard in both ears.

```fbks
tempo().beats |> stroke() |> drum(level: _) |> out.left
```

## A clap on two and four

Add a second Stroke and a Hiss, which is noise through a filter. Wire the Tempo's beats into the Stroke, and turn its rate and its offset to 0.5: one hit every two beats, half of that late. Wire it into the Hiss's level, turn the Hiss's cutoff to 1900 and set its band to Band in its inspector. Add a Desk to mix the two: wire the Drum into the Desk's left 1, the Hiss into its left 2, the Desk's left into the Output's left and its right into the Output's right.

```fbks
let beat = tempo().beats
let kick = beat |> stroke() |> drum(level: _)
let clap = beat |> stroke(rate: 0.5, offset: 0.5) |> hiss(level: _, cutoff: 1900, band: "band")
let desk = desk(left_1: kick, left_2: clap)
desk |> out.left
desk.right |> out.right
```

## A bass line

Add a Note Sequencer, a Note, a Saw and a Filter. Wire the Tempo's beats into the sequencer's in and turn its rate to 2, for two notes a beat. Wire its out into the Note's note, the Note's hz into the Saw's freq, and the sequencer's gate into the Saw's amp, so the saw is silent between notes. Turn the Note's octave to -2 to put the tune under the drums, wire the Saw into the Filter, turn its cutoff to 400, and wire its low into the Desk's left 3.

```fbks
let beat = tempo().beats
let kick = beat |> stroke() |> drum(level: _)
let clap = beat |> stroke(rate: 0.5, offset: 0.5) |> hiss(level: _, cutoff: 1900, band: "band")
let riff = beat |> notes(rate: 2)
let bass = riff |> note(note: _, octave: -2) |> saw(freq: _, amp: riff.gate) |> filter(cutoff: 400)
let desk = desk(left_1: kick, left_2: clap, left_3: bass)
desk |> out.left
desk.right |> out.right
```

## Sections

Add an Arrangement. Wire its part 1 into the Desk's level 1, its part 2 into level 2 and its part 3 into level 3. In its inspector, give it six sections and fill in a row of levels for each part: the kick 1 1 1 0 1 1, the clap 0 1 1 0 1 0, the bass 0 0 1 1 1 0. Each section lasts eight seconds, four bars at 120 bpm: the kick alone, the clap joins, the bass joins, a break with the bass alone, everything again, and the kick alone to lead back round to the start.

```fbks
let song = arrangement() [
    1 1 1 0 1 1 |
    0 1 1 0 1 0 |
    0 0 1 1 1 0 ]
let beat = tempo().beats
let kick = beat |> stroke() |> drum(level: _)
let clap = beat |> stroke(rate: 0.5, offset: 0.5) |> hiss(level: _, cutoff: 1900, band: "band")
let riff = beat |> notes(rate: 2)
let bass = riff |> note(note: _, octave: -2) |> saw(freq: _, amp: riff.gate) |> filter(cutoff: 400)
let desk = desk(left_1: kick, level_1: song, left_2: clap, level_2: song.part_2, left_3: bass, level_3: song.part_3)
desk |> out.left
desk.right |> out.right
```

## Ease in

Turn the Arrangement's fade to 0.25. A part coming in now swells up across the first quarter of its section, and one leaving dies away, instead of starting and stopping on the bar.

```fbks
let song = arrangement(fade: 0.25) [
    1 1 1 0 1 1 |
    0 1 1 0 1 0 |
    0 0 1 1 1 0 ]
let kick = tempo().beats |> stroke() |> drum(level: _)
let desk = desk(left_1: kick, level_1: song)
desk |> out.left
```

## See the song

Add an HSV and an Expression, and type `a * b` as the Expression's formula in its inspector. Wire the Arrangement's progress into the HSV's hue and the HSV into the Output's color. Wire the kick's Stroke into the Expression's a, the Arrangement's part 1 into its b, and the Expression into the HSV's value. The screen flashes on every kick, its color sweeps round the wheel through each section and starts again at the next, and it goes dark for the break, where the kick sits out.

```fbks
let song = arrangement(fade: 0.25) [
    1 1 1 0 1 1 |
    0 1 1 0 1 0 |
    0 0 1 1 1 0 ]
let hit = tempo().beats |> stroke()
color.hsv(hue: song.progress, value: hit * song) |> out.color
```
