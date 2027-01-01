# A drum machine

From: Empty

A kick, a snare and a hat, each on a rhythm made by sharing its hits out evenly across sixteen steps, and a picture they play.

## Sixteen steps

Add a Tempo and a Euclid. Wire the Tempo's beats into the Euclid's in, turn its steps to 16 and its hits to 4. Its rate of 4 makes each step a sixteenth, so the sixteen are one bar, and the four hits land as far apart as they can: one on every beat.

```fbks
tempo().beats |> euclid(steps: 16, hits: 4)
```

## A kick

Add a Drum. Wire the Euclid's stroke, which jumps up at each hit and falls away after it, into the Drum's level, and the Drum into the Output's left.

```fbks
let four = tempo().beats |> euclid(steps: 16, hits: 4)
drum(level: four.stroke) |> out.left
```

## Hats

Add a second Euclid on the same beats, with 16 steps and 7 hits, and a Hiss with its level wired to that Euclid's stroke. Seven into sixteen does not go evenly, and that is the trick: the gaps come out as twos and threes, and the hat swings against the kick. Add a Mixer: the Drum into its in 1, the Hiss into its in 2 with level 2 at 0.3, and the Mixer into the Output's left.

```fbks
let beat = tempo().beats
let four = beat |> euclid(steps: 16, hits: 4)
let seven = beat |> euclid(steps: 16, hits: 7)
mixer(in_1: drum(level: four.stroke), in_2: hiss(level: seven.stroke), level_2: 0.3) |> out.left
```

## A snare, turned round

Add a third Euclid with 16 steps and 2 hits. Left alone it would land on beats one and three, on top of the kick; turn its rotate to 4 and it lands on two and four. Add a second Hiss for the snare, with its cutoff at 1900 and its band set to Band in its inspector. Wire the Euclid's stroke into its level, and the Hiss into the Mixer's in 3.

```fbks
let beat = tempo().beats
let four = beat |> euclid(steps: 16, hits: 4)
let seven = beat |> euclid(steps: 16, hits: 7)
let two = beat |> euclid(steps: 16, hits: 2, rotate: 4)
let snare = hiss(level: two.stroke, cutoff: 1900, band: "band")
mixer(in_1: drum(level: four.stroke), in_2: hiss(level: seven.stroke), level_2: 0.3, in_3: snare) |> out.left
```

## Another groove

Turn the kick's hits to 5 and the Tempo's bpm to 104. The kick now leans ahead of the beat and comes back to it at the top of the bar. Every pair of hits and rotate is a rhythm, so this is the place to stop and try some.

```fbks
let beat = tempo(bpm: 104).beats
let five = beat |> euclid(steps: 16, hits: 5)
drum(level: five.stroke)
```

## See it

Add a Checker and an HSV. Wire the index of the hat's Euclid, which climbs from 0 to 1 across the bar, into the HSV's hue, the stroke of the kick's into its value, and the Checker into its saturation. Wire the HSV into the Output's color. The squares flash on every kick and go round the color wheel once a bar.

```fbks
let beat = tempo(bpm: 104).beats
let five = beat |> euclid(steps: 16, hits: 5)
let seven = beat |> euclid(steps: 16, hits: 7)
color.hsv(hue: seven.index, saturation: checker(), value: five.stroke) |> out.color
```
