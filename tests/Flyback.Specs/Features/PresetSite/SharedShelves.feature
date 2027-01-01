Feature: The shelves of shared presets, plugins and packs work alike
  Whatever people share on the preset site is listed, searched, shown, reported
  and rated the same way.

  @node @hugo
  Scenario Outline: A shelf turns its pages and its address keeps the place
    Given more <things> are shared than fit on a page
    When someone opens the <things> shelf
    And they turn to the older ones
    Then the second page of <things> is shown
    And the address opens the shelf there again

    Examples:
      | things  |
      | presets |
      | plugins |
      | packs   |

  @node @hugo
  Scenario Outline: A search looks from the first page again
    Given more <things> are shared than fit on a page
    When someone opens the second page of the <things> shelf
    And they search it for "drift"
    Then the first page of <things> with "drift" is shown
    And the address opens the shelf there again

    Examples:
      | things  |
      | presets |
      | plugins |
      | packs   |

  @node @hugo
  Scenario Outline: A shelf with nothing that matches says so
    Given no <things> are shared
    When someone opens the <things> shelf
    Then the page says "No <things> match."

    Examples:
      | things  |
      | presets |
      | plugins |
      | packs   |

  @node @hugo
  Scenario Outline: A slow answer to an earlier search does not replace a later one
    Given no <things> are shared
    And the site is slow to find the <things> with "dr"
    When someone opens the <things> shelf
    And they search it for "dr"
    And they search it for "driftwood"
    Then the page says "No <things> match."
    And the shelf is empty

    Examples:
      | things  |
      | presets |
      | plugins |
      | packs   |

  @node @hugo
  Scenario Outline: A page past the last shows the last one
    Given more <things> are shared than fit on a page
    When someone opens the <things> shelf past its last page
    Then the second page of <things> is shown
    And the address opens the shelf there again

    Examples:
      | things  |
      | presets |
      | plugins |
      | packs   |

  @node @hugo
  Scenario Outline: A shelf that cannot be read says so
    Given the site fails to list its <things>
    When someone opens the <things> shelf
    Then the page says "The <things> could not be read."
    And it does not say "No <things> match."

    Examples:
      | things  |
      | plugins |
      | packs   |

  @node @hugo
  Scenario Outline: A shared preset or plugin has a page of its own
    Given a <thing> is shared
    When someone opens the <thing>'s page
    Then the page is headed with its name
    And it says when the <thing> was sent, its size and its downloads

    Examples:
      | thing  |
      | preset |
      | plugin |

  @node @hugo
  Scenario Outline: The page of something never shared says there is none
    When someone opens the page of a <thing> the site never had
    Then the page says "There is no such <thing>."

    Examples:
      | thing  |
      | preset |
      | plugin |

  @node @hugo
  Scenario Outline: Anything shared can be reported
    Given a <thing> is shared
    When someone reports the <thing>
    Then the report reaches the site
    And the page says "Reported. Thank you: the admin will look at it."

    Examples:
      | thing  |
      | preset |
      | plugin |
      | pack   |

  @node @hugo
  Scenario Outline: A preset or plugin can be given stars
    Given a <thing> is shared
    When someone gives the <thing> a star
    Then the star reaches the site
    And the page says "1.0 (1 rating) · you gave it 1"

    Examples:
      | thing  |
      | preset |
      | plugin |
