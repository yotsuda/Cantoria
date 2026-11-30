// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria;

/// <summary>
/// The dynamics a score writes (<see cref="SungNote.Level"/>, <see cref="SungNote.LevelEnd"/>) as the
/// voice itself, not only its loudness: a singer at forte presses the voice and it brightens, at piano
/// it loosens and lets breath in. An engine whose synthesis takes such inputs (<see cref="ISingDynamics"/>)
/// moves them by <see cref="Frames"/>; the loudness is still scaled afterwards (<see cref="SungLevels"/>).
/// A trial (2026-11-30), its amounts to be set by ear with the expressions' (Expressions.cs), which
/// move the same inputs.
/// </summary>
public static class Dynamics
{
    /// <summary>
    /// mf, in dB of <see cref="SungNote.Level"/>: the voice as it is. Lily# sends a level as a factor
    /// (velocity / 90)², and its mf is velocity 86. A note with no level (null) is mf too: the voice
    /// as it is, where SungLevels plays it at 1.
    /// </summary>
    public static readonly double MfDb = LilySharpDb(86);

    /// <summary>ff, in dB from mf (Lily#'s velocity 102, 2.96 dB): a forte of 1.</summary>
    public static readonly double FfDb = LilySharpDb(102) - MfDb;

    /// <summary>pp, in dB from mf (Lily#'s velocity 62, −5.68 dB): a piano of 1.</summary>
    public static readonly double PpDb = LilySharpDb(62) - MfDb;

    /// <summary>The level Lily# sends for a dynamic of this velocity, in dB.</summary>
    private static double LilySharpDb(int velocity) => 40 * Math.Log10(velocity / 90.0);

    /// <summary>A dynamic nearer mf than this is mf: a level rounded on its way (Lily# writes four places) leaves the voice as it is.</summary>
    private const double AtMf = 0.01;

    /// <summary>The most either way: fff is about 1.3, ppp about 1.5.</summary>
    public const double Most = 1.5;

    /// <summary>The window a change of dynamic is eased over, in seconds: a voice does not change at once.</summary>
    public const double EaseSeconds = 0.12;

    /// <summary>
    /// The dynamic a frame, for the notes of a phrase (frame i at <paramref name="startMs"/> + i ×
    /// <paramref name="frameMs"/>): positive toward forte (1 at ff), negative toward piano (−1 at pp),
    /// 0 at mf; each note's level, across it from <see cref="SungNote.Level"/> to <see cref="SungNote.LevelEnd"/>,
    /// held through the rest after it (and the first note's before it), eased over
    /// <see cref="EaseSeconds"/>. Null when no note writes a level.
    /// </summary>
    public static float[]? Frames(IReadOnlyList<SungNote> notes, int frames, double frameMs, double startMs)
    {
        if (notes.All(n => n.Level is null && n.LevelEnd is null))
        {
            return null;
        }
        var values = new float[frames];
        int next = 0;
        double held = Of(notes[0].Level);
        for (int i = 0; i < frames; i++)
        {
            double t = (startMs + i * frameMs) / 1000;
            while (next < notes.Count && notes[next].End <= t)
            {
                held = Of(notes[next].LevelEnd ?? notes[next].Level);
                next++;
            }
            if (next < notes.Count && notes[next].Start <= t)
            {
                var n = notes[next];
                double from = Of(n.Level), to = Of(n.LevelEnd ?? n.Level);
                values[i] = (float)(from + ((to - from) * (t - n.Start) / n.Duration));
            }
            else
            {
                values[i] = (float)held;
            }
        }
        return Eased(values, (int)Math.Round(EaseSeconds * 1000 / frameMs));
    }

    /// <summary>A level (a factor on the audio) as a dynamic: 1 at ff, −1 at pp, 0 at mf and for none.</summary>
    public static double Of(double? level)
    {
        if (level is not { } factor)
        {
            return 0;
        }
        double db = 20 * Math.Log10(Math.Max(factor, 1e-4)) - MfDb;
        double dynamic = Math.Clamp(db >= 0 ? db / FfDb : db / -PpDb, -Most, Most);
        return Math.Abs(dynamic) < AtMf ? 0 : dynamic;
    }

    /// <summary>How much forte a frame's dynamic is (0 at mf and below).</summary>
    public static float Loud(float dynamic) => Math.Max(0, dynamic);

    /// <summary>How much piano a frame's dynamic is (0 at mf and above).</summary>
    public static float Soft(float dynamic) => Math.Max(0, -dynamic);

    /// <summary>What tells a phrase whose notes write levels from the same notes with others (a phrase
    /// cache's key); empty when none writes one.</summary>
    public static string KeyOf(IEnumerable<SungNote> notes)
    {
        var written = notes.Select(n => n.Level is null && n.LevelEnd is null ? "" : $"{n.Level:0.####}>{n.LevelEnd:0.####}").ToList();
        return written.All(w => w.Length == 0) ? "" : "|dyn " + string.Join(',', written);
    }

    /// <summary>A moving average over <paramref name="window"/> values, centred.</summary>
    private static float[] Eased(float[] values, int window)
    {
        if (window < 2)
        {
            return values;
        }
        var eased = new float[values.Length];
        double sum = 0;
        int inWindow = 0, half = window / 2;
        for (int i = 0, head = 0, tail = 0; i < values.Length; i++)
        {
            for (; head < values.Length && head <= i + half; head++, inWindow++)
            {
                sum += values[head];
            }
            for (; tail < i - half; tail++, inWindow--)
            {
                sum -= values[tail];
            }
            eased[i] = (float)(sum / inWindow);
        }
        return eased;
    }
}

/// <summary>
/// A singer whose voice itself follows the dynamics (<see cref="Dynamics"/>), not only its loudness:
/// a phrase cache in front of it keys a phrase by its levels too.
/// </summary>
public interface ISingDynamics
{
}
