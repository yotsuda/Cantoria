// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using Cantoria.DiffSinger;

namespace Cantoria.Utau;

/// <summary>
/// Korean Hangul to an UTAU voicebank's recordings, for a Korean CVVC bank in romanised aliases as
/// OpenUtau's "CVC KOR" phonemizer reads them (Hitsune Kumi Korean, issue #4). The notes' Hangul is first
/// read as sung, as the DiffSinger voices read it (<see cref="KoreanPhonemizer.Carry"/>: 밥이 바비, 국물
/// 궁물). Then each syllable is its consonant and vowel on one recording (<c>ga</c>; <c>- ga</c> after
/// silence; from the vowel before, <c>a i</c>, where it begins with none), the bank's bridge from the vowel
/// before into its consonant laid before its beat (<c>a g</c>), and its final consonant, said as at a word's
/// end (ㄱ ㄴ ㄷ ㄹ ㅁ ㅂ ㅇ), at the end of its note: from its vowel into it (<c>a k</c>) where the phrase goes
/// on, the bank's ending on it (<c>ak</c>) where the phrase ends. A phrase ending on a vowel dies into
/// silence on <c>a R</c> (else <c>a-</c>, <c>a -</c>) where there is a rest to die into.
/// </summary>
public static class UtauKoreanPhonemizer
{
    private const char First = '가', Last = '힣';

    // The 19 first consonants as the aliases write them (ㅇ: none).
    private static readonly string[] Firsts =
        ["g", "gg", "n", "d", "dd", "r", "m", "b", "bb", "s", "ss", "", "j", "jj", "ch", "k", "t", "p", "h"];

    // The 21 vowels as the aliases write them. ㅚ and ㅞ are said as ㅙ is, and a bank without "gwe" has "gwae".
    private static readonly string[] VowelNames =
        ["a", "ae", "ya", "yae", "eo", "e", "yeo", "ye", "o", "wa", "wae", "we", "yo", "u", "weo", "we", "wi", "yu", "eu", "eui", "i"];

    // The 27 finals as said at a word's end (null: none): ㄱ k, ㄴ n, ㄷ t, ㄹ l, ㅁ m, ㅂ p, ㅇ ng.
    private static readonly string?[] Finals =
        [null, "k", "k", "k", "n", "n", "n", "t", "l", "k", "m", "p", "l", "l", "p", "l", "m", "p", "p", "t", "t", "ng", "t", "t", "k", "t", "p", "t"];

    /// <summary>The aliases that say a voicebank sings Korean this way: the vowels ㅓ and ㅡ from silence.</summary>
    public static readonly string[] Markers = ["- eo", "- eu"];

    /// <summary>The most a syllable's final consonant takes of its note, and the share of the note at most.</summary>
    public const double FinalSeconds = 0.12, FinalShare = 0.4;

    /// <summary>One syllable: what begins it, its vowel, its final (as said), and when it sounds.</summary>
    private sealed record Syllable(string Onset, string Vowel, string? Final, double Start, double End, int Note, int Midi);

    /// <summary>The recordings the score sings, in time order.</summary>
    /// <exception cref="SingerException">A syllable that is not Hangul, or one the voicebank has no recording for
    /// (<see cref="SaidKind.NoSound"/>, with its note and the aliases tried).</exception>
    public static List<UtauSegment> Segments(SungScore score, UtauVoicebank bank, string voice)
    {
        var notes = score.Notes;
        var texts = notes.Select((n, i) => (Text: n.Melisma ? "" : n.Lyric ?? "",
            SungOn: NextSung(notes, i) is { } next && KoreanPhonemizer.SungOn(notes[next - 1], notes[next]))).ToList();
        var sung = KoreanPhonemizer.Carry(texts, _ => true);

        var phrases = new List<List<Syllable>>();
        double end = double.NegativeInfinity;
        bool breath = false;
        for (int i = 0; i < notes.Count; i++)
        {
            var n = notes[i];
            bool joined = n.Start - end < UtauPhonemizer.Touching && !breath;
            breath = n.Breath || n.Inhale;
            end = n.End;
            var phrase = joined && phrases.Count > 0 ? phrases[^1] : null;
            if (n.Melisma)
            {
                if (phrase is { Count: > 0 })
                {
                    phrase[^1] = phrase[^1] with { End = n.End };
                }
                continue;
            }
            var hangul = sung[i].Where(c => c is >= First and <= Last).ToList();
            if (hangul.Count == 0)
            {
                throw new SingerException(Said.Of(SaidKind.NoSound,
                    $"{voice} has no sound for \"{n.Lyric}\" (note {i} at {n.Start:0.###} s): a Korean voicebank sings Hangul", [i]));
            }
            if (phrase is null)
            {
                phrases.Add(phrase = []);
            }
            double share = n.Duration / hangul.Count;
            for (int k = 0; k < hangul.Count; k++)
            {
                int x = hangul[k] - First;
                phrase.Add(new Syllable(Firsts[x / 28 / 21], VowelNames[x / 28 % 21], Finals[x % 28],
                    n.Start + k * share, n.Start + (k + 1) * share, i, (int)Math.Round(n.Pitch)));
            }
        }

        var segments = new List<UtauSegment>();
        for (int p = 0; p < phrases.Count; p++)
        {
            double after = p + 1 < phrases.Count ? phrases[p + 1][0].Start - phrases[p][^1].End : double.PositiveInfinity;
            Phrase(segments, phrases[p], bank, voice, score, after);
        }
        return segments;
    }

    /// <summary>The next note after <paramref name="i"/> that is not a melisma, or null.</summary>
    private static int? NextSung(IReadOnlyList<SungNote> notes, int i)
    {
        for (int j = i + 1; j < notes.Count; j++)
        {
            if (!notes[j].Melisma)
            {
                return j;
            }
        }
        return null;
    }

    private static void Phrase(List<UtauSegment> segments, List<Syllable> syllables, UtauVoicebank bank, string voice, SungScore score, double after)
    {
        Syllable? before = null;
        for (int k = 0; k < syllables.Count; k++)
        {
            var s = syllables[k];
            bool last = k == syllables.Count - 1;
            // What the syllable's own recording begins from: silence, the vowel before, or the final before.
            var tried = new List<string>();
            Oto? Try(string alias)
            {
                tried.Add(alias);
                return bank.Find(alias, s.Midi);
            }
            Oto? cv = null;
            foreach (var vowel in Spellings(s.Onset, s.Vowel))
            {
                string alias = s.Onset + vowel;
                cv = before is null ? Try("- " + alias) ?? Try(alias)
                    : s.Onset.Length == 0 && before.Final is { } f ? Try(f + " " + alias) ?? Try(f + " " + alias + "2") ?? Try(alias)
                    : s.Onset.Length == 0 ? Tails(before.Vowel).Select(v => Try(v + " " + alias)).FirstOrDefault(o => o is not null) ?? Try(alias)
                    : Try(alias);
                if (cv is not null)
                {
                    break;
                }
            }
            if (cv is null)
            {
                var n = score.Notes[s.Note];
                throw new SingerException(Said.Of(SaidKind.NoSound,
                    $"{voice} has no sound for \"{n.Lyric}\" (note {s.Note} at {n.Start:0.###} s): its voicebank has none of the aliases {string.Join(", ", tried.Select(a => $"\"{a}\""))}",
                    [s.Note], ("aliases", tried.ToArray())));
            }
            // The bridge from the vowel before into this consonant (a g), at the end of the sound before.
            if (before is { Final: null } && s.Onset.Length > 0 && segments.Count > 0
                && Tails(before.Vowel).Select(v => bank.Find(v + " " + s.Onset, before.Midi)).FirstOrDefault(o => o is not null) is { } bridge)
            {
                var sound = segments[^1];
                double length = Math.Min(Math.Min(UtauPhonemizer.BridgeSeconds, (s.Start - sound.Start) / 2), Math.Max(0.03, cv.Preutter / 1000));
                segments[^1] = sound with { End = s.Start - length };
                segments.Add(new UtauSegment(bridge, s.Start - length, s.Start, sound.Note, Bridge: true, FromVowel: true));
            }
            segments.Add(new UtauSegment(cv, s.Start, s.End, s.Note));
            // Its final, at the end of its note: into the next syllable, or ending the phrase.
            if (s.Final is { } final)
            {
                var vc = Tails(s.Vowel).Select(v => (last ? bank.Find(v + final, s.Midi) : null) ?? bank.Find(v + " " + final, s.Midi)).FirstOrDefault(o => o is not null);
                if (vc is not null)
                {
                    double length = Math.Min(FinalSeconds, FinalShare * (s.End - s.Start));
                    double to = last ? s.End + Math.Min(UtauEnglishPhonemizer.ReleaseSeconds / 2, Math.Max(0, after - UtauPhonemizer.EndingRoom / 4)) : s.End;
                    segments[^1] = segments[^1] with { End = s.End - length };
                    segments.Add(new UtauSegment(vc, s.End - length, to, s.Note, Bridge: !last, FromVowel: true));
                }
            }
            else if (last && after >= UtauPhonemizer.EndingRoom
                && Tails(s.Vowel).SelectMany(v => new[] { v + " R", v + "-", v + " -" }).Select(a => bank.Find(a, s.Midi)).FirstOrDefault(o => o is not null) is { } ending)
            {
                segments.Add(new UtauSegment(ending, s.End, s.End + Math.Min(UtauPhonemizer.EndingSeconds, after - UtauPhonemizer.EndingRoom / 4), s.Note));
            }
            before = s;
        }
    }

    /// <summary>The vowel as the aliases may write it after <paramref name="onset"/>: as it is; ㅚ ㅞ as ㅙ; ㅢ after
    /// a consonant as ㅣ (희 히), as the standard pronunciation says.</summary>
    private static IEnumerable<string> Spellings(string onset, string vowel)
    {
        yield return vowel;
        if (vowel == "we")
        {
            yield return "wae";
        }
        if (vowel == "eui" && onset.Length > 0)
        {
            yield return "i";
        }
    }

    /// <summary>The vowel a syllable ends on as a VC alias begins (<c>a k</c>): its own, then without its glide
    /// (ㅑ a, ㅝ eo, ㅢ i).</summary>
    private static IEnumerable<string> Tails(string vowel)
    {
        yield return vowel;
        if (vowel is ['w' or 'y', _, ..])
        {
            yield return vowel[1..];
        }
        if (vowel == "eui")
        {
            yield return "i";
        }
    }
}
