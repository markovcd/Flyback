Feature: A patch saved on a phone without its files says so
  A phone saves one file with no folder around it, so a file the patch plays is kept
  only inside a bundle.

  Scenario Outline: A patch is saved after a file was chosen for it
    Given a MIDI File with no file chosen
    And the editor is on a phone
    And the patch is open in the editor
    When a MIDI file of a note held for half a second is chosen for it from the phone
    And the patch is saved on the phone as "<file>"
    Then the editor <says> that the save left the chosen file out

    Examples:
      | file      | says         |
      | song.fbk  | says         |
      | song.fbkb | does not say |
