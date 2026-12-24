using Flyback.Assist.Keys;
using Flyback.Assist.Surveys;
using Flyback.Plugins.Settings;

namespace Flyback.Assist.OpenAi;

public sealed class OpenAiAssistant : SchemaAssistant
{
    public override string Id => "openai";

    public override string Name => "OpenAI-compatible";

    /// <remarks>
    /// The default is a model that can see, because looking is what most of this
    /// is. The three audio models take a sound and not a picture, which is why they
    /// are recorded with sight off and are an ear rather than a driver — see
    /// <see cref="AssistantChoices.EarModel"/>. The last two are the text-only
    /// weights of a local runtime, said so because a picture sent to either is a
    /// 400.
    /// <para>
    /// All of which is a guess about a service nobody named, and this is the
    /// adapter where that matters most, the endpoint being a field.
    /// <see cref="IModelSurvey"/> replaces the lot with what the endpoint said —
    /// see <see cref="AssistantSchema.Surveyed"/>.
    /// </para>
    /// </remarks>
    public override AssistantSchema Schema { get; } = new(
        "gpt-4o",
        [
            new AssistantModel("gpt-4o"),
            new AssistantModel("gpt-4o-mini"),
            new AssistantModel("gpt-4.1"),
            new AssistantModel("gpt-4o-audio-preview", Vision: false, Hearing: true),
            new AssistantModel("gpt-4o-mini-audio-preview", Vision: false, Hearing: true),
            new AssistantModel("gpt-audio", Vision: false, Hearing: true),
            new AssistantModel("llama3.1", Vision: false),
            new AssistantModel("qwen2.5", Vision: false),
        ],
        "OPENAI_API_KEY",
        "Any endpoint that speaks chat completions. On OpenAI, a restricted key in a "
        + "project of its own, allowed Model capabilities and nothing else. A local runtime "
        + "such as Ollama will accept any value as a key.",
        "https://api.openai.com/v1",
        BaseUrlEditable: true);

    /// <summary>
    /// The ordinary questions, declared by the schema rather than written out here
    /// — see <see cref="AssistantSchema.Form(SettingValues)"/>. Effort is grayed
    /// out, since <see cref="OpenAiSession"/> never sends it.
    /// </summary>
    public override IReadOnlyList<SettingField> Form(SettingValues values) =>
        Schema.Surveyed(values).Form(
            values,
            effortIgnored: "Never sent: the parameter differs from model to model, and a wrong guess is a 400.");

    private protected override IKeptConversation Session(PatchWorkbench workbench, AssistantConfig config) =>
        new OpenAiSession(
            workbench,
            Schema.Surveyed(config.Values).Read(config.Values),
            Schema.DefaultBaseUrl!,
            config.Client);

    private protected override IModelProbe Probe(IKeyedClient transport, string address) => new OpenAiProbe(transport, address);
}
