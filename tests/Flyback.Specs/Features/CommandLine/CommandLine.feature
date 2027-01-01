Feature: The command line says whether a patch works, and whether two are the same
  Somebody with no window, a script or an agent, asks flyback-cli about a patch
  file. The exit code is the answer, and what is wrong is said by its line.
  flyback-cli check compiles it, flyback-cli info says what it is,
  flyback-cli measure what its outputs carry, flyback-cli mix what is wrong with
  its sound as a mix, flyback-cli levels which groups,
  def calls and loop passes its text opens, and flyback-cli compare whether two
  are the same instrument; flyback-cli print, flyback-cli pack and
  flyback-cli save write it out, flyback-cli shot draws the editor around it,
  flyback-cli complete says what may be typed at one place in its text, and
  flyback-cli hover what the word there is and the sockets of the call it is in.

  Scenario: A patch that works passes the check
    Given a 220 Hz sine is playing
    And the patch is saved as "tone.fbk"
    When flyback-cli checks "tone.fbk"
    Then the command succeeds

  Scenario: A patch with a mistake fails the check, and says which line
    Given the text saved as "broken.fbks":
      """
      rings() |> out.color
      kaleidoscop() |> out.color
      """
    When flyback-cli checks "broken.fbks"
    Then the command says the patch has problems
    And it points at line 2

  Scenario: Measuring a patch says what an output nothing is wired to carries
    Given rings on the screen beside a 2 Hz sine called "lfo" that nothing is wired to, saved as "lfo.fbks"
    When flyback-cli measures "lfo.fbks"
    Then the command succeeds
    And it says "lfo.out" swings from -1 to 1, 2 times a second

  Scenario: A mix check flags a song that clips and has no master chain
    Given the text saved as "hot.fbks":
      """
      length 30
      sine(freq: 110) * 3 |> out.left
      out.volume = 1
      """
    When flyback-cli checks the mix of "hot.fbks"
    Then the command says the patch has problems
    And it names "warning clipping"
    And it names "warning no-master-chain"

  Scenario: The levels a module sits in are listed from the outermost down
    Given the text saved as "pads.fbks":
      """
      let pads = for pitch in [220, 330] {
        group "Pad" {
          let p = saw(freq: pitch) |> drive(drive: 3)
        }
        p
      }
      sum(pads) |> out.left
      """
    When flyback-cli lists the levels of "pads.fbks" around "Saw"
    Then the command succeeds
    And it names "pads = for pitch ×2 › pass 1/2 › Pad 1"

  Scenario: Asking what may be typed inside a call lists the module's sockets
    Given the text saved as "half.fbks":
      """
      let lfo = sine(freq: 0.5)
      saw(freq: lfo, am
      """
    When flyback-cli complete is asked about line 2, column 18 of "half.fbks"
    Then the command succeeds
    And it names "amp"
    And it does not name "freq"

  Scenario: Asking about a word in a call says what it is and the call's sockets
    Given the text saved as "drive.fbks":
      """
      saw(freq: 110) |> drive(drive: 4) |> out.left
      """
    When flyback-cli hover is asked about line 1, column 27 of "drive.fbks"
    Then the command succeeds
    And it names "drive · input of Drive"
    And it names "in drive(…), Drive (audio.drive):"

  Scenario: A shipped preset is described by its name, with no file saved first
    When flyback-cli describes the preset "Plasma"
    Then the command succeeds
    And it says what the picture costs

  Scenario: Describing a patch says how long it plays
    Given a patch that plays for 1:30.50, saved as "piece.fbks"
    When flyback-cli describes "piece.fbks"
    Then the command succeeds
    And it says the patch plays for 1:30.50

  Scenario: Describing a patch that sets no length says so
    Given a patch that sets no length, saved as "drone.fbks"
    When flyback-cli describes "drone.fbks"
    Then the command succeeds
    And it says the patch sets no length

  Scenario: Describing a patch written in text names the plugins its modules come from
    When flyback-cli describes the preset "Acid"
    Then it says the patch requires "flyback.voice"

  Scenario: A shipped preset packs into a bundle with the files it carries
    When flyback-cli packs the preset "Mycelium"
    Then the command succeeds
    And the bundle holds the preset and every file it carries

  Scenario: A shipped preset is saved as a patch file that opens as the preset
    When flyback-cli saves the preset "Acid" as "acid.fbk"
    Then the command succeeds
    And "acid.fbk" opens as the preset "Acid"

  Scenario: A preset that plays recordings it carries is saved as a bundle to keep them
    When flyback-cli saves the preset "Mycelium" as "mycelium.fbk"
    Then the command says to save it as a bundle to take its recordings along

  Scenario: A preset nobody shipped is refused with the names of the ones there are
    When flyback-cli prints the preset "Plasm"
    Then the command fails, listing the presets there are

  Scenario: A shot is the editor's window, with the picture at the second asked for
    Given a picture that turns from black to white at 2 seconds, saved as "dawn.fbks"
    When flyback-cli shoots "dawn.fbks" at 1 second
    Then the command succeeds
    And the shot is 1440 by 900 with a black picture in it
    When flyback-cli shoots "dawn.fbks" at 3 seconds
    Then the shot has a white picture in it

  Scenario: A shot told to use an editor that is not there says so
    Given a 110 Hz sine saved as "tone.fbks"
    When flyback-cli shoots "tone.fbks" with the editor "nowhere/Flyback"
    Then the command says the editor is not there

  Scenario: A shot can open the assistant's column beside the canvas
    Given a 110 Hz sine saved as "tone.fbks"
    When flyback-cli shoots "tone.fbks" at 1 second
    Then the shot has no assistant's column
    When flyback-cli shoots "tone.fbks" at 1 second, with the assistant's column open
    Then the shot has the assistant's column at its left

  Scenario: A cropped shot is the canvas around the modules, for a text patch too
    Given a 110 Hz sine saved as "tone.fbks"
    When flyback-cli shoots "tone.fbks" at 1 second, cropped to the modules
    Then the command succeeds
    And the shot is two modules side by side, smaller than the window

  Scenario: A patch saved twice is the same instrument
    Given a 220 Hz sine is playing
    And the patch is saved as "first.fbk"
    And the patch is saved as "second.fbk"
    When flyback-cli compares "first.fbk" with "second.fbk"
    Then the command succeeds
    And it says they are the same instrument

  Scenario: A patch with a different pitch is a different instrument
    Given a 220 Hz sine is playing
    And the patch is saved as "low.fbk"
    And its frequency is turned to 330 Hz
    And the patch is saved as "high.fbk"
    When flyback-cli compares "low.fbk" with "high.fbk"
    Then the command says the patch has problems
    And it says they are not the same instrument

  Scenario: A module pack installs into a packs folder, and the folder lists it
    Given the text saved as "echoes.fbks":
      """
      pack ada.echoes 1.0.0

      module wobble(rate = 3) = sine(freq: rate)
      """
    When flyback-cli packs install "echoes.fbks" into the folder "packs"
    Then the command succeeds
    And it names "ada.echoes.wobble"
    When flyback-cli packs list the folder "packs"
    Then the command succeeds
    And it names "ada.echoes 1.0.0: ada.echoes.wobble"

  Scenario: An installed module pack is removed from the packs folder
    Given the text saved as "echoes.fbks":
      """
      pack ada.echoes 1.0.0

      module wobble(rate = 3) = sine(freq: rate)
      """
    When flyback-cli packs install "echoes.fbks" into the folder "packs"
    And flyback-cli packs remove "ada.echoes" from the folder "packs"
    Then the command succeeds
    And it names "Removed ada.echoes 1.0.0"
    When flyback-cli packs list the folder "packs"
    Then it names "No packs in"

  Scenario: A module pack shared on the preset site is found and installed by its id
    Given the preset site shares the pack:
      """
      pack ada.echoes 1.2.0

      module wobble(rate = 3) = sine(freq: rate)
      """
    When flyback-cli packs search "echoes" on the preset site
    Then the command succeeds
    And it names "ada.echoes 1.2.0"
    When flyback-cli packs get "ada.echoes" from the preset site into the folder "packs"
    Then the command succeeds
    And it names "ada.echoes.wobble"
    When flyback-cli packs list the folder "packs"
    Then it names "ada.echoes 1.2.0: ada.echoes.wobble"
