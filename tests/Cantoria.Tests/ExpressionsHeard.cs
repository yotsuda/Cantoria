// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using Xunit;
using Xunit.Abstractions;

namespace Cantoria.Tests;

/// <summary>
/// What an engine that sings expressions through its pitch (VOICEVOX, NEUTRINO, Sinsy; <see cref="PitchEdit"/>) is
/// heard to do, measured on its sound: a plain syllable, a whisper, a kobushi, and a vibrato that ends in breath.
/// </summary>
public static class ExpressionsHeard
{
    /// <summary>あ plain, か whispered, さ with a kobushi, な with a vibrato (100 cents: NEUTRINO's and VOICEVOX's
    /// voices waver some 0.4 to 0.6 semitones of their own) that ends in breath; E4, from 0.5 s, a rest between each.</summary>
    public static SungScore Score() => new([
        new SungNote(0.5, 0.8, 64, "あ"),
        new SungNote(1.5, 0.8, 64, "か", Expressions: [Expressions.Whisper]),
        new SungNote(2.5, 1.0, 64, "さ", Expressions: [Expressions.Kobushi]),
        new SungNote(3.7, 1.4, 64, "な", Vibrato: 100, Expressions: [Expressions.BreathOut]),
    ]);

    /// <summary>The spread of the pitch over a stretch, in semitones (of the voiced windows within 3 semitones of
    /// their median, as an octave mistaken is not, the 90th percentile less the 10th), and the share of it voiced:
    /// of its windows, those with a pitch no higher than 500 Hz (the note is E4, 330 Hz) that repeats by 0.8 or more:
    /// breath shaped by a voice correlates too (<see cref="PitchCheck.Track"/>).</summary>
    private static (double Spread, double Voiced) Of(SungAudio audio, double from, double to)
    {
        var track = PitchCheck.Track(audio, from, to, maxHz: 500, minCorrelation: 0.8);
        var voiced = track.Where(p => p is not null).Select(p => p!.Value).Order().ToList();
        double share = track.Count == 0 ? 0 : (double)voiced.Count / track.Count;
        if (voiced.Count < 3)
        {
            return (0, share);
        }
        double median = voiced[voiced.Count / 2];
        var near = voiced.Where(p => Math.Abs(p - median) <= 3).ToList();
        return (near[(int)(near.Count * 0.9)] - near[(int)(near.Count * 0.1)], share);
    }

    /// <summary>Checks <paramref name="audio"/>, sung from <see cref="Score"/>.</summary>
    /// <paramref name="sung"/>: the expressions the engine says it sings; a whisper it does not is not asked of it.
    public static void Check(SungAudio audio, IReadOnlyList<string> sung, ITestOutputHelper? output = null, string name = "sung")
    {
        // To listen: CANTORIA_KEEP_SUNG names a folder the sound is written into.
        if (Environment.GetEnvironmentVariable("CANTORIA_KEEP_SUNG") is { Length: > 0 } keep)
        {
            File.WriteAllBytes(Path.Combine(keep, $"expressions-{name}.wav"), Cantoria.Audio.Wav.Write(audio));
        }
        var plain = Of(audio, 0.65, 1.2);
        var whisper = Of(audio, 1.65, 2.2);
        var kobushi = Of(audio, 2.75, 3.35);
        var vibrato = Of(audio, 4.3, 4.75);     // (grown in by 4.45 s; the breathOut begins at 4.77 s)
        var tail = Of(audio, 5.0, 5.2);     // (unvoiced once the breathOut has risen to 0.6: its last tenth of a second)
        double loud = PitchCheck.Db(audio, 4.1, 4.5), faded = PitchCheck.Db(audio, 4.95, 5.15);
        double whisperDb = PitchCheck.Db(audio, 1.65, 2.2) - PitchCheck.Db(audio, 0.65, 1.2);
        output?.WriteLine($"plain spread {plain.Spread:0.00} voiced {plain.Voiced:0%}; whisper voiced {whisper.Voiced:0%}, {whisperDb:0.0} dB; kobushi spread {kobushi.Spread:0.00}; "
            + $"vibrato spread {vibrato.Spread:0.00}; breathOut's end voiced {tail.Voiced:0%}, {faded - loud:0.0} dB");
        Assert.True(plain.Voiced >= 0.8, $"the plain syllable is voiced {plain.Voiced:0%}");
        if (sung.Contains(Expressions.Whisper))
        {
            Assert.True(whisper.Voiced <= 0.3, $"the whisper is voiced {whisper.Voiced:0%}");
        }
        // (The kobushi's turn, +120 then −40 cents, is a fifth of the stretch measured.)
        Assert.True(kobushi.Spread >= plain.Spread + 0.35, $"the kobushi turns {kobushi.Spread:0.00} semitones, the plain syllable {plain.Spread:0.00}");
        // (NEUTRINO's own wavering adds to the written swing or takes from it: 0.83 to 1.31 semitones were measured.)
        Assert.True(vibrato.Spread >= Math.Max(0.8, plain.Spread + 0.3), $"the vibrato swings {vibrato.Spread:0.00} semitones, the plain syllable {plain.Spread:0.00}");
        if (sung.Contains(Expressions.Whisper))
        {
            // (Where an unvoiced frame is breath, a breathOut's end is breath too; elsewhere it only fades.)
            Assert.True(tail.Voiced <= 0.5, $"the breathOut's end is voiced {tail.Voiced:0%}");
        }
        Assert.True(faded <= loud - 3, $"the breathOut's end is {faded - loud:0.0} dB against the note");
    }
}
