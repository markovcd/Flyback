using System.Reflection;
using Avalonia.Headless;

namespace Flyback.Ui.Testing.Headless;

/// <summary>
/// Starts the assembly's headless session before any test runs, so the UI thread
/// is the session's.
/// </summary>
/// <remarks>
/// <c>Dispatcher.UIThread</c> belongs to whichever thread touches it first. A plain
/// test that asks it <c>CheckAccess()</c> from a pool thread, ahead of the first
/// <c>[AvaloniaFact]</c>, gives it that thread, and the application then cannot be
/// built on the session's: the compositor refuses from "a different thread". An
/// assembly that runs UI tests beside plain ones names it:
/// <c>[assembly: AssemblyFixture(typeof(SessionFirst))]</c>.
/// <para>The session keeps the thread only while it keeps its application, so the
/// assembly also asks for one application throughout, and is refused without it:
/// <c>[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]</c>.
/// A new application per test, the default, gives the thread up between tests.</para>
/// </remarks>
public sealed class SessionFirst
{
    public SessionFirst()
    {
        var assembly = TestAssembly();

        if (assembly.GetCustomAttribute<AvaloniaTestIsolationAttribute>()?.IsolationLevel != AvaloniaTestIsolationLevel.PerAssembly)
            throw new InvalidOperationException(
                $"{assembly.GetName().Name} runs UI tests without AvaloniaTestIsolationLevel.PerAssembly, so a plain test can take the UI thread between two of them.");

        var session = HeadlessUnitTestSession.GetOrStartForAssembly(assembly);

        // The application is built on the first dispatch, not on the start.
        session.Dispatch(() => { }, CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>The assembly that names its application, which is the one being run.</summary>
    private static Assembly TestAssembly() =>
        new[] { Assembly.GetEntryAssembly() }
            .Concat(AppDomain.CurrentDomain.GetAssemblies())
            .OfType<Assembly>()
            .First(assembly => assembly.GetCustomAttribute<AvaloniaTestApplicationAttribute>() is not null);
}
