Feature: A patch keeps time with music that has no clear kick
  A Clock In can follow the beat in the music the Line In hears. It listens for
  every note struck rather than for a kick, so chords alone are enough. It takes a
  few seconds to find the beat, and then carries on through a break.

  Specified by ADR-0246.

  Scenario: Chords with no kick give the beat
    Given a Clock In follows the beat the Line In hears
    When it hears 12 seconds of chords at 100 BPM, with no kick
    Then from 5 seconds on its beats fall on the chords

  Scenario: The beat carries on through a break
    Given a Clock In follows the beat the Line In hears
    When it hears 10 seconds of chords at 100 BPM, with no kick, then 5 of silence
    Then from 5 seconds on its beats fall where the chords do or would have, to a tenth of a beat

  Scenario: Sound with no beat in it gives none
    Given a Clock In follows the beat the Line In hears
    When it hears a 220 Hz tone held for 10 seconds
    Then it has no beats

  Scenario: Following the beat needs the microphone, with no Line In in the patch
    Given a Clock In follows the beat the Line In hears
    When the viewer plays it with a sound input plugged in
    Then the viewer is listening to the sound input

  @node
  Scenario: The web viewer hears the beat through the page's microphone
    Given a Clock In follows the beat the Line In hears
    And the web viewer's microphone hears 12 seconds of chords at 100 BPM, with no kick
    When the patch plays in the web viewer for 12 seconds
    Then the web viewer says it reads a Line In
    And from 5 seconds on the web viewer's beats fall on the chords

  Scenario: flyback-cli beats says when each beat in a sound file falls
    Given 12 seconds of chords at 100 BPM, with no kick, saved as "chords.wav"
    When flyback-cli beats listens to "chords.wav"
    Then it finds a beat at 100 BPM

  Scenario: flyback-cli beats says when a sound file has no beat
    Given a 440 Hz tone saved as "tone.wav"
    When flyback-cli beats listens to "tone.wav"
    Then the command says it hears no beat
