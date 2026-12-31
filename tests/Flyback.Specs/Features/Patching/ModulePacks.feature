Feature: Module packs
  A module pack is a text whose `module` defs a patch places by id, each as one module,
  sounding as its body written out.

  Scenario: A pack's module is placed as one module and plays as its body
    Given the pack:
      """
      pack ada.echoes 1.0.0

      /// A steady level, halved.
      module half(level = 0.8) = level * 0.5
      """
    When the text is read with the pack:
      """
      ada.echoes.half() |> out.left
      out.volume = 1
      """
    Then the patch holds the one module "ada.echoes.half" besides the Output
    And with the pack the speakers play 0.4

  Scenario: A panel knob turns an input of a pack's module
    Given the pack:
      """
      pack ada.echoes 1.0.0

      /// A steady level, halved.
      module half(level = 0.8) = level * 0.5
      """
    When the text is read with the pack:
      """
      ada.echoes.half() |> out.left
      out.volume = 1
      """
    And a panel knob is linked to the "level" of its "ada.echoes.half", over 0 to 1
    And that panel knob is turned to 0.5
    Then with the pack the speakers play 0.25

  Scenario: A pack's module offers choices, and the text picks one by name
    Given the pack:
      """
      pack ada.levels 1.0.0

      /// A steady level, at one of two heights.
      module step(level = 0.8 in 0..1, height = "low" in ["low", "high"]) = if height == "high" { level } else { level * 0.5 }
      """
    When the text is read with the pack:
      """
      ada.levels.step(height: "high") |> out.left
      out.volume = 1
      """
    Then with the pack the speakers play 0.8

  Scenario: A pack's module names its outputs, and a wire takes one by its name
    Given the pack:
      """
      pack ada.levels 1.0.0

      /// Two steady levels.
      module pair(level = 0.8) = {
        out full = level "The level as it is."
        out half = level * 0.5 "Half the level."
      }
      """
    When the text is read with the pack:
      """
      ada.levels.pair().half |> out.left
      out.volume = 1
      """
    Then with the pack the speakers play 0.4

  Scenario: A pack's module built from a cycle turns hertz with the Interval
    Given the pack:
      """
      pack ada.lag 1.0.0

      /// A one-pole lowpass.
      module lag(in = 0, hz = 10) = {
        let clock = interval()
        let k = 1 - exp(-6.2831853 * hz * clock.seconds)
        let held = add(a: 0)
        let next = math.mix(in, held + (in - held) * k, clock.remembers)
        held.b <- next
        next
      }
      """
    When the text is read with the pack:
      """
      ada.lag.lag(in: square(freq: 1), hz: 10) |> out.left
      out.volume = 1
      """
    Then with the pack the sound is about -1 at 0.45 seconds
    And with the pack the sound is about 0.26 at 0.516 seconds
    And with the pack the sound is about 1 at 0.95 seconds

  Scenario: A pack's inputs are shown as what their defaults are written as
    Given the pack:
      """
      pack ada.voice 1.0.0

      /// A soft voice.
      module voice(in = t, pitch = A3, release = 100ms in 1ms..3s, voices = 4 in 1..16 as whole, tint = color) = {
        out sound = sine(in: in, freq: note(pitch)) * voices |> slew(rise: release, fall: release)
        out glow = tint * 0.5
      }
      """
    Then the inputs of "ada.voice.voice" rest at:
      | input   | rests at     |
      | in      | reads Time t |
      | pitch   | A3           |
      | release | 100 ms       |
      | voices  | 4            |
      | tint    | wired only   |

  Scenario: A pack's input follows the clock until something is wired into it
    Given the pack:
      """
      pack ada.ramp 1.0.0

      /// How far along it is, halved.
      module half(in = t) = in * 0.5
      """
    When the text is read with the pack:
      """
      ada.ramp.half() |> out.left
      out.volume = 1
      """
    Then with the pack the sound is about 0.25 at 0.5 seconds
    When the text is read with the pack:
      """
      ada.ramp.half(in: value(0.2)) |> out.left
      out.volume = 1
      """
    Then with the pack the sound is about 0.1 at 0.5 seconds

  Scenario: A pack's module says it is only for the sound, and what it is called
    Given the pack:
      """
      pack ada.keys 1.0.0

      /// A pluck that dies away.
      /// name: VCA pluck · category: Oscillators · only: sound
      module vca_pluck(sweep = 120 in 0..1000 as decades from 10, gate_length = 0.5 in 0..1) = {
        out level = gate_length in 0..1 "How loud it is."
      }
      """
    Then "ada.keys.vca_pluck" is listed as "VCA pluck", only for the sound
    And the inputs of "ada.keys.vca_pluck" rest at:
      | input       | rests at |
      | sweep       | 120      |
      | gate length | 0.5      |
    When the text is read with the pack:
      """
      ada.keys.vca_pluck(gate_length: 0.25).level |> out.left
      out.volume = 1
      """
    Then with the pack the speakers play 0.25
