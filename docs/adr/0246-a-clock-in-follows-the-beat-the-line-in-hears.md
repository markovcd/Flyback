# ADR-0246: A Clock In follows the beat the Line In hears

**Status:** Accepted · 2026-12-28 · *user-directed* · extends
[0139](0139-a-patch-keeps-to-an-instruments-clock.md) and
[0178](0178-a-line-in-hears-the-microphone-while-the-sound-plays.md)

## Context

A VJ plays Flyback to music from a microphone. Beat Follow keeps time to a gate
of hits, so it needs a drum Hits can pick out. Of 99 songs from the GTZAN set,
the two together kept time with 30; broken beats, and music with no kick, were
lost.

## Decision

**The heard beat is one more source for a Clock In**, picked in `follows` beside
the instruments and saved as `line-in`. It writes the same five live inputs an
instrument's clock does, so `nudge`, the smoothing and everything patched to a
Clock In work unchanged. A fresh Clock In never picks it, since following it
opens the microphone.

**`HeardBeat` listens in the sound's renderer**, a frame at a time, in three
stages:

- `OnsetStrength`: twelve band-pass filters from 50 Hz to 10 kHz, and how much
  the log of each one's level rose, summed a hundred times a second. Any note
  struck counts, not only a drum, and nothing depends on the volume.
- `BeatOdds`: how likely each tempo from 57 to 180 BPM is, at each point of its
  beat, given all heard so far (the bar pointer model of Whiteley, Cemgil and
  Godsill, 2006, over the states of Krebs, Böck and Widmer, 2015).
- `HeardBeat`: starts to count once that has been sure for a second, then leans
  toward it, and moves only when it has stayed elsewhere for two beats. In a
  break it carries on at the last tempo.

It is written from the papers. The well-known open trackers are GPL.

**In the renderer rather than on the capture's thread**, so the desktop, Android,
the page and `render --input` hear the same beat from the same sound. How far the
renderer is behind the capture is known, and the beat is given ahead by it.

**The picture may follow it alone.** The microphone opens when either program
reads the heard beat, and the sound's renderer listens even where the sound does
not.

**`flyback-cli beats` says what is heard in a file**, so it can be checked and
tuned with no microphone.

## Alternatives

Autocorrelating the last few seconds of onsets and steering a phase toward the
strongest is simpler, but tempo and phase are then two guesses that disagree at
each change. The model weighs them together. A neural tracker scores higher and
needs a package and a model file (ADR-0019).

## Consequences

- Of the same 99 songs, a Clock In keeps time with 69: 56 at the tempo a person
  marked and 13 at half or double it. Keeping time is an F-measure over 0.8
  against the marked beats, within 70 ms, after the first eight seconds. The beat
  is found in about three seconds, and in nine songs of ten within seven.
- Classical music is followed about half the time, the least of the ten genres.
- Where the bar starts is not known. That and the octave are in [the handoff](../handoff/tempo-following.md).
- A sound that follows it plays on one core, as one with a Line In does.
- What the speakers play reaches an open microphone, so a patch can follow
  itself; the module's help asks for headphones.
