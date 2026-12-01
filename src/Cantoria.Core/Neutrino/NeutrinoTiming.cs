using System.Text.RegularExpressions;

namespace Cantoria.Neutrino;

/// <summary>
/// A correction to NEUTRINO's timing prediction. Where a note starts on the very phoneme the last
/// one ended on (ん after ん, a held vowel), nothing is articulated at the join, and the model puts
/// the boundary where it likes: 0.4 s after the beat in a choir's held ん (the owner's report on
/// M24 of Harukaze-no-Mukou-e, 2026-11-09), so the pitch moves late. The score knows where that
/// note starts, so the boundary goes there. A boundary with a consonant keeps the model's place:
/// a singer starts a consonant before the beat.
/// </summary>
public static partial class NeutrinoTiming
{
    /// <summary>True when the score has a join <see cref="AlignRepeats"/> would move, so the
    /// engine must stop to have its timing corrected.</summary>
    public static bool HasRepeats(string fullLab)
    {
        var phones = Lines(fullLab).Select(Phoneme).ToList();
        return Enumerable.Range(1, Math.Max(0, phones.Count - 1)).Any(i => IsRepeat(phones[i - 1], phones[i]));
    }

    /// <summary><paramref name="timingLab"/> with every join between two like phonemes moved to
    /// where <paramref name="fullLab"/>'s score has it. Unchanged when the two do not line up, and
    /// a join that would leave a phoneme no length stays.</summary>
    public static string AlignRepeats(string fullLab, string timingLab)
    {
        var full = Lines(fullLab);
        var timing = Lines(timingLab).Select(l => l.Split(' ', 3)).ToList();
        if (full.Count != timing.Count || timing.Any(t => t.Length < 3)
            || !full.Select(Phoneme).SequenceEqual(timing.Select(t => t[2])))
        {
            return timingLab;
        }
        for (int i = 1; i < timing.Count; i++)
        {
            if (IsRepeat(timing[i - 1][2], timing[i][2])
                && long.TryParse(full[i].Split(' ', 2)[0], out long at)
                && long.TryParse(timing[i - 1][0], out long start)
                && long.TryParse(timing[i][1], out long end)
                && start < at && at < end)
            {
                timing[i - 1][1] = timing[i][0] = at.ToString();
            }
        }
        return string.Join("\n", timing.Select(t => string.Join(' ', t))) + "\n";
    }

    /// <summary>The phonemes that carry no consonant: the vowels (voiceless too), ん, っ, silence and breath.</summary>
    private static readonly HashSet<string> NotConsonants = ["a", "i", "u", "e", "o", "A", "I", "U", "E", "O", "N", "cl", "pau", "sil", "br"];

    /// <summary>How near a vowel's start must be to a crisp syllable's note to be its own, in seconds.</summary>
    private const double CrispReach = 0.15;

    /// <summary>
    /// <paramref name="timingLab"/> (times in 100 ns from the audio's start) with the consonant before each vowel
    /// that starts at one of <paramref name="crispStarts"/> (seconds on the same clock: a crisp syllable's note,
    /// <see cref="Expressions.Crisp"/>) lengthened by <see cref="PitchEdit.CrispStretch"/>, and at least
    /// <see cref="PitchEdit.CrispAtLeast"/>, into the phoneme before it, which keeps 20 ms. The vowel stays where
    /// the model put it, on the beat. A syllable that begins with a vowel has nothing to lengthen.
    /// </summary>
    public static string Crisp(string timingLab, IEnumerable<double> crispStarts)
    {
        var timing = Lines(timingLab).Select(l => l.Split(' ', 3)).ToList();
        if (timing.Any(t => t.Length < 3 || !long.TryParse(t[0], out _) || !long.TryParse(t[1], out _)))
        {
            return timingLab;
        }
        bool changed = false;
        foreach (double start in crispStarts)
        {
            long at = (long)Math.Round(start * 1e7);
            int vowel = -1;
            long nearest = (long)(CrispReach * 1e7);
            for (int i = 2; i < timing.Count; i++)
            {
                long distance = Math.Abs(long.Parse(timing[i][0]) - at);
                if (distance <= nearest && NotConsonants.Contains(timing[i][2]) && !NotConsonants.Contains(timing[i - 1][2]))
                {
                    (vowel, nearest) = (i, distance);
                }
            }
            if (vowel < 0)
            {
                continue;
            }
            var consonant = timing[vowel - 1];
            var before = timing[vowel - 2];
            long cStart = long.Parse(consonant[0]), cEnd = long.Parse(consonant[1]), bStart = long.Parse(before[0]);
            long want = Math.Max((long)Math.Round((cEnd - cStart) * (PitchEdit.CrispStretch - 1)), (long)(PitchEdit.CrispAtLeast * 1e7));
            long give = Math.Min(want, cStart - bStart - 200_000);
            if (give > 0)
            {
                consonant[0] = before[1] = (cStart - give).ToString();
                changed = true;
            }
        }
        return changed ? string.Join("\n", timing.Select(t => string.Join(' ', t))) + "\n" : timingLab;
    }

    private static bool IsRepeat(string before, string after) => before == after && after is not ("pau" or "sil" or "br");

    private static List<string> Lines(string lab)
        => [.. lab.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0)];

    private static string Phoneme(string fullLine)
    {
        var m = PhonemeOfContext().Match(fullLine);
        return m.Success ? m.Groups[1].Value : "";
    }

    [GeneratedRegex(@"-([^+\s]+)\+")]
    private static partial Regex PhonemeOfContext();
}
