using Avalonia;
using Avalonia.Headless;
using Shouldly;
using Xunit;

namespace Flyback.Ui.Tests;

/// <summary>The UI thread is the headless session's for the whole run, not only while a UI test is on it.</summary>
public sealed class OneApplicationTests
{
    [Fact]
    public async Task Two_UI_tests_run_in_the_same_application()
    {
        var session = HeadlessUnitTestSession.GetOrStartForAssembly(typeof(OneApplicationTests).Assembly);
        var first = await session.Dispatch(() => Application.Current, TestContext.Current.CancellationToken);
        var second = await session.Dispatch(() => Application.Current, TestContext.Current.CancellationToken);

        first.ShouldNotBeNull();
        second.ShouldBeSameAs(first);
    }
}
