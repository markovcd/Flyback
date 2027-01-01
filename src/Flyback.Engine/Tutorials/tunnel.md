# Fly down a tunnel

From: Empty

A checkerboard bent into an endless tunnel, flown down, twisted, lit from the near end and colored by depth, with the wind that goes with it.

## Bend a checkerboard

Add a To polar, an Expression and a Checker. In the Expression's inspector, type the formula `a / pi`. Wire the To polar's angle into the Expression's a, and the Expression into the Checker's x, so that once round the middle runs from -1 to 1. Wire the To polar's radius into the Checker's y, and the Checker into the Output's color. The squares go round the middle like a dartboard.

```fbks
let polar = polar()
checker(x: polar.angle / 3.1416, y: polar.radius) |> out.color
```

## Give it depth

Add a second Expression with the formula `1 / a`. Wire the radius into its a, and the Expression into the Checker's y in place of the radius. One over the radius is how perspective works: the closer to the middle, the further away, and the dartboard is now a tunnel.

```fbks
let polar = polar()
checker(x: polar.angle / 3.1416, y: 1 / polar.radius) |> out.color
```

## Fly

Add a Time. Change the second Expression's formula to `1 / a + b` and wire the Time's t into its b. Every wall slides toward you, and there is always more of it.

```fbks
let polar = polar()
checker(x: polar.angle / 3.1416, y: 1 / polar.radius + t) |> out.color
```

## Twist it

Add a Sine, and turn its freq to 0.1 and its amp to 0.3. Change the first Expression's formula to `a / pi + b / c`, wire the Sine into its b and the To polar's radius into its c. The further off a wall is, the further round it turns, one way and then the other.

```fbks
let polar = polar()
let bend = sine(freq: 0.1, amp: 0.3)
checker(x: polar.angle / 3.1416 + bend / polar.radius, y: 1 / polar.radius + t) |> out.color
```

## Lose the far end

Add a third Expression with the formula `a * b`. Wire the Checker into its a, the To polar's radius into its b, and the Expression into the Output's color. The far end goes dark, and the tangle of squares in the middle goes with it.

```fbks
let polar = polar()
checker() * polar.radius |> out.color
```

## Color by depth

Add an HSV. Wire the second Expression, the one with the Time in it, into its hue, the third into its value, and the HSV into the Output's color. Each length of tunnel has a color of its own, and carries it past you.

```fbks
let polar = polar()
let along = 1 / polar.radius + t
color.hsv(hue: along, value: checker(y: along) * polar.radius) |> out.color
```

## The wind

Add a Noise, a Filter and a Remap. Wire the Noise's pink into the Filter's in, and the Filter's low into the Output's left. Wire the Sine into the Remap's in and turn its in low to -0.3, its in high to 0.3, its out low to 200 and its out high to 1200. Wire the Remap into the Filter's cutoff. One sine now leans the tunnel and raises the wind.

```fbks
let bend = sine(freq: 0.1, amp: 0.3)
let gust = remap(in: bend, in_low: -0.3, in_high: 0.3, out_low: 200, out_high: 1200)
noise().pink |> filter(cutoff: gust) |> out.left
```
