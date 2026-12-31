using Avalonia.Threading;
using Xunit.Sdk;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

internal sealed class AvaloniaTestRunner : XunitTestRunnerBase<AvaloniaTestRunnerContext, IXunitTest>
{
    public static AvaloniaTestRunner Instance { get; } = new();

    private AvaloniaTestRunner()
    {
    }

    public async ValueTask<RunSummary> Run(
        IXunitTest test,
        IMessageBus messageBus,
        object?[] constructorArguments,
        ExplicitOption explicitOption,
        ExceptionAggregator aggregator,
        CancellationTokenSource cancellationTokenSource,
        ParallelMode parallelMode,
        ExecutionScheduler scheduler,
        IReadOnlyCollection<IBeforeAfterTestAttribute> beforeAfterAttributes,
        FixtureMappingManager fixtureMappings,
        HeadlessUnitTestSession session)
    {
        await using var ctxt = new AvaloniaTestRunnerContext(
            test,
            messageBus,
            explicitOption,
            aggregator,
            cancellationTokenSource,
            parallelMode,
            scheduler,
            beforeAfterAttributes,
            constructorArguments,
            fixtureMappings,
            session
        );
        await ctxt.InitializeAsync();

        return await session.Dispatch(
            async () =>
            {
                var dispatcher = Dispatcher.UIThread;
                DrawWhatIsWaiting(dispatcher);
                var summary = await Run(ctxt);
                dispatcher.RunJobs();
                return summary;
            },
            ctxt.CancellationTokenSource.Token);
    }

    /// <summary>
    /// Finishes the frame the test before left unfinished. The application is one for the whole
    /// assembly, and it sends no new frame while one is waiting, so a window opened then would
    /// have nothing on it for a click to hit.
    /// </summary>
    /// <remarks>A finished frame can ask for one more, so this goes round a few times.</remarks>
    private static void DrawWhatIsWaiting(Dispatcher dispatcher)
    {
        for (var round = 0; round < 3; round++)
        {
            dispatcher.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        dispatcher.RunJobs();
    }
}
