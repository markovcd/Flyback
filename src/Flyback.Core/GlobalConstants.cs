namespace Flyback.Core;

/// <summary>Constants every part of Flyback agrees on.</summary>
public static class GlobalConstants
{
    /// <summary>The program's name, which names its data folder.</summary>
    public const string ApplicationName = nameof(Flyback);
    /// <summary>The sound's sample rate, in hertz.</summary>
    internal const int SampleRate = 48_000;

    /// <summary>Where Flyback keeps its settings and plugins, under the user's application data.</summary>
    /// <remarks>Asked for unverified, since a folder that is not there yet is otherwise answered as nothing, and this as a path under wherever Flyback was started.</remarks>
    internal static string DataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        ApplicationName);
}
