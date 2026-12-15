using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Flyback.Editor.Bars;
using Flyback.Editor.Composition;
using Flyback.Editor.Controls;
using Flyback.Editor.Gallery;
using Flyback.Editor.Packs;
using Flyback.Editor.Settings;
using Flyback.Editor.Shell;
using Flyback.Plugins.Audio;
using Flyback.Plugins.Hosting;
using Flyback.Ui.Audio;
using Flyback.Ui.Controls;
using Microsoft.Extensions.DependencyInjection;

namespace Flyback.Editor.Web;

/// <summary>
/// The editor in a page (ADR-0162): the shipped plugins that make modules, only its few
/// settings kept between visits, the picture on a canvas of its own, and the site it is served from.
/// </summary>
internal sealed class PageApp : Application
{
    /// <summary>The page's packs folder, in memory; <see cref="BrowserPacks"/> keeps what it holds.</summary>
    private const string PackFolder = "/packs";

    public override void Initialize() => EditorTheme.Apply(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not ISingleViewApplicationLifetime page)
            throw new NotSupportedException("The web editor runs in a page.");

        BrowserPacks.Restore(new PageStore(), PackFolder);

        var plugins = PluginHost.LoadLinked(typeof(PageApp).Assembly).WithPacks(PackFolder).Install();

        var provider = EditorServices.Provider(new EditorSetup { Plugins = plugins, Folders = new() { PackFolder = PackFolder }, Host = new() { Place = EditorPlace.Page, PresetSite = PageSite.Root, Home = PageSite.Home, WholeScreen = PageScreen.Take, PictureBehind = PageScreen.PictureBehind, ScrollPans = PagePlatform.OnMac(), ScrollIsMouse = PagePlatform.ScrollIsMouse } }, services =>
        {
            services.AddSingleton<Func<IGpuPreview>>(sp => () => new CanvasPreview(
                sp.GetRequiredService<IDialog>(),
                () => sp.GetRequiredService<TransportControls>().TogglePause()));
            services.AddSingleton<ITitle, PageTitle>();
            services.AddSingleton<IFocus, PageFocus>();
            services.AddSingleton<IBrowserStore, PageStore>();
            services.AddSingleton<IClose, PageClose>();
            services.AddSingleton<IStillShelf, PageStills>();
            services.AddSingleton<PageViewer>();
            services.AddSingleton<IViewer>(sp => sp.GetRequiredService<PageViewer>());
            services.AddSingleton<IAudioEngine, PageSound>();
            services.AddSingleton(new AudioSetup(new SilentAudioDevice(), new PageSpeakers()));
            services.AddSingleton(sp =>
            {
                var report = sp.GetRequiredService<ReportLine>();

                return new LineIn(
                    plugins,
                    sp.GetRequiredService<IAudioEngine>(),
                    () => sp.GetRequiredService<OutputSettingRepository>().Current,
                    new PageMicrophone(message => report.Say(message)));
            });
        });

        var view = provider.View();
        view.StartWhenShown();

        // Avalonia reads a dropped file through its storage script, which it only starts
        // loading on the first drop and does not wait for: loaded here, a drop cannot outrun it.
        view.Loaded += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(view) is { } top) await top.StorageProvider.TryGetWellKnownFolderAsync(WellKnownFolder.Documents);
        };

        page.MainView = view;
        PageExports.Provider = provider;

        base.OnFrameworkInitializationCompleted();
    }
}
