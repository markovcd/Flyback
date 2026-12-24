using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Engine.Language;
using Shouldly;

namespace Flyback.Core.Tests.Language;

/// <summary>
/// The text language, against the thing it is a second view of.
/// </summary>
/// <remarks>
/// The load-bearing tests here compare a patch written in the language with the
/// same patch built in C# by <see cref="Presets"/>, and they compare the
/// compiled <em>programs</em> rather than the graphs. That is the equivalence
/// worth holding: two graphs may differ in node order and still be the same
/// instrument, and what a patch is for is what it compiles to.
/// </remarks>
public class LanguageTests
{
    private static Patch Build(string source)
    {
        var load = PatchLanguage.Build(source, NodeCatalog.BuiltIn);

        load.Issues.ShouldBeEmpty(load.Report);

        return load.Patch;
    }

    private static LanguageLoad Try(string source) => PatchLanguage.Build(source, NodeCatalog.BuiltIn);

    /// <summary>
    /// The same instrument, whichever way it was written. Both programs, because
    /// a preset built for the ear and one built for the eye each prove only half
    /// of it.
    /// </summary>
    private static void Same(string presetName, string source) => Compare(presetName, source, slack: 0f);

    /// <summary>
    /// The same instrument to within a rounded knob, which is what a preset authored
    /// in decades and a transliteration written in milliseconds can be.
    /// </summary>
    /// <remarks>
    /// A <see cref="PortDisplay.Duration"/> socket holds a power of ten, and the two
    /// presets that reach here were written straight onto that scale — -1.7 is
    /// 19.95ms, which nobody writes, so the reference says 20ms. Only the constants
    /// are loosened: every opcode, register and operand still has to match exactly,
    /// so this cannot hide a wire in the wrong place.
    /// </remarks>
    private static void Alike(string presetName, string source) => Compare(presetName, source, slack: 0.01f);

    private static void Compare(string presetName, string source, float slack)
    {
        var expected = Presets.All.Single(p => p.Name == presetName).Build(NodeCatalog.BuiltIn);
        var actual = Build(source);

        Programs(actual.CompileForVideo(NodeCatalog.BuiltIn).Program,
            expected.CompileForVideo(NodeCatalog.BuiltIn).Program, slack, $"{presetName}: the picture");

        Programs(actual.CompileForAudio(NodeCatalog.BuiltIn).Program,
            expected.CompileForAudio(NodeCatalog.BuiltIn).Program, slack, $"{presetName}: the sound");
    }

    private static void Programs(CompiledPatch actual, CompiledPatch expected, float slack, string what)
    {
        // The shape first, because a wire in the wrong place shows up here and
        // nowhere else — every opcode, register and operand has to match exactly
        // whatever slack a constant is given.
        actual.Ops.Select(o => (o.Code, o.Out, o.A, o.B, o.C))
            .ShouldBe(expected.Ops.Select(o => (o.Code, o.Out, o.A, o.B, o.C)), what);

        for (var i = 0; i < expected.Ops.Length; i++)
            actual.Ops[i].K.ShouldBe(expected.Ops[i].K, slack, $"{what}: op {i}");
    }

    // --- the presets, as the reference writes them ----------------------------

    [Fact]
    public void Plasma() => Same("Plasma", """
        let across = x |> sine(freq: 0.8, phase: t * 0.11)
        let down   = y |> sine(freq: 0.9, phase: t * -0.07)
        let round  = rings(freq: 1.1, offset: t * -0.13)
        let field  = across + down + round + t * 0.15

        let r = field |> sine(freq: 0.2, phase: 0,   amp: 0.42, bias: 0.5)
        let g = field |> sine(freq: 0.2, phase: 0.1, amp: 0.42, bias: 0.5)
        let b = field |> sine(freq: 0.2, phase: 0.2, amp: 0.42, bias: 0.5)

        rgb(r: r, g: g, b: b) |> out.color
        """);

    [Fact]
    public void Kaleidoscope() => Same("Kaleidoscope", """
        rotate(angle: t * 0.15)
          |> kaleidoscope(segments: 6)
          |> clouds(z: t * 0.3, scale: 2.5)
          |> hsv(hue: _, saturation: 0.9, value: 1)
          |> out.color
        """);

    [Fact]
    public void Drone() => Same("Drone", """
        let slow = sine(freq: 0.15, amp: 0.5, bias: 0.5)

        sine(freq: 110) * slow |> out.left

        rings(freq: 3, offset: t)
          |> autoremap()
          |> hsv(value: _, hue: slow, saturation: 0.85)
          |> out.color

        out.volume = 0.6
        """);

    [Fact]
    public void Grid() => Same("Grid", """
        let plane = translate(dx: sine(freq: 0.06))
                      |> tile(tiles: 3)
                      |> mirror()
                      |> polar()

        let hue = plane.angle |> remap(-3.15..3.15, 0..1)
        plane |> checker(size: 3)
              |> remap(0..1, 0.14..1)
              |> hsv(value: _, hue: hue, saturation: 0.7)
              |> out.color
        """);

    [Fact]
    public void FeedbackTunnel() => Same("Feedback tunnel", """
        let pulse = t * 0.25

        let past = rotate(angle: t * 0.08)
                     |> scale(scale: 1.05)
                     |> feedback()
                     |> gain(gain: 0.95, bias: 0)

        let fresh = rings(freq: 1.5, offset: pulse)
                      |> smoothstep(0.8, 1)
                      |> hsv(value: _, hue: pulse, saturation: 1)

        past |> max(a: _, b: fresh) |> out.color
        """);

    [Fact]
    public void Loop() => Same("Loop", """
        let keep = sine(freq: 0.1) |> remap(-1..1, 0.92..0.996)
        let sum  = square(freq: 110) * (1 - keep) |> add(a: _)

        sum.b <- sum * keep
        sum |> out.left

        out.volume = 0.2
        """);

    [Fact]
    public void TwoChannels() => Alike("Two channels", """
        let root  = note(A2)
        let twin  = note(root.note, cents: 9)
        let shape = pulse(freq: 1.5, width: 0.3)
                      |> adsr(gate: _, attack: 10ms, decay: 126ms, sustain: 0.4, release: 158ms)

        saw(freq: root, amp: 0.7) * shape |> out.left
        saw(freq: twin, amp: 0.7) * shape |> out.right

        out.volume = 0.55
        """);

    [Fact]
    public void Waveform() => Alike("Waveform", """
        let pitch = 110

        let voice = mixer(
          in_1: sine(freq: pitch),     level_1: max(sine(freq: 0.08, phase: 0.25), 0),
          in_2: triangle(freq: pitch), level_2: max(sine(freq: 0.08), 0),
          in_3: square(freq: pitch),   level_3: max(sine(freq: 0.08, phase: 0.75), 0),
          in_4: saw(freq: pitch),      level_4: max(sine(freq: 0.08, phase: 0.5), 0))

        voice |> out.left
        scope(voice, window: 30ms, scale: 1.5) |> out.color

        out.volume = 0.25
        """);

    [Fact]
    public void Lissajous() => Alike("Lissajous", """
        let left  = sine(freq: 110, amp: 0.85)
        let right = sine(freq: 165.2, amp: 0.85)

        left |> out.left
        right |> out.right
        beam(x: left, y: right, persistence: 30ms, intensity: 1.2) |> out.color

        out.volume = 0.2
        """);

    [Fact]
    public void Sequence() => Same("Sequence", """
        let steps = notes(rate: 3, gate_length: 0.66) [ A3 C4 D4 E4 G4 E4 D4 C4 ]

        let pitch = steps |> note(note: _)
        sine(freq: pitch) * steps.gate |> out.left

        let bands = steps.index |> remap(0..1, 1.5..9)
        let bright = steps.gate |> remap(0..1, 0.4..1)
        rings(freq: bands)
          |> remap(-1..1, 0.05..1)
          |> mul(a: _, b: bright)
          |> hsv(value: _, hue: steps.index, saturation: 0.8)
          |> out.color

        out.volume = 0.5
        """);

    [Fact]
    public void Heard() => Alike("Heard", """
        let voiced = sine(freq: 70)
                       * (pulse(freq: 2, width: 0.08)
                            |> adsr(gate: _, attack: 2.5ms, decay: 126ms, sustain: 0, release: 100ms))

        let heard = meter(voiced, window: 32ms)

        voiced |> out.left

        rings(freq: 5)
          |> remap(-1..1, 0.1..1)
          |> mul(a: _, b: heard.peak + 0.18)
          |> hsv(value: _, hue: heard, saturation: 0.75)
          |> out.color

        out.volume = 0.6
        """);

    [Fact]
    public void Duck() => Alike("Duck", """
        let kick = sine(freq: 55)
                     * (pulse(freq: 2, width: 0.08)
                          |> adsr(gate: _, attack: 2.5ms, decay: 126ms, sustain: 0, release: 100ms))

        let pad = saw(freq: 110, amp: 0.25) + saw(freq: 165, amp: 0.2)
                    |> duck(left: _, key: kick, depth: 0.8, release: 200ms)

        pad + kick |> out.left
        scope(pad.gain, window: 2s, scale: 1.25) |> out.color

        out.volume = 0.5
        """);

    [Fact]
    public void AheadAndBehind() => Alike("Ahead and behind", """
        let sweep = sine(freq: 0.4) |> remap(-1..1, 90..320)
        let tone = saw(freq: sweep)

        tone |> out.left

        let split = y |> step()
        color.mix(scope(tone, window: 25ms), probe(tone, window: 25ms), split)
          |> out.color

        out.volume = 0.3
        """);

    [Fact]
    public void RingScan() => Same("Ring scan", """
        let bands = rings(freq: 4)
        let where = sine(freq: 0.2) |> remap(-1..1, 0.2..0.75)
        let loop  = scan(bands, rate: 110, radius: 0.35, x: where, scale: 1)

        loop |> out.left

        bands |> remap(-1..1, 0.05..0.55)
              |> hsv(value: _, hue: where, saturation: 0.7)
              |> add(a: _, b: loop.view)
              |> out.color

        out.volume = 0.25
        """);

    [Fact]
    public void Nebula() => Same("Nebula", """
        let boil  = t * 0.12
        let pulse = t * 0.2

        let folded = rotate(angle: t * 0.05) |> kaleidoscope(segments: 8)
        let field  = folded |> clouds(z: boil, scale: 1.4)

        let shimmer = field + pulse |> fract()
        let fresh = folded
                      |> warp(by: field, amount: 0.5)
                      |> rings(freq: 2.5, offset: pulse)
                      |> smoothstep(0.15, 0.85)
                      |> hsv(value: _, hue: shimmer, saturation: 0.85)

        fresh |> trails(zoom: 0.99, angle: 0.015, persist: 0.92) |> out.color
        """);

    [Fact]
    public void ThreeChannels() => Same("Three channels", """
        let apart = sine(freq: 0.08) |> remap(-1..1, 0..0.1)
        let plane = rotate(angle: t * 0.06) |> kaleidoscope(segments: 6) |> translate(dx: 0.55)
        let flow  = t * 0.15

        let red   = plane |> scale(scale: 1 + apart) |> rings(freq: 2.5, offset: flow) |> smoothstep(0.75, 1)
        let green = plane |> rings(freq: 2.5, offset: flow) |> smoothstep(0.75, 1)
        let blue  = plane |> scale(scale: 1 - apart) |> rings(freq: 2.5, offset: flow) |> smoothstep(0.75, 1)

        rgb(r: red, g: green, b: blue) |> out.color
        """);

    [Fact]
    public void Trails() => Same("Trails", """
        let px = sine(freq: 0.3, amp: 0.5)
        let py = sine(freq: 0.2, phase: 0.25, amp: 0.3)

        let dot = hypot(x - px, y - py) |> smoothstep(0.09, 0.03)

        hsv(hue: t * 0.08, saturation: 0.85, value: dot)
          |> trails(zoom: 0.985, angle: 0.015, persist: 0.99)
          |> out.color
        """);

    [Fact]
    public void HeadsOrTails() => Alike("Heads or tails", """
        let riff = notes(rate: 8) [ A3 C4 E4 G4 A4 G4 E4 D4 ]
        let coin = riff.gate |> chance(gate: _, chance: sine(freq: 0.07, amp: 0.4, bias: 0.5))

        triangle(freq: note(riff)) * (coin |> adsr(gate: _, attack: 3ms, decay: 150ms, sustain: 0.1, release: 80ms))
          |> out.left
        sine(freq: note(riff, octave: -1)) * (coin.else |> adsr(gate: _, attack: 3ms, decay: 250ms, sustain: 0.3, release: 120ms))
          |> out.right

        out.volume = 0.5
        """);

    [Fact]
    public void Staircase() => Alike("Staircase", """
        let clock = pulse(freq: 6)
        let slope = sine(freq: 0.11) + sine(freq: 0.37, amp: 0.5)
        let height = slope |> remap(-1.5..1.5, 45..81)
        let stair = hold(in: height, trigger: clock)
        let pitch = tune(in: stair) [ A C D E G ]

        triangle(freq: pitch) * (clock |> adsr(gate: _, attack: 3ms, decay: 120ms, sustain: 0.2, release: 60ms))
          |> out.left

        out.volume = 0.5
        """);

    [Fact]
    public void Sidebands() => Alike("Sidebands", """
        let strike = pulse(freq: 0.5, width: 0.1)
                       |> adsr(gate: _, attack: 2ms, decay: 1500ms, sustain: 0, release: 300ms)

        let depth = sine(freq: 0.07) |> remap(-1..1, 0.2..1.6)

        let root      = note(A3)
        let modulator = sine(freq: root * 3.5)
        let voice     = sine(freq: root, phase: modulator * (strike * depth)) * strike

        voice |> out.left
        analyzer(voice, window: 50ms, range: 72) |> out.color

        out.volume = 0.3
        """);

    [Fact]
    public void FourVoices() => Same("Four voices", """
        def voice(pitch, bands, hue, rate, phase) = {
          let level = sine(freq: rate, phase: phase, amp: 0.5, bias: 0.5)
          let tone  = sine(freq: note(pitch))
          let tint  = radius |> sine(freq: bands, amp: 0.5, bias: 0.5)
                             |> hsv(value: _, hue: hue)
          (tone, level, tint)
        }

        let (toneA, levelA, tintA) = voice(A2,  1, 0.00, 0.06, 0.00)
        let (toneB, levelB, tintB) = voice(E3,  2, 0.33, 0.09, 0.30)
        let (toneC, levelC, tintC) = voice(A3,  3, 0.58, 0.13, 0.60)
        let (toneD, levelD, tintD) = voice(C#4, 4, 0.83, 0.17, 0.85)

        mixer(toneA, levelA, toneB, levelB, toneC, levelC, toneD, levelD) |> out.left

        mixer(tintA, levelA, tintB, levelB, tintC, levelC, tintD, levelD)
          |> gain(color: _, gain: 0.6)
          |> out.color

        out.volume = 0.25
        """);

    [Fact]
    public void InKey() => Alike("In key", """
        let field = clouds(z: t * 0.3, scale: 2.2)
        let beat  = pulse(freq: tempo(180), width: 0.12)
        let key   = field |> remap(0..1, 45..69) |> quantiser(hold: beat) [ C D E G A ]

        let pitch = key |> note(note: _)
        sine(freq: pitch)
          * (beat |> adsr(gate: _, attack: 4ms, decay: 141ms, sustain: 0, release: 32ms))
          |> out.left

        let hue   = key * (1 / 12) |> fract() |> remap(0..1, 0.02..0.6)
        let shade = field |> remap(0..1, 0.22..0.95)
        hsv(hue: hue, saturation: 0.6, value: shade)
          |> out.color

        out.volume = 0.55
        """);

    /// <summary>
    /// The showcase, and the one that proves the language scales: over two
    /// hundred modules in fifteen groups, every group reading names the ones
    /// before it made.
    /// </summary>
    [Fact]
    public void WholeBand() => Alike("Whole band", """
        let beat = tempo(112)

        group "Song" {
          // drums, snare, bass, second string, pad, how far the filters open
          let band = beat.beats |> arrangement(rate: 1/32) [
            0 1 1 1  1 1 1 0  1 1 1 0 |
            0 0 1 1  1 1 1 0  1 1 0 0 |
            0 0 1 1  1 1 1 0  1 1 1 0 |
            0 1 1 1  1 1 1 1  1 1 1 0 |
            0.9 0.8 0.45 0.5  0.75 0.75 0.5 1  0.8 0.8 0.6 0.9 |
            0.1 0.3 0.6 0.7  1 1 0.7 0.2  1 1 0.45 0.1
          ]

          // the chorus, the lead, a fill
          let form = beat.beats |> arrangement(rate: 1/32) [
            0 0 0 0  1 1 0 0  1 1 0 0 |
            0 0 0 1  1 1 1 1  1 1 1 0 |
            0 0 0 1  0 1 0 1  0 1 0 0
          ]

          let filling = (form.progress |> step(edge: 0.875)) * form.part_3
          let ramp    = form.progress |> remap(0.875..1, 0.35..1)

          let chorusRoot = beat.beats |> values(rate: 0.25, gate_length: 1, shape: 0) [ -4 3 -2 0  -4 3 -5 -5 ]
          let verseRoot  = beat.beats |> values(rate: 0.25, gate_length: 1, shape: 0) [ 0 -2 -4 -5 ]
          let root = math.mix(
            verseRoot,
            chorusRoot,
            form)
        }

        let hiss = noise()

        group "Kick" {
          let verseKick = beat.beats |> values(shape: 0.01) [
            1 ~ ~ ~  ~ ~ 0.75 ~  0.95 ~ ~ ~  ~ ~ 0.6 ~
          ]

          let chorusKick = beat.beats |> values(shape: 0.01) [
            1 ~ ~ ~  0.9 ~ ~ ~  0.95 ~ ~ ~  0.9 ~ 0.6 ~
          ]

          let kickGate = math.mix(verseKick.gate, chorusKick.gate, form) * band
          let kickHard = math.mix(verseKick, chorusKick, form) |> hold(trigger: kickGate)

          let kickLevel = kickGate |> adsr(gate: _, attack: 1.26ms, decay: 240ms, sustain: 0, release: 79ms)
          let sweep     = kickGate |> adsr(gate: _, attack: 0.5ms, decay: 44.7ms, sustain: 0, release: 15.8ms)

          let kickFreq = sweep |> remap(0..1, 46..200)
          let kick = sine(freq: kickFreq) * kickLevel * kickHard * 1.7
                       |> clamp(-1, 1)

          let duck = duck(key: kickLevel, depth: 0.55, attack: 100us, release: 100us)
        }

        group "Hats" {
          let hatSeq = beat.beats |> values(gate_length: 0.4, shape: 0.01) [
            0.8 0.3 0.55 0.3  0.75 0.3 0.6 0.35  0.8 0.3 0.55 0.3  0.75 0.35 0.65 0.5
          ]

          let shut = (1 - fract(beat.beats * 4) |> pow(a: _, 10)) * hatSeq * band
          let open = (1 - fract(beat.beats + 0.5) |> pow(a: _, 3)) * form

          let hatLevel = shut + open * 0.6

          let hats = (hiss |> filter(cutoff: 7000, resonance: 0)).high * hatLevel
        }

        group "Snare" {
          let snareSeq = beat.beats |> values(shape: 0.01) [
            ~ ~ ~ ~  1 ~ ~ ~  ~ ~ ~ ~  0.95 ~ ~ 0.45
          ]

          let snareHit = snareSeq.gate * band.part_2
          let snareGate = math.mix(snareHit, hatSeq.gate, filling)
          let snareHard = math.mix(snareSeq, ramp, filling) |> hold(trigger: snareGate)

          let snareLevel = snareGate |> adsr(gate: _, attack: 0.5ms, decay: 158ms, sustain: 0, release: 63ms)

          let wires = (hiss |> filter(cutoff: 1100, resonance: 0)).high |> filter(cutoff: 6500, resonance: 0)

          let shell = sine(freq: 185, amp: 0.6) * (snareLevel * snareLevel)
          let snare = (wires * 2.2 * snareLevel + shell) * snareHard
        }

        group "Bass" {
          let verseBass = beat.beats |> values(rate: 2, gate_length: 0.6) [
            0@1.5 0%0.6@0.5 7%0.85 0%0.7  0@1.5 12%0.7@0.5 0%0.85 7%0.75
          ]

          let chorusBass = beat.beats |> values(rate: 2, gate_length: 0.7) [
            0 0%0.7 0%0.85 0%0.7  0 0%0.7 12%0.85 0%0.75
          ]

          let bassGate = math.mix(verseBass.gate, chorusBass.gate, form) * band.part_3
          let bassHz   = math.mix(verseBass, chorusBass, form) + root + 33 |> note(note: _)

          let accent = bassGate |> slew(rise: 25ms, fall: 25ms)

          let pluck = (bassGate |> adsr(gate: _, attack: 1ms, decay: 126ms, sustain: 0.4, release: 63ms)) * accent

          let cutoffTop = band.part_6 |> remap(0..1, 900..2600)
          let cutoff = pluck |> remap(in_low: 0, out_low: 70,
                                      out_high: cutoffTop)

          let low = saw(freq: bassHz, amp: 0.8) |> filter(cutoff: cutoff, resonance: 0.8)

          let bass = ((low * pluck |> drive(drive: 3)) + sine(freq: bassHz, amp: 0.75) * pluck) * duck.gain
        }

        group "Strings" {
          let firstArp = beat.beats |> values(rate: 2) [
            57 64%0.7 69%0.8 64%0.7  72.6%0.9 64%0.7 69%0.8 64%0.7
          ]

          let secondArp = beat.beats |> add(a: _, b: -0.25) |> values(rate: 2) [
            69 72.6 76 72.6  69 76 72.6 69
          ]

          let stringTone = band.part_6 |> remap(0..1, 900..2200)

          let firstTuned = firstArp |> tune(transpose: root) [ C D E F G G# A B ]
          let firstPlucked = string(trigger: firstArp.gate,
                                    freq: firstTuned,
                                    decay: 708ms)

          let secondTuned = secondArp |> tune(transpose: root) [ C D E F G G# A B ]
          let secondStrike = secondArp.gate * band.part_4
          let secondPlucked = string(trigger: secondStrike,
                                     freq: secondTuned,
                                     decay: 708ms)

          let firstString  = (firstPlucked |> filter(cutoff: stringTone, resonance: 0)) * 2.2
          let secondString = (secondPlucked |> filter(cutoff: stringTone, resonance: 0)) * 2.2

          let strings  = firstString + secondString
          let between  = strings * 0.5
          let stringsL = firstString + between
          let stringsR = secondString + between
        }

        group "Pad" {
          let padRootFreq = root + 57 |> note(note: _)
          let padRoot   = pulse(freq: padRootFreq,
                                width: sine(freq: 0.17, amp: 0.22, bias: 0.5), amp: 0.5)
          let padMiddle = pulse(freq: tune(in: 60.6, transpose: root) [ C D E F G G# A B ],
                                width: sine(freq: 0.23, amp: 0.22, bias: 0.5), amp: 0.5)
          let padFifthFreq = root + 64 |> note(note: _)
          let padFifth  = pulse(freq: padFifthFreq,
                                width: sine(freq: 0.29, amp: 0.22, bias: 0.5), amp: 0.5)

          let padTone = band.part_6 |> remap(0..1, 700..2400)

          let padToneL = mixer(in_1: padRoot, level_1: 0.8, in_2: padMiddle, level_2: 0.9,
                               in_3: padFifth, level_3: 0.35)
                           |> filter(cutoff: padTone, resonance: 0)
          let padToneR = mixer(in_1: padRoot, level_1: 0.8, in_2: padMiddle, level_2: 0.35,
                               in_3: padFifth, level_3: 0.9)
                           |> filter(cutoff: padTone, resonance: 0)

          let padLevel = (band.part_5 |> slew(rise: 2.5s, fall: 2.5s)) * duck.gain
          let padL = padToneL * padLevel
          let padR = padToneR * padLevel
        }

        group "Lead" {
          let hook = beat.beats |> notes(gate_length: 0.62, shape: 0.045) [
            A4 C5%0.8 E5%0.9 C5%0.6   F5 E5%0.85 E5%0 D5%0.9
            B4%0.8 D5%0.7 G5 F5%0.85  E5%0.9 D5%0.6 C5%0.95 C5%0
            B4%0.85 A4 G4%0.7 A4%0.8
          ]

          let melody = beat.beats |> notes(rate: 2, gate_length: 0.85, shape: 0.03) [
            C5@3 A4%0.8 C5%0.9@2 F5@2   E5@4 D5%0.85@2 C5%0.9@2
            D5@3 B4%0.8 D5%0.9@2 G5@2   E5@6 E5%0@2
          ]

          let leadStep = math.mix(hook, melody, form)
          let leadGate = math.mix(hook.gate, melody.gate, form) * form.part_2

          let tuned = leadStep |> note(note: _)
          let wide  = note(tuned.note, cents: sine(freq: 5.4, amp: 9))
          let fifthFreq = leadStep + 7 |> note(note: _)
          let fifth = triangle(freq: fifthFreq, amp: 0.5)
                        * sine(freq: 0.043, amp: 0.5, bias: 0.5)

          let leadEnvSustain = form |> remap(0..1, 0.3..0.7)
          let leadEnv = leadGate |> adsr(gate: _, attack: 3.16ms, decay: 112ms,
                                         sustain: leadEnvSustain, release: 141ms)

          let leadTone  = leadEnv |> remap(0..1, 500..5200)
          let leadToneL = saw(freq: tuned, amp: 0.7) + fifth |> filter(cutoff: leadTone, resonance: 0)
          let leadToneR = saw(freq: wide,  amp: 0.7) + fifth |> filter(cutoff: leadTone, resonance: 0)

          let leadLevel = leadEnv * (form |> remap(0..1, 0.6..0.9))
          let leadL = leadToneL * leadLevel
          let leadR = leadToneR * leadLevel
        }

        group "Room" {
          let room = mixer(in_1: snare, level_1: 0.5, in_2: leadL + leadR, level_2: 0.4,
                           in_3: strings, level_3: 0.5, in_4: hats, level_4: 0.12)
                       |> filter(cutoff: 2600, resonance: 0)
                       |> reverb(size: 0.3, decay: 0.5, mix: 1)
        }

        group "Desk" {
          let drums = desk(left_1: kick, level_1: 0.85,
                           left_2: snare, level_2: 0.6,
                           left_3: hats, right_3: hats * 1.45, level_3: 0.4,
                           left_4: bass, level_4: 0.8)

          let master = desk(left_1: stringsL, right_1: stringsR, level_1: 0.8,
                            left_2: padL, right_2: padR, level_2: 0.42,
                            left_3: leadL, right_3: leadR, level_3: 0.6,
                            left_4: room, right_4: room.wide, level_4: 0.17,
                            bus_left: drums.bus_left, bus_right: drums.bus_right,
                            trim: 0.7)

          master.left  |> out.left
          master.right |> out.right
        }

        group "Picture: Geometry" {
          let foldSegments = root |> remap(-5..3, 4..10)
          let foldZoom = kickGate |> remap(0..1, 0.96..1.3)
          let fold = transform(angle: t * 0.055 + root * 0.08,
                               zoom:  foldZoom,
                               order: "turn")
                       |> kaleidoscope(segments: foldSegments)

          let field = fold |> clouds(z: t * 0.18, scale: 2.1)

          let filamentBands = leadGate |> remap(0..1, 2.2..4.4)
          let filament = fold
            |> warp(by: field,
                    amount: sine(freq: 0.071, amp: 0.25, bias: 0.45) + firstArp.gate * 0.15)
            |> rings(freq: filamentBands + band.part_6 * 1.6, offset: t * 0.4)
            |> smoothstep(0.2, 0.95)
        }

        group "Picture: Color" {
          let freshValue = filament * ((kickGate |> remap(0..1, 0.75..1.7)) + hatLevel * 0.35) |> clamp(0, 1)
          let bassLift = bassGate |> remap(0..1, 0.55..0.95)
          let freshHue = leadStep * (1 / 12) + field * 0.9 + (t * 0.02 + form * 0.45) |> fract()
          let freshSaturation = bassLift * (snareGate |> remap(0..1, 1..0.3))
          let fresh = hsv(
            hue:        freshHue,
            saturation: freshSaturation,
            value:      freshValue)
        }

        group "Picture: Feedback" {
          let warmAngle = kickGate |> remap(0..1, 0.012..0.05)
          let warm = transform(zoom: 1.035, angle: warmAngle)
                       |> feedback()
                       |> color.split()

          let cool = transform(zoom: 0.972, angle: -0.016)
                       |> feedback()
                       |> color.split()

          let fade = band.part_6 |> remap(0..1, 0.78..0.9)
          rgb(warm, cool.g, cool.b)
            |> gain(gain: fade, bias: 0)
            |> max(a: _, b: fresh)
            |> out.color
        }

        out.volume = 0.62
        """);

    // --- the pipe rule ---------------------------------------------------------

    /// <summary>
    /// The rule that earns its keep. Smoothstep is [edge0, edge1, in], so "the
    /// first socket left" would put the signal in an edge — and the patch would
    /// compile, render, and mean something else.
    /// </summary>
    [Fact]
    public void A_pipe_lands_on_in_even_where_in_is_last()
    {
        var patch = Build("rings() |> smoothstep(0.15, 0.85) |> out.color");

        var smoothstep = patch.Nodes.Single(n => n.TypeId == "math.smoothstep");
        var rings = patch.Nodes.Single(n => n.TypeId == "pattern.rings");

        patch.IncomingTo(smoothstep.Id, 2)!.SourceNode.ShouldBe(rings.Id);
        patch.IncomingTo(smoothstep.Id, 0).ShouldBeNull();

        smoothstep.InputValues[0].ShouldBe(0.15f);
        smoothstep.InputValues[1].ShouldBe(0.85f);
    }

    /// <summary>Where a module has no 'in', the tuple fills the leading free sockets — which is what makes geometry chain.</summary>
    [Fact]
    public void A_pair_of_coordinates_fills_x_and_y()
    {
        var patch = Build("rotate(angle: 0.5) |> kaleidoscope(segments: 6) |> out.color");

        var rotate = patch.Nodes.Single(n => n.TypeId == "space.rotate");
        var fold = patch.Nodes.Single(n => n.TypeId == "space.kaleidoscope");

        patch.IncomingTo(fold.Id, 0).ShouldBe(new Connection(rotate.Id, 0, fold.Id, 0));
        patch.IncomingTo(fold.Id, 1).ShouldBe(new Connection(rotate.Id, 1, fold.Id, 1));
    }

    /// <summary>
    /// A socket called 'in' is one signal, so piping into one is a scalar
    /// position and takes the source's first output — which is what makes
    /// 'keys |> clamp(36, 84)' the MIDI In's pitch rather than a complaint about
    /// its other three.
    /// </summary>
    [Fact]
    public void A_pipe_into_in_takes_the_first_output()
    {
        var patch = Build("midi.in() |> clamp(36, 84) |> out.color");

        var keys = patch.Nodes.Single(n => n.TypeId == MidiModules.MidiTypeId);
        var clamp = patch.Nodes.Single(n => n.TypeId == "math.clamp");

        patch.IncomingTo(clamp.Id, 0).ShouldBe(new Connection(keys.Id, 0, clamp.Id, 0));
    }

    /// <summary>
    /// An output is taken off a call the way it is taken off a binding, so a
    /// module read once for something other than its first output needs no name.
    /// A Tempo's first output is its rate and its second the beats, and a
    /// selector that went unread would wire the rate: a patch that builds,
    /// plays, and keeps different time.
    /// </summary>
    [Fact]
    public void An_output_is_taken_off_a_call_by_name()
    {
        var patch = Build("""
            let beats = tempo(bpm: 104).beats

            sine(in: beats, freq: 1) |> out.left
            """);

        var tempo = patch.Nodes.Single(n => n.TypeId == SequencerModules.TempoTypeId);
        var sine = patch.Nodes.Single(n => n.TypeId == "osc.sine");

        var beats = Index(NodeCatalog.BuiltIn.Require(tempo.TypeId).Outputs, "beats");
        var domain = Index(NodeCatalog.BuiltIn.Require(sine.TypeId).Inputs, "in");

        beats.ShouldBeGreaterThan(0);
        patch.IncomingTo(sine.Id, domain).ShouldBe(new Connection(tempo.Id, beats, sine.Id, domain));

        static int Index(IReadOnlyList<PortSpec> ports, string name) =>
            ports.Select(p => p.Name).ToList().IndexOf(name);
    }

    /// <summary>
    /// The selector binds tighter than the pipe, so after a stage it chooses
    /// among the stage's outputs — with what was arriving still arriving.
    /// </summary>
    [Fact]
    public void A_selector_on_a_stage_picks_the_stages_output()
    {
        var patch = Build("""
            tempo(bpm: 104).beats |> notes(rate: 2) [ A2 E3 ].gate |> adsr(gate: _) |> out.left
            """);

        var tempo = patch.Nodes.Single(n => n.TypeId == SequencerModules.TempoTypeId);
        var steps = patch.Nodes.Single(n => n.TypeId == "seq.notes");
        var envelope = patch.Nodes.Single(n => n.TypeId == EnvelopeModules.AdsrTypeId);

        patch.Connections.ShouldContain(c => c.SourceNode == tempo.Id && c.SourcePort == 1 && c.TargetNode == steps.Id);
        patch.Connections.ShouldContain(c => c.SourceNode == steps.Id && c.SourcePort == 1 && c.TargetNode == envelope.Id);
    }

    /// <summary>A selector is checked against the module it follows, and the complaint stands on the selector.</summary>
    [Fact]
    public void A_selector_a_call_has_no_output_for_is_refused_where_it_stands()
    {
        var load = Try("let beats = tempo(bpm: 104).beat");

        load.Report.ShouldContain("has no output called 'beat'");
        load.Issues.ShouldContain(i => i.Line == 1 && i.Column == 29);
    }

    /// <summary>
    /// A statement that reads cleanly and stops short of its line says so. What
    /// is left would otherwise be skipped without a word, and the patch would
    /// build as though it had never been written.
    /// </summary>
    [Fact]
    public void What_is_left_of_a_line_is_complained_about()
    {
        var load = Try("let slow = sine(freq: 0.2) 0.5");

        load.Report.ShouldContain("the statement ended before '0.5', and nothing reads the rest of the line");
        load.Issues.ShouldContain(i => i.Line == 1 && i.Column == 28);
    }

    /// <summary>
    /// A position takes two signals and nothing else does. The Sequence preset
    /// is why: its 'steps |> note(note: _)' would otherwise have put the sequencer's
    /// gate into Note's octave and its index into the cents — a patch that
    /// compiles, plays, and is not a tune.
    /// </summary>
    [Fact]
    public void Only_a_position_takes_more_than_one_signal()
    {
        var patch = Build("notes() |> note(note: _) |> out.left");

        var steps = patch.Nodes.Single(n => n.TypeId == "seq.notes");
        var note = patch.Nodes.Single(n => n.TypeId == "audio.note");

        patch.IncomingTo(note.Id, 0).ShouldBe(new Connection(steps.Id, 0, note.Id, 0));
        patch.IncomingTo(note.Id, 1).ShouldBeNull();
        patch.IncomingTo(note.Id, 2).ShouldBeNull();
    }

    /// <summary>The pair a Space module hands on, which is what makes geometry chain.</summary>
    [Fact]
    public void A_position_is_carried_on_even_where_the_names_differ()
    {
        // Polar's outputs are radius and angle, and Checker's inputs are x and
        // y. What matches is that both are a position, not what they are called.
        var patch = Build("polar() |> checker(size: 3) |> out.color");

        var polar = patch.Nodes.Single(n => n.TypeId == "space.polar");
        var checker = patch.Nodes.Single(n => n.TypeId == "pattern.checker");

        patch.IncomingTo(checker.Id, 0).ShouldBe(new Connection(polar.Id, 0, checker.Id, 0));
        patch.IncomingTo(checker.Id, 1).ShouldBe(new Connection(polar.Id, 1, checker.Id, 1));
    }

    /// <summary>
    /// A module after a pipe needs no brackets. It is the obvious way to write
    /// it in a language made of pipes, and refusing it cost a whole run: the
    /// complaint landed on one line, every binding after it went unread, and
    /// what came back was three more complaints about names that had never been
    /// made.
    /// </summary>
    [Fact]
    public void A_module_after_a_pipe_needs_no_brackets()
    {
        var patch = Build("t |> sine |> out.left");

        patch.Nodes.ShouldContain(n => n.TypeId == "osc.sine");
        patch.Reaches().Sound.ShouldBeTrue();
    }

    /// <summary>But a binding still has to say which socket, since it has several.</summary>
    [Fact]
    public void A_binding_after_a_pipe_still_needs_its_socket() =>
        Try("let a = sine()\nrings() |> a |> out.color").Report.ShouldContain("not a socket");

    /// <summary>
    /// Arithmetic on what a pipe just made. The pipe is the loosest operator
    /// there is, because `t * 0.2 |> sine()` needs it to be — so this cannot
    /// mean what it looks like, and the complaint is the fix rather than the
    /// rule.
    /// </summary>
    [Fact]
    public void Arithmetic_after_a_pipeline_is_told_where_the_brackets_go()
    {
        var report = Try("let s = notes() [ C2 ]\nlet pitch = s |> note(note: _) * 2").Report;

        report.ShouldContain("cannot follow a pipeline");
        report.ShouldContain("(a |> b) * 2");
    }

    [Fact]
    public void The_bracketed_form_is_what_was_meant() =>
        Build("let s = notes() [ C2 ]\nlet pitch = (s |> note(note: _)) * 2\nsaw(freq: pitch) |> out.left").Nodes
            .Single(n => n.TypeId == MathModules.ExpressionTypeId).StateOf("expression")!["formula"]!.GetValue<string>().ShouldBe("a * 2");

    /// <summary>A comma before the bracket is a habit, not a mistake worth a refusal.</summary>
    [Fact]
    public void A_trailing_comma_is_forgiven() =>
        Build("sine(freq: 2, amp: 0.5,) |> out.left").Nodes
            .Single(n => n.TypeId == "osc.sine").InputValues[3].ShouldBe(0.5f);

    /// <summary>
    /// A complaint quotes the line it is about. One mistake stops a statement
    /// being read, so every name it was going to make is missing too — and
    /// without the line in front of them, neither a person nor a model can tell
    /// which of four complaints is the cause and which three are its wake.
    /// </summary>
    [Fact]
    public void A_complaint_shows_the_line_it_is_about()
    {
        var report = Try("rings() |> out.color\nnonesuch() |> out.color").Report;

        report.ShouldContain("nonesuch() |> out.color");
        report.ShouldContain("^");
        report.ShouldContain("2:1:");
    }

    // --- names -----------------------------------------------------------------

    [Fact]
    public void A_module_is_named_by_the_last_part_of_its_type_id() =>
        Build("kaleidoscope() |> out.color").Nodes
            .ShouldContain(n => n.TypeId == "space.kaleidoscope");

    /// <summary>Two of the ninety collide, and the answer is to say which.</summary>
    [Fact]
    public void An_ambiguous_short_name_names_both_candidates()
    {
        var report = Try("mix(0, 1, 0.5) |> out.color").Report;

        report.ShouldContain("color.mix");
        report.ShouldContain("math.mix");
    }

    [Fact]
    public void A_type_id_written_in_full_settles_it() =>
        Build("math.mix(0, 1, 0.5) |> out.color").Nodes.ShouldContain(n => n.TypeId == "math.mix");

    /// <summary>Said and not guessed at: the nearest name is as often the wrong one.</summary>
    [Fact]
    public void A_module_that_does_not_exist_is_named_and_nothing_is_guessed() =>
        Try("kaleidoscop() |> out.color").Report.ShouldNotContain("kaleidoscope'");

    [Fact]
    public void A_socket_with_a_space_in_its_name_is_written_with_an_underscore() =>
        Build("remap(t, in_low: 2) |> out.left").Nodes.Single(n => n.TypeId == "math.remap").InputValues[1].ShouldBe(2f);

    // --- sugar ------------------------------------------------------------------

    /// <summary>One clock however often it is written, which is what every preset does by hand.</summary>
    [Fact]
    public void The_clock_is_one_node_however_often_it_is_read()
    {
        var patch = Build("rings(freq: t * 2, offset: t * 3) |> out.color");

        patch.Nodes.Count(n => n.TypeId == SourceModules.TimeTypeId).ShouldBe(1);
    }

    [Fact]
    public void A_note_is_a_number_on_a_note_socket() =>
        Build("note(A3) |> out.left").Nodes
            .Single(n => n.TypeId == "audio.note").InputValues[0].ShouldBe(57f);

    /// <summary>A Duration socket holds the power of ten, which is the trap the literal exists to remove.</summary>
    [Fact]
    public void A_duration_is_written_as_a_time_and_stored_as_a_decade()
    {
        var patch = Build("adsr(attack: 10ms, decay: 100ms, sustain: 0.5, release: 1s) |> out.left");
        var adsr = patch.Nodes.Single(n => n.TypeId == EnvelopeModules.AdsrTypeId);

        adsr.InputValues[1].ShouldBe(-2f, 0.0001f);
        adsr.InputValues[2].ShouldBe(-1f, 0.0001f);
        adsr.InputValues[4].ShouldBe(0f, 0.0001f);
    }

    /// <summary>
    /// The trap the literal exists to remove, closed at the one place it can be.
    /// A Duration socket holds a power of ten, so "attack: 0.01" meaning ten
    /// milliseconds is a whole second — and an envelope written that way is a
    /// drone where a drum was wanted. Nothing about the number says which was
    /// meant, so a bare one is refused and the complaint says both readings.
    /// </summary>
    [Fact]
    public void A_bare_number_on_a_socket_that_holds_time_is_refused()
    {
        var report = Try("adsr(attack: 0.01, decay: 0.1) |> out.left").Report;

        report.ShouldContain("power of ten");
        report.ShouldContain("1.02 s");
        report.ShouldContain("Write 10ms");
    }

    [Fact]
    public void A_time_written_as_one_is_taken() =>
        Build("adsr(attack: 10ms) |> out.left").Nodes
            .Single(n => n.TypeId == EnvelopeModules.AdsrTypeId).InputValues[1].ShouldBe(-2f, 0.0001f);

    /// <summary>
    /// The kick the assistant's briefing offers as a worked example. It is in
    /// there because a model reached for a Sample and a filename that did not
    /// exist, so this has to be a patch that actually builds — untested advice
    /// in a briefing is worse than none.
    /// </summary>
    [Fact]
    public void The_worked_kick_in_the_briefing_builds()
    {
        var patch = Build("""
            let beat  = values(rate: 4) [ 1 ~ 1 ~ ]
            let level = beat.gate |> adsr(gate: _, attack: 1ms, decay: 240ms, sustain: 0, release: 80ms)
            let drop  = beat.gate |> adsr(gate: _, attack: 0.5ms, decay: 40ms, sustain: 0, release: 16ms)
            let kickFreq = drop |> remap(0..1, 47..205)
            let kick  = sine(freq: kickFreq) * level

            let line  = notes(rate: 4) [ A1 A1 E2 A1 ]
            let bassFreq = line |> note(note: _)
            let bass  = saw(freq: bassFreq, amp: 0.8)
                          * (line.gate |> adsr(gate: _, attack: 2ms, decay: 120ms, sustain: 0.3, release: 60ms))

            mixer(kick, 1, bass, 0.7) |> out.left
            """);

        patch.Reaches().Sound.ShouldBeTrue();
        patch.CompileForAudio(NodeCatalog.BuiltIn).Issues
            .ShouldNotContain(i => i.Severity == IssueSeverity.Error);

        // Every oscillator has a pitch reaching it. One left at its default sits
        // at 1 Hz, below hearing, and compiles without a word — which is what the
        // example is guarding against.
        foreach (var osc in patch.Nodes.Where(n => n.TypeId.StartsWith("osc.", StringComparison.Ordinal)))
            patch.IncomingTo(osc.Id, 1).ShouldNotBeNull($"{osc.TypeId} has no pitch");

        // Every envelope opens on a sequencer's gate, which is the whole point
        // of the example — on the note value it would never close, because a
        // note number is far above what counts as open.
        var sequencers = patch.Nodes
            .Where(n => n.TypeId is "seq.values" or "seq.notes")
            .Select(n => n.Id)
            .ToHashSet();

        foreach (var adsr in patch.Nodes.Where(n => n.TypeId == EnvelopeModules.AdsrTypeId))
        {
            var gate = patch.IncomingTo(adsr.Id, 0).ShouldNotBeNull();

            sequencers.ShouldContain(gate.SourceNode);
            gate.SourcePort.ShouldBe(1, "the gate, not the note");
        }
    }

    [Fact]
    public void A_duration_on_a_socket_that_is_not_one_is_refused() =>
        Try("sine(freq: 20ms) |> out.left").Report.ShouldContain("not read as a length of time");

    [Fact]
    public void A_note_on_a_socket_that_is_not_one_is_refused() =>
        Try("sine(freq: A3) |> out.left").Report.ShouldContain("not read as a note");

    /// <summary>Two literals are a knob that has already been worked out, not a Divide.</summary>
    [Fact]
    public void Arithmetic_between_two_numbers_is_folded()
    {
        var patch = Build("value(1 / 12) |> out.color");

        patch.Nodes.ShouldNotContain(n => n.TypeId == "math.div");
        patch.Nodes.Single(n => n.TypeId == "value").InputValues[0].ShouldBe(1f / 12f, 0.0001f);
    }

    /// <summary>A remainder worked out between two numbers is the one Modulo takes of a signal.</summary>
    [Fact]
    public void A_remainder_between_two_numbers_wraps_the_way_modulo_does()
    {
        var patch = Build("value(-5 % 3) |> out.color");

        patch.Nodes.Single(n => n.TypeId == "value").InputValues[0].ShouldBe(1f);
    }

    [Fact]
    public void Arithmetic_involving_a_signal_is_an_expression()
    {
        var patch = Build("value(0.5) * t |> out.color");

        var expression = patch.Nodes.Single(n => n.TypeId == MathModules.ExpressionTypeId);

        Formula(expression).ShouldBe("a * b");
        patch.Nodes.ShouldNotContain(n => n.TypeId.StartsWith("math.", StringComparison.Ordinal)
            && n.TypeId != MathModules.ExpressionTypeId);
    }

    [Fact]
    public void A_pipe_is_looser_than_a_multiply()
    {
        // t * 0.2 |> sine() is (t * 0.2) |> sine(): one Expression, fed by Time,
        // feeding the oscillator's domain.
        var patch = Build("t * 0.2 |> sine() |> out.left");

        var expression = patch.Nodes.Single(n => n.TypeId == MathModules.ExpressionTypeId);
        var sine = patch.Nodes.Single(n => n.TypeId == "osc.sine");

        Formula(expression).ShouldBe("a * 0.2");
        patch.IncomingTo(sine.Id, 0)!.SourceNode.ShouldBe(expression.Id);
    }

    /// <summary>
    /// However much arithmetic there is, it is one block: the numbers are written
    /// into the formula and the signals are its sockets, each once.
    /// </summary>
    [Fact]
    public void A_whole_sum_is_one_expression()
    {
        var patch = Build("(x * 2 - 1) * (y + 0.5) - -x / 3 |> out.color");

        var expression = patch.Nodes.Single(n => n.TypeId == MathModules.ExpressionTypeId);
        var coord = patch.Nodes.Single(n => n.TypeId == SourceModules.CoordTypeId);

        Formula(expression).ShouldBe("(a * 2 - 1) * (b + 0.5) - -a / 3");
        patch.IncomingTo(expression.Id, 0)!.SourcePort.ShouldBe(SourceModules.CoordXPort);
        patch.IncomingTo(expression.Id, 1)!.SourcePort.ShouldBe(SourceModules.CoordYPort);
        patch.IncomingTo(expression.Id, 0)!.SourceNode.ShouldBe(coord.Id);
    }

    /// <summary>
    /// Brackets are kept wherever dropping them would group the sum another way —
    /// on the right of an operator as strong as itself, always, because floats do
    /// not reassociate.
    /// </summary>
    [Theory]
    [InlineData("x - (y - t)", "a - (b - c)")]
    [InlineData("x + (y + t)", "a + (b + c)")]
    [InlineData("x + y + t", "a + b + c")]
    [InlineData("x * (y + t)", "a * (b + c)")]
    [InlineData("x / y * t", "a / b * c")]
    [InlineData("-(x + y)", "-(a + b)")]
    [InlineData("-x * y", "-a * b")]
    [InlineData("x % 1 / 12", "a % 1 / 12")]
    [InlineData("x * (1 / 12)", "a * 0.083333336")]
    public void A_formula_groups_as_the_text_did(string written, string formula) =>
        Formula(Build($"{written} |> out.color").Nodes
            .Single(n => n.TypeId == MathModules.ExpressionTypeId)).ShouldBe(formula);

    /// <summary>
    /// Four sockets, so a sum reading five signals hands its busier side to an
    /// Expression of its own, which the other reads as one.
    /// </summary>
    [Fact]
    public void More_signals_than_sockets_is_two_expressions()
    {
        var patch = Build("(x + y + t + radius) * angle |> out.color");

        var expressions = patch.Nodes.Where(n => n.TypeId == MathModules.ExpressionTypeId).ToList();

        expressions.Select(Formula).Order().ShouldBe(["a * b", "a + b + c + d"]);

        var outer = expressions.Single(n => Formula(n) == "a * b");
        var inner = expressions.Single(n => Formula(n) == "a + b + c + d");

        patch.IncomingTo(outer.Id, 0)!.SourceNode.ShouldBe(inner.Id);
    }

    [Fact]
    public void A_note_in_a_sum_with_a_signal_is_refused() =>
        Try("x + A3 |> out.left").Report.ShouldContain("on a scale nobody meant");

    private static string Formula(NodeInstance node) =>
        node.StateOf("expression")?["formula"]?.GetValue<string>() ?? string.Empty;

    // --- the Output --------------------------------------------------------------

    [Fact]
    public void Every_patch_has_its_output_already() =>
        Build(string.Empty).Nodes.ShouldHaveSingleItem().TypeId.ShouldBe(OutputModule.TypeId);

    [Fact]
    public void A_second_output_is_refused() =>
        Try("output() |> out.color").Report.ShouldContain("already has its Output");

    // --- what a module carries -----------------------------------------------------

    [Fact]
    public void A_step_block_becomes_the_notes_on_the_node()
    {
        var patch = Build("notes(rate: 3) [ A3 C4 D4 E4 ] |> out.left");
        var steps = StepsExtra.Of(patch.Nodes.Single(n => n.TypeId == "seq.notes"));

        steps.Select(s => s.Value).ShouldBe([57f, 60f, 62f, 64f]);
        steps.Select(s => s.Length).ShouldBe([1f, 1f, 1f, 1f]);
    }

    [Fact]
    public void A_rest_is_a_step_with_no_volume() =>
        StepsExtra.Of(Build("notes() [ A3 ~ ] |> out.left").Nodes.Single(n => n.TypeId == "seq.notes"))
            .Select(s => s.Volume).ShouldBe([1f, 0f]);

    /// <summary>
    /// A rest and a silenced note sound alike and are not the same step. The
    /// second keeps its pitch, which is what a phrase does when it holds a note
    /// through a gap — and it is what Whole band's lead is written with.
    /// </summary>
    [Fact]
    public void A_rest_and_a_silenced_note_are_different_steps()
    {
        var rest = StepsExtra.Of(
            Build("notes() [ ~ ] |> out.left").Nodes.Single(n => n.TypeId == "seq.notes"))[0];

        var silenced = StepsExtra.Of(
            Build("notes() [ E5%0 ] |> out.left").Nodes.Single(n => n.TypeId == "seq.notes"))[0];

        rest.Volume.ShouldBe(0f);
        silenced.Volume.ShouldBe(0f);

        rest.Value.ShouldBe(0f);
        silenced.Value.ShouldBe(76f);
    }

    [Fact]
    public void A_subdivision_shares_out_one_step()
    {
        var steps = StepsExtra.Of(
            Build("notes() [ A3 [C4 E4] ] |> out.left").Nodes.Single(n => n.TypeId == "seq.notes"));

        steps.Select(s => s.Value).ShouldBe([57f, 60f, 64f]);
        steps.Select(s => s.Length).ShouldBe([1f, 0.5f, 0.5f]);
    }

    [Fact]
    public void Elongation_makes_one_longer_step() =>
        StepsExtra.Of(Build("notes() [ A3@3 C4 ] |> out.left").Nodes.Single(n => n.TypeId == "seq.notes"))
            .Select(s => s.Length).ShouldBe([3f, 1f]);

    /// <summary>Repetition keeps every step the same length, so the module stays on its cheap path.</summary>
    [Fact]
    public void Repetition_makes_several_even_steps()
    {
        var steps = StepsExtra.Of(
            Build("notes() [ A3!3 ] |> out.left").Nodes.Single(n => n.TypeId == "seq.notes"));

        steps.Count.ShouldBe(3);
        // ReSharper disable once CompareOfFloatsByEqualityOperator
        steps.Select(s => s.Value).ShouldAllBe(v => v == 57f);
        // ReSharper disable once CompareOfFloatsByEqualityOperator
        steps.Select(s => s.Length).ShouldAllBe(l => l == 1f);
    }

    /// <summary>Eight steps, three of them sounding, spread as evenly as eight allows.</summary>
    [Fact]
    public void A_euclidean_pattern_spreads_what_sounds()
    {
        var steps = StepsExtra.Of(
            Build("values() [ 1(3,8) ] |> out.left").Nodes.Single(n => n.TypeId == "seq.values"));

        steps.Count.ShouldBe(8);
        steps.Count(s => s.Volume > 0f).ShouldBe(3);
    }

    /// <summary>Alternation is unrolled rather than scheduled, and the rate is halved to pay for it.</summary>
    [Fact]
    public void Alternation_doubles_the_list_and_halves_the_rate()
    {
        var patch = Build("notes(rate: 4) [ <A3 C4> E4 ] |> out.left");
        var node = patch.Nodes.Single(n => n.TypeId == "seq.notes");

        StepsExtra.Of(node).Select(s => s.Value).ShouldBe([57f, 64f, 60f, 64f]);
        node.InputValues[1].ShouldBe(2f);
    }

    [Fact]
    public void A_scale_block_becomes_the_pitch_classes() =>
        ScaleExtra.Of(Build("quantiser() [ C D E G A ] |> out.left").Nodes
            .Single(n => n.TypeId == PitchModules.QuantiserTypeId)).ShouldBe([0, 2, 4, 7, 9]);

    [Fact]
    public void A_player_names_its_file() =>
        SampleExtra.Of(Build("""sample("kick.wav") |> out.left""").Nodes
            .Single(n => n.TypeId == SourceModules.SampleTypeId)).ShouldBe("kick.wav");

    /// <summary>A normalled socket has no knob, and the refusal says what is driving it instead.</summary>
    [Fact]
    public void A_knob_on_a_normalled_socket_is_refused() =>
        Try("sine(in: 0.5) |> out.left").Report.ShouldContain("normalled");

    /// <summary>Nor has one that carries an earlier input, so a number or a panel knob there would do nothing.</summary>
    [Theory]
    [InlineData("out.right = 0.1", "'right' is normalled to left and has no knob.")]
    [InlineData("audio.autochord(note: 62) |> out.left", "'note' is normalled to tonic and has no knob.")]
    [InlineData("panel side = 0.2\nout.right = side", "'right' is normalled to left and has no knob.")]
    public void A_knob_on_an_input_that_carries_another_is_refused(string source, string said)
    {
        var issue = Try(source).Issues.ShouldHaveSingleItem();

        issue.Code.ShouldBe(IssueCode.NormalledSocket);
        issue.Message.ShouldStartWith(said);
    }

    /// <summary>The text refuses a number on exactly the inputs that never read one, whatever the module.</summary>
    [Fact]
    public void A_number_is_refused_only_where_something_drives_the_input()
    {
        foreach (var def in NodeCatalog.BuiltIn.All)
        {
            for (var port = 0; port < def.Inputs.Count; port++)
            {
                var socket = SocketNames.Written(def.Inputs[port]);
                var source = def.TypeId == OutputModule.TypeId ? $"out.{socket} = 0.5" : $"let m = {def.TypeId}({socket}: 0.5)";
                var driven = NodeCatalog.BuiltIn.Driver(def, port) is not null;

                Try(source).Issues.Any(i => i.Code == IssueCode.NormalledSocket).ShouldBe(driven, source);
            }
        }
    }

    // --- defs and groups ------------------------------------------------------------

    [Fact]
    public void A_def_is_stamped_out_at_every_call_site()
    {
        var patch = Build("""
            def tone(hz) = sine(freq: hz, amp: 0.5)

            tone(110) + tone(220) |> out.left
            """);

        patch.Nodes.Where(n => n.TypeId == "osc.sine").Select(n => n.InputValues[1]).Order().ShouldBe([110f, 220f]);
    }

    [Fact]
    public void A_def_may_hand_back_several_things()
    {
        var patch = Build("""
            def voice(hz) = {
              let level = sine(freq: 0.1, amp: 0.5, bias: 0.5)
              let tone  = sine(freq: hz)
              (tone, level)
            }

            let (a, b) = voice(110)

            a * b |> out.left
            """);

        patch.Nodes.Count(n => n.TypeId == "osc.sine").ShouldBe(2);

        // The names are the def's own. A node takes the name it was made under,
        // and reading it again outside as 'a' does not rename it — the label
        // says where the module came from rather than where it was last
        // mentioned.
        patch.Nodes.ShouldContain(n => n.Name == "tone");
        patch.Nodes.ShouldContain(n => n.Name == "level");

        // Both results reach the multiply, which is what taking them apart was for.
        var mul = patch.Nodes.Single(n => n.TypeId == MathModules.ExpressionTypeId);

        patch.IncomingTo(mul.Id, 0).ShouldNotBeNull();
        patch.IncomingTo(mul.Id, 1).ShouldNotBeNull();
    }

    [Fact]
    public void A_def_that_calls_itself_is_refused() =>
        Try("def loop(a) = loop(a)\nloop(1) |> out.color").Report.ShouldContain("calls itself");

    [Fact]
    public void A_group_is_a_box_round_what_was_declared_in_it()
    {
        var patch = Build("""
            group "Voice" {
              let pitch = value(110)
              let tone  = sine(freq: pitch)
            }

            tone |> out.left
            """);

        var group = patch.Groups.ShouldHaveSingleItem();

        group.Name.ShouldBe("Voice");
        group.Members.Count.ShouldBe(2);
    }

    // --- naming and layout -------------------------------------------------------------

    /// <summary>A let name becomes the label, so a patch built from text opens already named.</summary>
    [Fact]
    public void A_binding_names_the_node_it_placed() =>
        Build("let carrier = sine(freq: 2) |> out.left").Nodes
            .ShouldContain(n => n.Name == "carrier" && n.TypeId == "osc.sine");

    [Fact]
    public void The_patch_is_laid_out_rather_than_left_at_the_origin() =>
        Build("rings() |> hsv(hue: _) |> out.color").Nodes
            .Select(n => n.X).Distinct().Count().ShouldBeGreaterThan(1);

    // --- complaints ------------------------------------------------------------------

    [Fact]
    public void A_name_that_was_never_bound_is_reported() =>
        Try("missing |> out.color").Report.ShouldContain("nothing here is called 'missing'");

    [Fact]
    public void Every_mistake_is_reported_rather_than_only_the_first() =>
        Try("nope() |> out.color\nalso() |> out.color").Issues.Count.ShouldBe(2);

    [Fact]
    public void A_complaint_says_where_it_is() =>
        Try("\n\nnope() |> out.color").Issues.ShouldHaveSingleItem().Line.ShouldBe(3);

    /// <summary>A socket keeps a float, so a number past the largest one is refused rather than kept as infinity.</summary>
    [Theory]
    [InlineData("sine(freq: BIG) |> out.left")]
    [InlineData("panel speed = 0.5\nsine(freq: speed(100..BIG)) |> out.left")]
    [InlineData("panel speed = 0.5\nsine(freq: speed(100..800, knee: BIG)) |> out.left")]
    [InlineData("voice(voices: BIG) |> out.left")]
    public void A_number_too_large_for_a_float_is_refused_where_it_would_be_kept(string source)
    {
        var load = Try(source.Replace("BIG", "1" + new string('0', 40), StringComparison.Ordinal));

        load.Issues.ShouldContain(issue => issue.Code == IssueCode.OutOfRange, load.Report);
        Should.NotThrow(() => PatchIO.ToJson(load.Patch));
    }

    [Fact]
    public void Nothing_in_a_source_file_can_throw() =>
        Should.NotThrow(() => PatchLanguage.Build("let ( = |> ) [ \" 3..", NodeCatalog.BuiltIn));
}
