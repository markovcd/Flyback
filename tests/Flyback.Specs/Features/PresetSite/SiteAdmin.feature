Feature: The preset site's admin looks after everything shared the same way
  Presets and plugins are looked after on their shelves and on their own pages,
  and packs, reports and letters on the admin page.

  @node @hugo
  Scenario Outline: The admin publishes what is waiting for review
    Given an unpublished <thing> is on the site
    And the admin is signed in
    When the admin publishes the <thing>
    Then the <thing> is published
    And the list is read afresh

    Examples:
      | thing  |
      | preset |
      | plugin |
      | pack   |

  @node @hugo
  Scenario Outline: The admin takes back what was published
    Given a <thing> is shared
    And the admin is signed in
    When the admin unpublishes the <thing>
    Then the <thing> is unpublished
    And the list is read afresh

    Examples:
      | thing  |
      | preset |
      | plugin |
      | pack   |

  @node @hugo
  Scenario Outline: The admin deletes something from the list
    Given a <thing> is shared
    And the admin is signed in
    When the admin deletes the <thing>
    Then the <thing> is deleted
    And the list is read afresh

    Examples:
      | thing  |
      | preset |
      | plugin |
      | pack   |

  @node @hugo
  Scenario Outline: Deleting from its own page leads back to the shelf
    Given a <thing> is shared
    And the admin is signed in
    When the admin deletes the <thing> from its own page
    Then the <thing> is deleted
    And they are taken to the <thing>'s shelf

    Examples:
      | thing  |
      | preset |
      | plugin |

  @node @hugo
  Scenario Outline: Publishing from its own page shows it as it now is
    Given an unpublished <thing> is on the site
    And the admin is signed in
    When the admin publishes the <thing> from its own page
    Then the <thing> is published
    And its page is loaded again

    Examples:
      | thing  |
      | preset |
      | plugin |

  @node @hugo
  Scenario: The admin renames a preset
    Given a preset is shared
    And the admin is signed in
    When the admin renames the preset
    Then the preset is renamed
    And the list is read afresh

  @node @hugo
  Scenario Outline: An admin whose sign-in ran out is told
    Given a <thing> is shared
    And the admin's sign-in has just run out
    When the admin deletes the <thing>
    Then they are told "You are signed out."

    Examples:
      | thing  |
      | preset |
      | plugin |
      | pack   |

  @node @hugo
  Scenario Outline: The admin reads what people wrote and dismisses it
    Given somebody sent a <writing>
    And the admin is signed in
    When the admin dismisses the <writing>
    Then the <writing> was there to read
    And the <writing> is gone

    Examples:
      | writing |
      | report  |
      | letter  |

  @node @hugo
  Scenario Outline: The admin is told when a list cannot be read
    Given the admin is signed in
    And the site fails to list its <things>
    When the admin opens the admin page
    Then the page says "The <named> could not be read."

    Examples:
      | things  | named        |
      | reports | reports      |
      | letters | letters      |
      | packs   | module packs |

  @node @hugo
  Scenario: A wrong password is turned away
    When someone signs in as the admin with a wrong password
    Then the form complains "That user and password are not the admin's."
