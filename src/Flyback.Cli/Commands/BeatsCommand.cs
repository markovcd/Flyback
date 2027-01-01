using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using Flyback.Cli.Common;
using Flyback.Core;
using Flyback.Engine.Graph;
using Flyback.Engine.Render;

namespace Flyback.Cli.Commands;

/// <summary>
/// Plays a sound file to the ear a Clock In follows and says every beat it hears: how a
/// script or an agent checks what a patch would keep time to, with no microphone.
/// </summary>
internal static class BeatsCommand
{
    /// <summary>The longest it listens, in seconds: a file can say it lasts years.</summary>
    private const double Longest = 3600d;

    public static Command Build(Option<bool> json)
    {
        var file = new Argument<FileInfo>("file") { Description = "The sound file to listen to, WAV or MP3." };

        var command = new Command(
            "beats",
            "Listen to a sound file as a Clock In set to 'line-in' would, and say when it finds the beat, "
            + "the tempo, and when each beat falls. Exits 1 when it hears none.")
        {
            file, json,
        };

        command.SetAction(result => Run(
            result.GetValue(file)!,
            result.GetValue(json),
            result.InvocationConfiguration.Output,
            result.InvocationConfiguration.Error));

        return command;
    }

    public static int Run(FileInfo file, bool json, TextWriter output, TextWriter error)
    {
        var library = new SampleLibrary();

        if (library.Find(file.FullName) is not { } clip)
        {
            error.WriteLine($"{GlobalConstants.ApplicationName}: {file.Name}: {library.Explain(file.FullName)}");
            return Exit.Failed;
        }

        var rate = GlobalConstants.SampleRate;
        var heard = new HeardBeat(rate);
        var sound = new RecordedLineIn(clip, rate);
        var frames = (long)(Math.Min(clip.Seconds, Longest) * rate);
        var beats = new List<(double At, float Bpm, double Certainty)>();
        var found = new List<double>();
        var last = 0d;

        for (long frame = 0; frame < frames; frame++)
        {
            sound.Next(out var left, out var right);
            heard.Hear(left, right);

            if (!heard.Running) continue;

            if (found.Count < heard.Starts)
            {
                found.Add(frame / (double)rate);
                last = Math.Floor(heard.Beat);
            }

            if (Math.Floor(heard.Beat) <= last) continue;

            last = Math.Floor(heard.Beat);
            beats.Add((frame / (double)rate, heard.Bpm, heard.Certainty));
        }

        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(
                new
                {
                    seconds = Math.Round(clip.Seconds, 3),
                    found = found.Count > 0 ? Math.Round(found[0], 3) : (double?)null,
                    bpm = found.Count > 0 ? Math.Round(heard.Bpm, 2) : (double?)null,
                    beats = beats.Select(beat => new
                    {
                        at = Math.Round(beat.At, 3),
                        bpm = Math.Round(beat.Bpm, 2),
                        certainty = Math.Round(beat.Certainty, 2),
                    }),
                },
                Writing.Json));
        }
        else if (found.Count == 0)
        {
            output.WriteLine("No beat heard.");
        }
        else
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Found the beat {found[0]:0.0}s in."));

            foreach (var (at, bpm, certainty) in beats)
                output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{at,8:0.000}s  {bpm,6:0.0} bpm  {certainty,4:0%} certain"));
        }

        return found.Count > 0 ? Exit.Ok : Exit.Problems;
    }
}
