Feature: Module packs are found in the plugins window
  On a desktop the plugins window has a Packs tab from the start. It says what a module
  pack is, installs one from a file and lists what is installed.

  Scenario: An editor with no module pack yet says what one is, and installs one from a file
    Given a 220 Hz sine is playing
    And the editor keeps module packs
    And the patch is open in the editor
    When the plugins window's Packs tab is opened
    Then the Packs tab says "A module pack is a text file (.fbks) that adds modules to the module list."
    And the Packs tab says "No packs are installed."
    When a module pack is installed there from a file:
      """
      pack ada.echoes 1.0.0

      /// A steady level, halved.
      module half(level = 0.8) = level * 0.5
      """
    Then the Packs tab says "Installed pack ada.echoes 1.0.0: Half. Its modules are in the module list."
    And the Packs tab says "ada.echoes 1.0.0"
