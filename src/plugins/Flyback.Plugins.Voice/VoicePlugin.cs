using Flyback.Core.Graph;
using Flyback.Plugins;
using Flyback.Plugins.Voice;

// Every module Register adds, so it can be listed before the plugin runs.
[assembly: FlybackModule("flyback.voice.osc", "Supersaw")]
[assembly: FlybackModule("flyback.voice.fold", "Fold")]
[assembly: FlybackModule("flyback.voice.crush", "Crush")]
[assembly: FlybackModule("flyback.voice.decay", "Decay")]
[assembly: FlybackModule("flyback.voice.euclid", "Euclid")]
[assembly: FlybackModule("flyback.voice.stroke", "Stroke")]
[assembly: FlybackModule("flyback.voice.fade", "Fade")]
[assembly: FlybackModule("flyback.voice.wander", "Wander")]
[assembly: FlybackModule("flyback.voice.drum", "Drum")]
[assembly: FlybackModule("flyback.voice.bell", "Bell")]
[assembly: FlybackModule("flyback.voice.fm", "FM")]
[assembly: FlybackModule("flyback.voice.hiss", "Hiss")]

namespace Flyback.Plugins.Voice;

/// <summary>
/// What makes a tone and what is done to it before it leaves the instrument: the
/// stacked oscillator, the drum and the noises, the fold and the crush that shape a waveform,
/// and the envelopes, the rhythm and the fade that play it, each written in the text language.
/// </summary>
/// <remarks>
/// Filter, Noise, Slew and Drive are the engine's own, nothing about them being
/// particular to a voice (ADR-0128).
/// </remarks>
public sealed class VoicePlugin : IFlybackPlugin
{
    internal static ModuleProvider Provider { get; } = new("flyback.voice", "Voice");

    public PluginInfo Info { get; } = new(
        "flyback.voice",
        "Voice",
        "A seven-oscillator supersaw, a four-operator FM synth, a drum, a bell, a hiss "
        + "and a wandering value, a fold and a crush to shape them, struck and counted envelopes with a "
        + "Euclidean rhythm to play them, and a fade to arrange them.");

    public void Register(IPluginRegistry registry)
    {
        registry.AddModules(Provider, ModuleText.Modules(typeof(VoicePlugin).Assembly, "flyback.voice.fbks"));

        registry.AddPresets(
        [
            PresetText.Preset(typeof(VoicePlugin).Assembly, "Supersaw", "Supersaw.fbks"),
            PresetText.Preset(typeof(VoicePlugin).Assembly, "Filter sweep", "FilterSweep.fbks"),
            PresetText.Preset(typeof(VoicePlugin).Assembly, "Struck", "Struck.fbks"),
            PresetText.Preset(typeof(VoicePlugin).Assembly, "Euclid kit", "EuclidKit.fbks", PresetKind.Interplay),
        ]);
    }
}
