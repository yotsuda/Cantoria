// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria;

/// <summary>
/// The expressions written on lyrics (<see cref="SungNote.Expressions"/>; docs/expressions-2026-11-29.md):
/// words of singing whose meaning is one whatever the engine, each engine making them its own way
/// and saying which it cannot. A trial (2026-11-29), its amounts to be set by ear.
/// <para>
/// A word stands on a syllable's note (the note with the lyric) and covers that syllable: the note
/// and the melisma notes after it. The caller has already settled what covers what (Lily#: a word
/// on a syllable, or on a verse for each of its syllables); nothing is carried on here.
/// </para>
/// </summary>
public static class Expressions
{
    /// <summary>Breath in the voice.</summary>
    public const string Breathy = "breathy";
    /// <summary>A whisper: breath and no tone.</summary>
    public const string Whisper = "whisper";
    /// <summary>A pressed, strained voice.</summary>
    public const string Tense = "tense";
    /// <summary>A loose, soft voice.</summary>
    public const string Relaxed = "relaxed";
    /// <summary>A darker colour (a longer vocal tract).</summary>
    public const string Dark = "dark";
    /// <summary>A brighter colour (a shorter vocal tract).</summary>
    public const string Bright = "bright";
    /// <summary>The syllable's end fades into breath.</summary>
    public const string BreathOut = "breathOut";
    /// <summary>The syllable's consonant clear and longer.</summary>
    public const string Crisp = "crisp";
    /// <summary>A quick turn of the pitch inside the syllable's first note (こぶし).</summary>
    public const string Kobushi = "kobushi";

    /// <summary>Every word, in the order the docs list them.</summary>
    public static readonly IReadOnlyList<string> All = [Breathy, Whisper, Tense, Relaxed, Dark, Bright, BreathOut, Crisp, Kobushi];

    /// <summary>The kind a word of the voice is of (two of one kind on a syllable cannot both be
    /// sung); null for a word sung once on its syllable.</summary>
    public static string? KindOf(string word) => word switch
    {
        Breathy or Whisper => "breath",
        Tense or Relaxed => "tension",
        Dark or Bright => "colour",
        _ => null,
    };

    /// <summary>How long a word of the voice takes to come and go, in seconds.</summary>
    public const double Ramp = 0.05;

    /// <summary>How far before its note a syllable's consonant is sung, in seconds: a word of the
    /// voice starts there.</summary>
    public const double Lead = 0.08;

    /// <summary>Between two syllables with the same word of the voice and no more than this rest
    /// between them, in seconds, the word stays (it does not go and come back).</summary>
    public const double Held = 0.35;

    /// <summary>
    /// The score as an engine that sings expressions is to read it: each syllable's words checked
    /// and laid on its melisma notes too, a <see cref="Kobushi"/> made a bend on the syllable's
    /// first note (and taken out of the words). A word that is none of <see cref="All"/>, two words
    /// of one kind on a syllable (the last written is sung), and a kobushi where a bend is written
    /// or the note is too short for one are told (<see cref="SingReport.Say"/>) and left out.
    /// The same score when no note writes a word.
    /// </summary>
    public static SungScore Resolve(SungScore score, string voice)
    {
        var notes = score.Notes;
        if (!notes.Any(n => n.Expressions is { Count: > 0 }))
        {
            return score;
        }
        var resolved = notes.ToList();
        IReadOnlyList<string>? words = null;
        // What is to be said, each with the notes it is about (a word unknown, two words of one kind).
        var unknown = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var conflicts = new Dictionary<(string Before, string Sung), List<int>>();
        for (int i = 0; i < notes.Count; i++)
        {
            var n = notes[i];
            if (!n.Melisma)
            {
                words = Checked(n.Expressions, i, unknown, conflicts);
            }
            var bend = n.Bend;
            if (!n.Melisma && words is { } w && w.Contains(Kobushi))
            {
                if (bend is { Count: > 0 })
                {
                    SingReport.Say(Said.Of(SaidKind.KobushiLeftOut, $"{voice}: a kobushi on \"{n.Lyric}\" where a bend is written is left out (the bend is sung)", [i], ("reason", "bend")));
                }
                else if (KobushiOf(n.Duration) is { } turn)
                {
                    bend = turn;
                }
                else
                {
                    SingReport.Say(Said.Of(SaidKind.KobushiLeftOut, $"{voice}: a kobushi needs a note of {MinKobushiSeconds:0.##} s or more (\"{n.Lyric}\" is {n.Duration:0.##} s); it is left out", [i], ("reason", "short")));
                }
            }
            var laid = words?.Where(x => x != Kobushi).ToList();
            resolved[i] = n with { Expressions = laid is { Count: > 0 } ? laid : null, Bend = bend };
        }
        foreach (var (word, at) in unknown)
        {
            SingReport.Say(Said.Of(SaidKind.UnknownExpression, $"{voice}: \"{word}\" is no expression Cantoria knows ({string.Join(", ", All)}); it is left out", at, ("word", word)));
        }
        foreach (var ((before, sung), at) in conflicts)
        {
            SingReport.Say(Said.Of(SaidKind.ExpressionConflict, $"{voice}: \"{before}\" and \"{sung}\" are of one kind and cannot both be sung on a syllable; \"{sung}\" is", at, ("words", new[] { before, sung })));
        }
        return score with { Notes = resolved };
    }

    private static List<string>? Checked(IReadOnlyList<string>? written, int note, Dictionary<string, List<int>> unknown, Dictionary<(string, string), List<int>> conflicts)
    {
        if (written is not { Count: > 0 })
        {
            return null;
        }
        var words = new List<string>();
        foreach (string word in written)
        {
            string? known = All.FirstOrDefault(w => string.Equals(w, word, StringComparison.OrdinalIgnoreCase));
            if (known is null)
            {
                (unknown.TryGetValue(word, out var at) ? at : unknown[word] = []).Add(note);
                continue;
            }
            if (KindOf(known) is { } kind && words.FirstOrDefault(w => KindOf(w) == kind) is { } before)
            {
                (conflicts.TryGetValue((before, known), out var at) ? at : conflicts[(before, known)] = []).Add(note);
                words.Remove(before);
            }
            if (!words.Contains(known))
            {
                words.Add(known);
            }
        }
        return words;
    }

    /// <summary>The shortest note a kobushi is turned in, in seconds.</summary>
    public const double MinKobushiSeconds = 0.3;

    /// <summary>A kobushi as a bend on a note of <paramref name="duration"/> seconds: a quick turn up and
    /// back, a little under, and back on the note, a little before the middle; null where it is too short.</summary>
    public static IReadOnlyList<(double At, double Cents)>? KobushiOf(double duration)
    {
        if (duration < MinKobushiSeconds)
        {
            return null;
        }
        double t = Math.Min(duration * 0.4, duration - 0.22);
        return [(t, 0), (t + 0.06, 120), (t + 0.13, -40), (t + 0.2, 0)];
    }

    /// <summary>
    /// How much a word is sung a frame, 0 to 1, for the notes of a phrase (their times on the
    /// clock the frames are counted on: frame i at <paramref name="startMs"/> + i ×
    /// <paramref name="frameMs"/>); null when no note carries the word. Read from notes that went
    /// through <see cref="Resolve"/>.
    /// <list type="bullet">
    /// <item>A word of the voice: from <see cref="Lead"/> before its syllable to the syllable's end,
    /// coming and going over <see cref="Ramp"/>, held across a short rest to a syllable with it too.</item>
    /// <item><see cref="BreathOut"/>: rising over the syllable's tail (a third of a second, no more
    /// than half the syllable) to 1 at its end, and held through its release.</item>
    /// <item><see cref="Crisp"/>: 1 around the syllable's start, where its consonant is.</item>
    /// </list>
    /// </summary>
    public static float[]? Frames(IReadOnlyList<SungNote> notes, string word, int frames, double frameMs, double startMs)
    {
        var spans = Syllables(notes).Where(s => s.Words.Contains(word)).ToList();
        if (spans.Count == 0)
        {
            return null;
        }
        var values = new float[frames];
        double Seconds(int i) => (startMs + i * frameMs) / 1000;
        if (word == BreathOut)
        {
            foreach (var s in spans)
            {
                double tail = Math.Min(1.0 / 3, (s.End - s.Start) / 2), from = s.End - tail, to = s.End + 0.15;
                for (int i = 0; i < frames; i++)
                {
                    double t = Seconds(i);
                    if (t > from && t < to)
                    {
                        values[i] = Math.Max(values[i], (float)Math.Pow(Math.Min(1, (t - from) / tail), 1.5));
                    }
                }
            }
            return values;
        }
        if (word == Crisp)
        {
            foreach (var s in spans)
            {
                Trapezoid(values, Seconds, s.Start - 0.15, s.Start + 0.05, 0.03);
            }
            return values;
        }
        // A word of the voice: spans that follow one another closely are one.
        var joined = new List<(double Start, double End)>();
        foreach (var s in spans)
        {
            if (joined.Count > 0 && s.Start - joined[^1].End <= Held)
            {
                joined[^1] = (joined[^1].Start, s.End);
            }
            else
            {
                joined.Add((s.Start, s.End));
            }
        }
        foreach (var (start, end) in joined)
        {
            Trapezoid(values, Seconds, start - Lead, end, Ramp);
        }
        return values;
    }

    private static void Trapezoid(float[] values, Func<int, double> seconds, double from, double to, double ramp)
    {
        for (int i = 0; i < values.Length; i++)
        {
            double t = seconds(i);
            double v = Math.Min(Math.Clamp((t - (from - ramp / 2)) / ramp, 0, 1), Math.Clamp(((to + ramp / 2) - t) / ramp, 0, 1));
            if (v > values[i])
            {
                values[i] = (float)v;
            }
        }
    }

    /// <summary>The syllables of notes: where each starts and ends (seconds) and its words.</summary>
    public static List<(double Start, double End, IReadOnlyList<string> Words)> Syllables(IReadOnlyList<SungNote> notes)
    {
        var syllables = new List<(double Start, double End, IReadOnlyList<string> Words)>();
        foreach (var n in notes)
        {
            if (n.Melisma && syllables.Count > 0)
            {
                syllables[^1] = (syllables[^1].Start, n.End, syllables[^1].Words);
            }
            else
            {
                syllables.Add((n.Start, n.End, n.Expressions ?? []));
            }
        }
        return syllables;
    }

    /// <summary>The words the notes write, each once, in <see cref="All"/>'s order (a kobushi included).</summary>
    public static List<string> Written(IEnumerable<SungNote> notes)
    {
        var written = notes.SelectMany(n => n.Expressions ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return All.Where(written.Contains).ToList();
    }

    /// <summary>
    /// Tells, once a word, what the notes write that the voice does not sing (<paramref name="sung"/>):
    /// those syllables are sung without it. For an engine to call with the score it was given.
    /// </summary>
    public static void TellUnsung(IReadOnlyList<SungNote> notes, IReadOnlyCollection<string> sung, string voice)
    {
        foreach (string word in Written(notes).Where(w => !sung.Contains(w)))
        {
            var at = Enumerable.Range(0, notes.Count).Where(i => notes[i].Expressions?.Contains(word, StringComparer.OrdinalIgnoreCase) == true);
            SingReport.Say(Said.Of(SaidKind.UnsungExpression,
                $"{voice} does not sing the expression \"{word}\" (it sings {(sung.Count == 0 ? "none" : string.Join(", ", sung))}); those syllables are sung without it",
                at, ("word", word), ("sung", sung.ToArray())));
        }
    }

    /// <summary>What tells a phrase whose notes write these words from the same notes without (a
    /// phrase cache's key); empty when none does.</summary>
    public static string KeyOf(IEnumerable<SungNote> notes)
    {
        var written = notes.Select(n => n.Expressions is { Count: > 0 } e ? string.Join(';', e) : "").ToList();
        return written.All(w => w.Length == 0) ? "" : "|expr " + string.Join(',', written);
    }
}

/// <summary>A singer that sings expressions written on lyrics (<see cref="SungNote.Expressions"/>): which.</summary>
public interface ISingExpressions
{
    /// <summary>The words of <see cref="Expressions.All"/> this voice sings.</summary>
    IReadOnlyList<string> SungExpressions { get; }
}
