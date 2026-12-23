Feature: Module packs are found from the toolbar in a page
  Where plugins are not installed, PACKS is on the toolbar from the start. Its window says
  what a module pack is, installs one from a file and lists what is installed.

  Scenario: A page with no module pack yet says what one is, and installs one from a file
    Given a 220 Hz sine is playing
    And the editor is in a page
    And the page keeps module packs
    And the patch is open in the editor
    When PACKS is pressed
    Then the Packs window says "A module pack is a text file (.fbks) that adds modules to the module list."
    And the Packs window says "No packs are installed."
    When a module pack is installed there from a file:
      """
      pack ada.echoes 1.0.0

      /// A steady level, halved.
      module half(level = 0.8) = level * 0.5
      """
    Then the Packs window says "Installed pack ada.echoes 1.0.0: Half. Its modules are in the module list."
    And the Packs window says "ada.echoes 1.0.0"
