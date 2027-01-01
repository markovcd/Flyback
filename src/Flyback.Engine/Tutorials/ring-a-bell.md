# Ring a bell

From: Empty

Two sines, one shaking the other fast enough to turn it into metal, played as a slow tune in a big room.

## A plain tone

Add a Sine, turn its freq to 330, its amp to 0.5, and wire it into the Output's left. The plainest sound there is.

```fbks
sine(freq: 330, amp: 0.5) |> out.left
```

## Shake it

Add a second Sine, turn its freq to 1155 and its amp to 0.3, and wire it into the first one's phase. It pushes the first sine ahead and pulls it back 1155 times a second, far too fast to hear as a wobble. What you hear is a new color: the two pitches do not divide evenly, and that is what metal sounds like.

```fbks
sine(freq: 330, amp: 0.5, phase: sine(freq: 1155, amp: 0.3)) |> out.left
```

## Strike it

Add a Stroke and turn its rate to 0.5, one hit every two seconds. Wire it into the amp of both sines. The bell rings and dies away, and because the shaking dies away with it, each hit starts bright and ends as the plain tone, the way a real bell does.

```fbks
let strike = stroke(rate: 0.5)
sine(freq: 330, amp: strike, phase: sine(freq: 1155, amp: strike)) |> out.left
```

## Play a tune on it

Add a Note Sequencer and a Note. Turn the sequencer's rate to 0.5, in step with the Stroke, and wire its out into the Note's note. Wire the Note's hz into the first Sine's freq. Add an Expression, type `a * 3.5` as its formula in its inspector, wire the Note's hz into its a, and the Expression into the second Sine's freq. The two keep the same distance whatever the note, so the bell keeps its metal.

```fbks
let strike = stroke(rate: 0.5)
let pitch = notes(rate: 0.5) |> note(note: _)
sine(freq: pitch, amp: strike, phase: sine(freq: pitch * 3.5, amp: strike)) |> out.left
```

## Hang it in a hall

Add a Reverb between the first Sine and the Output. Turn its size and its decay to 0.9 and its mix to 0.5, wire its out into the Output's left and its wide into the Output's right.

```fbks
let strike = stroke(rate: 0.5)
let pitch = notes(rate: 0.5) |> note(note: _)
let hall = sine(freq: pitch, amp: strike, phase: sine(freq: pitch * 3.5, amp: strike)) |> reverb(size: 0.9, decay: 0.9, mix: 0.5)
hall |> out.left
hall.wide |> out.right
```

## See it ring

Shake a picture the same way. Add a Rings and wire it into the Output's color. Add a third Sine with its freq at 6, wire the Stroke into its amp, and wire it into the Rings' offset. The rings shiver at each strike and settle as the bell does.

```fbks
let strike = stroke(rate: 0.5)
rings(offset: sine(freq: 6, amp: strike)) |> out.color
```
