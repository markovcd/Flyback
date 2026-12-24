using Flyback.Assist.Keys;
using Flyback.Assist.Surveys;
using Flyback.Plugins.Settings;

namespace Flyback.Assist;

/// <summary>
/// An assistant set up by an <see cref="AssistantSchema"/> and reached over one endpoint: all of it but the
/// format it speaks.
/// </summary>
public abstract class SchemaAssistant : IPatchAssistant, IModelSurvey
{
    public abstract string Id { get; }

    public abstract string Name { get; }

    /// <summary>Where somebody starts before anybody has asked the endpoint anything.</summary>
    public abstract AssistantSchema Schema { get; }

    /// <summary>What this one's key comes from. The host holds it; see ADR-0034.</summary>
    public virtual KeyCredential Credential => Schema.Credential;

    public abstract IReadOnlyList<SettingField> Form(SettingValues values);

    public AssistantSenses Senses(SettingValues values) => Schema.Surveyed(values).Senses(values);

    public Uri? Endpoint(SettingValues values) => Schema.Endpoint(values);

    /// <summary>
    /// Answered from the configuration alone — no request, no client, nothing
    /// that costs anything. The endpoint is only found out to be wrong when
    /// somebody actually asks it something, which is the honest moment for it.
    /// </summary>
    public string? Unavailable(AssistantConfig config)
    {
        if (!config.Client.HasKey)
            return $"No key yet — set {Schema.EnvironmentVariable}, or put one in Settings.";

        var chosen = Schema.Surveyed(config.Values).Read(config.Values);

        if (string.IsNullOrWhiteSpace(chosen.Model))
            return "No model chosen. Put one in Settings.";

        if (string.IsNullOrWhiteSpace(chosen.BaseUrl))
            return "No endpoint. Put one in Settings.";

        return Uri.TryCreate(chosen.BaseUrl, UriKind.Absolute, out var parsed) && parsed.Scheme is "http" or "https"
            ? null
            : $"'{chosen.BaseUrl}' is not an http or https address.";
    }

    public IPatchSession Start(PatchWorkbench workbench, AssistantConfig config) => Session(workbench, config);

    public IPatchSession? Resume(PatchWorkbench workbench, AssistantConfig config, string saved)
    {
        var session = Session(workbench, config);

        if (session.Take(saved)) return session;

        session.Dispose();
        return null;
    }

    /// <summary>
    /// Finds out what this is talking to, since a list of models written down here is the part that goes stale
    /// (<see cref="AssistantSchema.Surveyed"/>).
    /// </summary>
    public async Task<IReadOnlyList<ModelReport>> Survey(
        AssistantConfig config,
        SurveyOptions options,
        IProgress<string>? said = null,
        CancellationToken cancel = default)
    {
        var probe = Probe(config.Client, Schema.Read(config.Values).BaseUrl!);

        return await SurveyLoop.Run(probe, Schema.Asking(options, config.Values), said, cancel).ConfigureAwait(false);
    }

    /// <summary>A conversation in this one's format, with nothing asked yet.</summary>
    private protected abstract IKeptConversation Session(PatchWorkbench workbench, AssistantConfig config);

    /// <summary>What a survey asks the endpoint at <paramref name="address"/> in this one's format.</summary>
    private protected abstract IModelProbe Probe(IKeyedClient transport, string address);
}
