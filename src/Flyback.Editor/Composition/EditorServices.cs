using System.Net;
using Flyback.Assist.Decide;
using Flyback.Assist.Keys;
using Flyback.Editor.Assist;
using Flyback.Editor.Bars;
using Flyback.Editor.Canvas;
using Flyback.Editor.Capture;
using Flyback.Editor.Controls;
using Flyback.Editor.Decide;
using Flyback.Editor.Files;
using Flyback.Editor.Gallery;
using Flyback.Editor.Hubs;
using Flyback.Editor.Inspect;
using Flyback.Editor.Keys;
using Flyback.Editor.Knobs;
using Flyback.Editor.Midi;
using Flyback.Editor.Notices;
using Flyback.Editor.PluginPackages;
using Flyback.Editor.Sequence;
using Flyback.Editor.Settings;
using Flyback.Editor.Shell;
using Flyback.Editor.Site;
using Flyback.Editor.Tutorials;
using Flyback.Editor.Windows;
using Flyback.Engine.Compile;
using Flyback.Host;
using Flyback.Plugins.Hosting;
using Flyback.Ui.Audio;
using Flyback.Ui.Controls;
using Microsoft.Extensions.DependencyInjection;

namespace Flyback.Editor.Composition;

/// <summary>
/// The editor's composition root: every hub, region and service of one window, and
/// the window itself, registered in one container (ADR-0150).
/// </summary>
/// <remarks>
/// One container per window, so everything is a singleton of it, and every class of
/// the editor's own is built from its constructor. Where two need each other, one
/// takes a <see cref="Lazy{T}"/> of the other and asks for it only once it acts. The
/// factories below are for what is not the editor's own, which the viewer and the
/// tests build by hand as well: the sound and a value that may be absent.
/// </remarks>
internal static class EditorServices
{
    /// <summary>Builds the desktop window around the editor the container composes.</summary>
    public static MainWindow Window(this ServiceProvider provider)
    {
        // Every reactor is built here, so no notice raised later builds one mid-chain.
        var window = provider.GetRequiredService<Reactions>().Building(provider.GetRequiredService<MainWindow>);
        window.Closed += (_, _) => provider.Dispose();
        provider.GetRequiredService<Starting>().Run(StartPhase.Built);
        return window;
    }

    /// <summary>Builds the editor the container composes, for a host that is not a desktop window: a page.</summary>
    public static EditorView View(this ServiceProvider provider)
    {
        var view = provider.GetRequiredService<Reactions>().Building(provider.GetRequiredService<EditorView>);
        provider.GetRequiredService<Starting>().Run(StartPhase.Built);
        return view;
    }

    /// <summary>The container a window is composed in, with any registration <paramref name="replace"/> swaps. Nothing is resolved from it.</summary>
    /// <param name="validate">Whether every registration is checked to be buildable, which costs a walk of the whole graph.</param>
    public static ServiceProvider Provider(EditorSetup? setup = null, Action<IServiceCollection>? replace = null, bool validate = false)
    {
        return Build(new ServiceCollection().AddEditor(setup ?? new EditorSetup()), replace, validate);
    }

    /// <summary>The canvas's services alone, without the rest of the editor; only tests call it.</summary>
    public static ServiceProvider CanvasProvider(Action<IServiceCollection>? replace = null, bool validate = false) =>
        Build(new ServiceCollection().AddCanvas(), replace, validate);

    private static ServiceProvider Build(IServiceCollection services, Action<IServiceCollection>? replace, bool validate)
    {
        replace?.Invoke(services);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = validate });
    }

    private static IServiceCollection AddEditor(this IServiceCollection services, EditorSetup setup)
    {
        services.AddSingleton(setup.Folders);
        services.AddSingleton(setup.Launch);
        services.AddSingleton(setup.Host);
        services.AddSingleton<IIlCompilerSetup>(setup.Launch);
        services.AddSingleton(setup.Usage);
        services.AddSingleton(setup.Plugins);
        services.AddSingleton<Packs.BrowserPacks>();
        services.AddSingleton<Packs.PackShelf>();
        services.AddSingleton(setup.Assistants);

        // Long enough for a plugin to download. The site packs a preset with brotli; a page's browser unpacks for itself.
        var site = services.AddHttpClient(SiteAccess.Client, http => http.Timeout = TimeSpan.FromMinutes(5));

        if (!OperatingSystem.IsBrowser())
            site.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip | DecompressionMethods.Deflate,
            });

        // A model is hundreds of megabytes, so a download has no deadline but a cancel.
        services.AddHttpClient(DecisionsSection.Client, http => http.Timeout = Timeout.InfiniteTimeSpan);

        services.AddSingleton<IPresetFolder>(setup.Folders);
        services.AddSingleton<PresetLibrary>();
        services.AddPart<OutputSettingRepository>();
        services.AddPart<SettingsSession>();
        services.AddPart<RestartQuestion>();
        services.AddSingleton<Starting>();
        services.AddPart<SettingsStart>();
        services.AddPart<EditorStart>();

        services.AddSingleton<IStillShelf, FolderStills>();
        services.AddPart<PresetThumbnails>();
        services.AddPart<PresetGallery>();

        services.AddPart<PluginHubFactory>();
        services.AddPart<PluginInstallerFactory>();
        services.AddSingleton(sp => Sound.Open(
            sp.GetRequiredService<PluginCatalog>(),
            sp.GetRequiredService<OutputSettingRepository>().Current));

        services.AddTransport();

        // Nothing is opened by this either: the microphone is listened to only while a running sound has a Line In.
        services.AddSingleton(sp => new LineIn(
            sp.GetRequiredService<PluginCatalog>(),
            sp.GetRequiredService<IAudioEngine>(),
            () => sp.GetRequiredService<OutputSettingRepository>().Current));

        services.AddSingleton(setup.Plugins.PreferredMidiInput);
        services.AddSingleton(sp => sp.GetRequiredService<EditorFolders>().InstrumentFolder is { } folder
            ? InstrumentLibrary.Load(folder)
            : InstrumentLibrary.Shipped());

        services.AddPart<AssistantSettingRepository>();
        services.AddPart<AssistantRunFactory>();
        services.AddSingleton(_ => new Credentials(setup.SecretStores.Preferred));
        services.AddPart<AssistantConversation>();
        services.AddSingleton<IPatchConversation>(sp => sp.GetRequiredService<AssistantConversation>());

        services.AddSingleton<IAssistantEditor, AssistantEditor>();
        services.AddPart<AssistantPanel>();
        services.AddPart<DrivenEditor>();
        services.AddPart<TutorialPanel>();
        services.AddSingleton<AssistantSettingsPage>();
        services.AddPart<ChosenAssistant>();

        services.AddSingleton<DecisionSettingRepository>();
        services.AddSingleton(sp => new Decisions(
            setup.DecisionModels.All,
            sp.GetRequiredService<DecisionSettingRepository>().Current,
            sp.GetRequiredService<Credentials>(),
            new ModelStore(sp.GetRequiredService<EditorFolders>().ModelFolder)));
        services.AddSingleton<ModuleFinder>();
        services.AddSingleton<IssueOrdering>();

        services.AddPart<WorkKeeper>();
        services.AddPart<WindowLayoutKeeper>();

        services.AddPart<ReportLine>();
        services.AddCanvas();
        services.AddPart<SourceView>();
        services.AddPart<PreviewHost>();
        services.AddSingleton<PictureAside>();

        services.AddPart<CaretFollow>();
        services.AddPart<Document>();
        services.AddPart<TextWriteBack>();
        services.AddSingleton<IDialog, WindowDialog>();
        services.AddSingleton<IFilePickers, WindowFilePickers>();
        services.AddSingleton<IMonitors, WindowMonitors>();
        services.AddSingleton<IFocus, WindowFocus>();
        services.AddSingleton<IClose, WindowClose>();
        services.AddSingleton<ITitle, WindowTitle>();
        services.AddSingleton<IBrowserStore, NoBrowserStore>();
        services.AddSingleton<IViewer, NoViewer>();
        services.AddPart<PatchTitle>();
        services.AddPart<SiteAccess>();
        services.AddPart<Playback>();
        services.AddPart<Measuring>();
        services.AddPart<MixChecking>();
        services.AddPart<RecordingState>();
        services.AddPart<PatchFiles>();
        services.AddPart<PatchViewing>();
        services.AddPart<UnsavedWork>();
        services.AddPart<PatchOpening>();
        services.AddPart<WorkRecovery>();
        services.AddPart<EditorOpened>();
        services.AddPart<UsageCounter>();

        services.AddTransient<LivePatchingRows>();
        services.AddPart<PictureSection>();
        services.AddPart<FullScreenSection>();
        services.AddPart<SoundSection>();
        if (setup.Host.Records) services.AddPart<RecordingSection>();
        if (setup.Host.Records && setup.Plugins.VideoOutputs.Count > 0) services.AddPart<SendingSection>();
        services.AddPart<PlayingSection>();
        services.AddPart<CanvasSection>();
        services.AddPart<FilesSection>();
        services.AddPart<AssistantSection>();
        services.AddPart<DecisionsSection>();
        services.AddPart<UpdatesSection>();
        services.AddPart<UsageSection>();
        services.AddPart<UsageQuestion>();
        services.AddPart<PrivacySection>();
        services.AddPart<PageSettings>();

        services.AddPart<PanelKnobs>();
        services.AddPart<ScreenKeys>();
        services.AddPart<KnobRandomizer>();
        services.AddPart<ModuleDie>();
        services.AddPart<Palette>();
        services.AddPart<Inspector>();
        services.AddSingleton<Renamer>();
        services.AddSingleton<InspectorSurface>();
        services.AddSingleton(sp => new InspectorRows(
            because => sp.GetRequiredService<NodeEditor>().History.Record(because),
            sp.GetRequiredService<TextWriteBack>().HandCameOff));
        services.AddSingleton<PatchHeader>();
        services.AddSingleton<MeasuredRows>();
        services.AddSingleton<SocketRows>();
        services.AddSingleton<FileRows>();
        services.AddSingleton<FieldRows>();
        services.AddSingleton<ExtraEditors>();
        services.AddSingleton<KeyboardSection>();
        services.AddSingleton<GroupInspector>();
        services.AddSingleton<LevelInspector>();
        services.AddSingleton<PatchLevels>();
        services.AddPart<PackOffer>();
        services.AddPart<PluginInstalls>();
        services.AddSingleton<PackSections>();
        services.AddPart<PackWindow>();
        services.AddPart<SoundFailureReport>();
        services.AddPart<PresetAudition>();
        services.AddSingleton<SavedPresets>();
        services.AddPart<SharedPresets>();
        services.AddPart<PresetSlot>();
        services.AddPart<SeekBar>();
        services.AddPart<VolumeSlider>();
        services.AddPart<TransportRow>();
        services.AddPart<Toolbar>();
        services.AddPart<StatusBar>();
        services.AddSingleton<MenuBar>();
        services.AddPart<TakeRecording>();
        services.AddPart<TransportControls>();
        services.AddPart<FullScreenPreview>();
        services.AddPart<LivePatching>();
        services.AddPart<LiveExtras>();
        services.AddPart<SequencePane>();
        services.AddPart<ShellLayout>();
        services.AddSingleton<EditorReadout>();

        services.AddSingleton<TouchTips>();
        services.AddPart<EditorView>();
        services.AddPart<MainWindow>();
        services.AddPart<WindowHolder>();

        return services;
    }
}
