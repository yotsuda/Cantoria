// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using Cantoria.DiffSinger;

namespace Cantoria.Utau;

/// <summary>
/// Mandarin to an UTAU voicebank's recordings, for a Chinese CVVC bank of the "JOAN &amp; OSCAR" list (Hitsune
/// Kumi Chinese, issue #4). The notes' Han characters are read as the DiffSinger voices read them, by the word
/// they stand in (<see cref="ChinesePhonemizer.Read"/>), pinyin as written. Each syllable is one recording, its
/// toneless pinyin (<c>ba</c>, <c>lv</c>; <c>- ba</c> after silence); one with no consonant, from the final before
/// (<c>a ai</c>). Before a syllable's consonant the bank's bridge from the final before into it takes the end of
/// the sound before (<c>yu b</c>, <c>a y</c> before <c>ya</c>, <c>a yi</c> before <c>yi</c>), the final named as it
/// is spelled with no consonant (<c>bian</c>'s is <c>yan</c>, <c>gui</c>'s <c>wei</c>, <c>zhi</c>'s <c>h-i</c>). A
/// phrase ending on a final dies into silence on <c>a R</c> where there is a rest to die into. The tones are the
/// score's pitches.
/// </summary>
public static class UtauChinesePhonemizer
{
    /// <summary>The aliases that say a voicebank sings Mandarin this way: zhi from silence, and the final of zhi alone
    /// (not <c>- zi</c>: Hitsune Kumi Korean has one, for English).</summary>
    public static readonly string[] Markers = ["- zhi", "h-i"];

    private static readonly string[] Initials = ["zh", "ch", "sh", "b", "p", "m", "f", "d", "t", "n", "l", "g", "k", "h", "j", "q", "x", "r", "z", "c", "s"];

    /// <summary>One syllable: its pinyin, its consonant ("" for none, the y or w of a syllable spelled with one),
    /// its final as spelled alone, and when it sounds.</summary>
    private sealed record Syllable(string Pinyin, string Initial, string Final, double Start, double End, int Note, int Midi);

    /// <summary>The recordings the score sings, in time order.</summary>
    /// <exception cref="SingerException">A syllable that cannot be read, or one the voicebank has no recording for
    /// (<see cref="SaidKind.NoSound"/>, with its note and the aliases tried).</exception>
    public static List<UtauSegment> Segments(SungScore score, UtauVoicebank bank, string voice)
    {
        var notes = score.Notes;
        var readings = ChinesePhonemizer.Read(notes.Select(n => n.Melisma ? null : n.Lyric).ToList());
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
            var pinyin = ChinesePhonemizer.Pinyin(n.Lyric ?? "", readings[i]);
            if (pinyin.Count == 0 || pinyin.Any(p => p is null))
            {
                throw new SingerException(Said.Of(SaidKind.NoSound,
                    $"{voice} has no sound for \"{n.Lyric}\" (note {i} at {n.Start:0.###} s): it cannot be read as pinyin", [i]));
            }
            if (phrase is null)
            {
                phrases.Add(phrase = []);
            }
            double share = n.Duration / pinyin.Count;
            for (int k = 0; k < pinyin.Count; k++)
            {
                var (initial, final) = Split(pinyin[k]!);
                phrase.Add(new Syllable(pinyin[k]!, initial, final, n.Start + k * share, n.Start + (k + 1) * share, i, (int)Math.Round(n.Pitch)));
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

    /// <summary>A syllable's consonant and its final as spelled with none: <c>bian</c> b and <c>yan</c>, <c>gui</c> g and
    /// <c>wei</c>, <c>ju</c> j and <c>yu</c>, <c>zhi</c> zh and <c>h-i</c>, <c>zi</c> z and <c>-i</c>; <c>ya</c> y and
    /// <c>ya</c>, <c>an</c> "" and <c>an</c>.</summary>
    public static (string Initial, string Final) Split(string pinyin)
    {
        if (pinyin is "zhi" or "chi" or "shi" or "ri")
        {
            return (pinyin[..^1], "h-i");
        }
        if (pinyin is "zi" or "ci" or "si")
        {
            return (pinyin[..^1], "-i");
        }
        if (pinyin[0] is 'y' or 'w')
        {
            return (pinyin[..1], pinyin);
        }
        string initial = Initials.FirstOrDefault(pinyin.StartsWith) ?? "";
        string rhyme = pinyin[initial.Length..];
        bool palatal = initial is "j" or "q" or "x";
        string final = rhyme switch
        {
            "i" => "yi", "ia" => "ya", "ian" => "yan", "iang" => "yang", "iao" => "yao", "ie" => "ye", "in" => "yin",
            "ing" => "ying", "iong" => "yong", "iu" => "you",
            "u" when palatal => "yu", "ue" when palatal => "yue", "uan" when palatal => "yuan", "un" when palatal => "yuen",
            "v" => "yu", "ve" or "ue" => "yue", "vn" => "yuen", "van" => "yuan",
            "u" => "wu", "ua" => "wa", "uai" => "wai", "uan" => "wan", "uang" => "wang", "ui" => "wei", "un" => "wen", "uo" => "wo",
            "o" when initial.Length > 0 => "wo",
            _ => rhyme,
        };
        return (initial, final);
    }

    /// <summary>The final as a bridge or an ending is named: as spelled, then by the vowel it ends on (<c>wa</c> a,
    /// <c>you</c> ou, <c>wei</c> ei, <c>yo</c> and <c>o</c> wo).</summary>
    private static IEnumerable<string> Tails(string final)
    {
        yield return final;
        if (final.Length > 1 && final[0] is 'y' or 'w' && final[1..] is var rest && rest is "a" or "ai" or "ao" or "ou" or "ei" or "o")
        {
            yield return rest == "o" ? "wo" : rest;
        }
        if (final == "o")
        {
            yield return "wo";
        }
        if (final == "you")
        {
            yield return "ou";
        }
    }

    /// <summary>What a bridge into the syllable is named after the final: its consonant; for a syllable spelled with
    /// y or w, itself (<c>yi</c>, <c>yu</c>, <c>wu</c>, <c>ye</c>), then <c>y</c> or <c>w</c>.</summary>
    private static IEnumerable<string> Into(Syllable s)
    {
        if (s.Initial is "y" or "w")
        {
            yield return s.Pinyin;
            yield return s.Pinyin + "2";
        }
        yield return s.Initial;
    }

    private static void Phrase(List<UtauSegment> segments, List<Syllable> syllables, UtauVoicebank bank, string voice, SungScore score, double after)
    {
        Syllable? before = null;
        foreach (var s in syllables)
        {
            var tried = new List<string>();
            Oto? Try(string alias)
            {
                tried.Add(alias);
                return bank.Find(alias, s.Midi);
            }
            Oto? cv;
            if (before is null)
            {
                cv = Try("- " + s.Pinyin) ?? Try(s.Pinyin);
            }
            else if (s.Initial.Length == 0)
            {
                cv = Tails(before.Final).Select(f => Try(f + " " + s.Pinyin)).FirstOrDefault(o => o is not null)
                    ?? Try(s.Pinyin) ?? Try(s.Pinyin + "+") ?? Try("- " + s.Pinyin);
            }
            else
            {
                cv = Try(s.Pinyin) ?? Try(s.Pinyin + "+");
            }
            if (cv is null)
            {
                var n = score.Notes[s.Note];
                throw new SingerException(Said.Of(SaidKind.NoSound,
                    $"{voice} has no sound for \"{n.Lyric}\" (note {s.Note} at {n.Start:0.###} s): its voicebank has none of the aliases {string.Join(", ", tried.Select(a => $"\"{a}\""))}",
                    [s.Note], ("aliases", tried.ToArray())));
            }
            if (before is not null && s.Initial.Length > 0 && segments.Count > 0
                && Tails(before.Final).SelectMany(f => Into(s).Select(c => f + " " + c)).Select(a => bank.Find(a, before.Midi)).FirstOrDefault(o => o is not null) is { } bridge)
            {
                var sound = segments[^1];
                double length = Math.Min(Math.Min(UtauPhonemizer.BridgeSeconds, (s.Start - sound.Start) / 2), Math.Max(0.03, cv.Preutter / 1000));
                segments[^1] = sound with { End = s.Start - length };
                segments.Add(new UtauSegment(bridge, s.Start - length, s.Start, sound.Note, Bridge: true, FromVowel: true));
            }
            segments.Add(new UtauSegment(cv, s.Start, s.End, s.Note));
            before = s;
        }
        var last = syllables[^1];
        if (after >= UtauPhonemizer.EndingRoom
            && Tails(last.Final).Select(f => bank.Find(f + " R", last.Midi)).FirstOrDefault(o => o is not null) is { } ending)
        {
            segments.Add(new UtauSegment(ending, last.End, last.End + Math.Min(UtauPhonemizer.EndingSeconds, after - UtauPhonemizer.EndingRoom / 4), last.Note));
        }
    }
}
