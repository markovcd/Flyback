# Following music by ear: what is left

Written on 2026-12-28, against `main` at `50ff853`. It is on TODO.md; take it off there, and delete this file, in the commit that lands the last of it.

- **Kind:** Plan
- **Status:** The beat itself has landed: Beat Follow for a gate of hits, and a Clock In on the heard beat for music with no clear kick (ADR-0246)

## Where the bar starts

Nothing in the sound input says which beat is the first of a bar, so beat 0 is wherever the beat was found, and a sequencer of sixteen steps starts anywhere in the bar. A person can hear it. A tap on the first beat, from a panel Button (ADR-0205) or a drum pad, could move beat 0 there. Open: whether that is a socket on the Clock In, which an instrument's clock has no use for, or a small module after it that shifts `beats` to the last tap.

## Half and double tempo

`BeatOdds` weighs every tempo from 57 to 180 BPM and leans toward 120, so a slow song with busy eighths can be heard at twice its tempo (Ninth Wave's 84 comes out as 168). Of the 69 songs it followed out of 99 from the GTZAN set, 13 were at half or double the tempo a person marked. A patch can halve `beats` with a Divide. If a tap lands for the bar, two taps a bar apart could settle the octave as well.

## A real microphone

Measured only on files, through `flyback-cli beats` and `render --input`. Left to try:

- a phone and a laptop hearing a speaker across a room;
- the delay, which `nudge` corrects by hand. The beat is given ahead by the samples waiting in `LineInFeed`, but no backend reports its own input latency. The page adds the worklet's cushion on top, so a default `nudge` there may need measuring;
- a phone's own speaker beside its microphone, where the patch can end up following itself.
