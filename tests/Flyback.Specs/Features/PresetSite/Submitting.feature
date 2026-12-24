Feature: Submitting a preset, a plugin or a pack works alike
  The preset site's three forms say the same things of a file, before it is
  sent, when it is turned away, and while it is being read.

  @node @hugo
  Scenario Outline: A file the site would not take is caught when it is picked
    When someone picks <file> to submit as a <thing>
    Then the form complains "<complaint>"

    Examples:
      | thing  | file                 | complaint                                        |
      | preset | a picture            | That file is not a Flyback patch.                |
      | plugin | a picture            | That is not a plugin package. Send a .fbkp file. |
      | pack   | a picture            | That is not a module pack. Send a .fbks file.    |
      | plugin | a package over 64 MB | That package is too large.                       |
      | pack   | a pack over 1 MB     | That pack is too large.                          |

  @node @hugo
  Scenario Outline: A submission that is turned away says why and can be sent again
    Given the site turns a <thing> away because <reason>
    When someone submits a <thing>
    Then the form complains "<complaint>"
    And the <thing> can be sent again

    Examples:
      | thing  | reason                    | complaint                                                   |
      | preset | it is empty               | It is empty.                                                |
      | plugin | it is empty               | It is empty.                                                |
      | pack   | it is empty               | It is empty.                                                |
      | preset | too many were sent        | That is a lot of submissions at once. Try again in an hour. |
      | plugin | too many were sent        | That is a lot of submissions at once. Try again in an hour. |
      | pack   | too many were sent        | That is a lot of submissions at once. Try again in an hour. |
      | preset | it is too large           | That file is too large.                                     |
      | plugin | it is too large           | That package is too large.                                  |
      | pack   | it is too large           | That pack is too large.                                     |
      | preset | the site itself is broken | The preset was not taken.                                   |
      | plugin | the site itself is broken | The plugin was not taken.                                   |
      | pack   | the site itself is broken | The pack was not taken.                                     |

  @node @hugo
  Scenario Outline: A submitted preset or plugin leads to its own page
    Given the site takes a <thing>
    When someone submits a <thing>
    Then they are taken to the <thing>'s page

    Examples:
      | thing  |
      | preset |
      | plugin |

  @node @hugo
  Scenario Outline: Its page waits while a submission is read
    Given a submitted <thing> is still being read
    When someone opens the <thing>'s page
    Then the page is headed "<name>"
    And it says the <thing> was received, and looks again in half a minute

    Examples:
      | thing  | name       |
      | preset | Drift      |
      | plugin | drift.fbkp |

  @node @hugo
  Scenario Outline: Its page says why a submission was refused
    Given a submitted <thing> was refused because it is empty
    When someone opens the <thing>'s page
    Then the page says "It was not taken: It is empty."
    And it offers to submit another <thing>

    Examples:
      | thing  |
      | preset |
      | plugin |

  @node @hugo
  Scenario: A submitted pack is followed where it was sent from
    Given the site takes a pack
    When someone submits a pack
    Then the page says "Checked. drift 1.0.0 is offered in Flyback once it has been reviewed."
    And the pack can be sent again

  @node @hugo
  Scenario: A submitted pack that is refused says why where it was sent from
    Given the site takes a pack
    But the pack is then refused because it is empty
    When someone submits a pack
    Then the form complains "It was not taken: It is empty."
