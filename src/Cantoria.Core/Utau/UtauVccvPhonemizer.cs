// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria.Utau;

/// <summary>
/// English words to an UTAU voicebank's recordings, for a VCCV English bank (Hitsune Kumi English, issue #4;
/// the "standard VCCV reclist"). The words are read and dealt over their notes as for an X-SAMPA CVVC bank
/// (<see cref="UtauEnglishPhonemizer.Phrases"/>), and spelled in VCCV's own symbols (<c>@</c> cat, <c>&amp;</c> the
/// a of "and", <c>a</c> heart, <c>A</c> day, <c>E</c> bee, <c>i</c> fit, <c>I</c> fly, <c>O</c> broke, <c>o</c>
/// blue, <c>u</c> cut, <c>x</c> the schwa, <c>1</c> the i of "pink", <c>Ang</c> fang, …). Each vowel is sung on its
/// consonants running into it (<c>ba</c>, <c>skO</c>; <c>-ba</c> after silence), or on a cluster then the
/// concatenating CV (<c>-pl</c> then <c>_l&amp;</c>); between two vowels the bank's connecting VC (<c>@ b</c>, <c>a
/// st</c>) where nothing ends the first syllable, else its ending VC (<c>@k</c>; <c>&amp;n-</c> then <c>nd</c> for
/// more than one consonant); from vowel to vowel its VV (<c>83</c>), else <c>_V</c>. A phrase ends on <c>a-</c>, or
/// on its consonants (<c>ab-</c>; <c>ip-</c> <c>ps-</c> <c>st-</c>, the longest the bank has first). As the X-SAMPA
/// bank's pieces are, those before a vowel are laid before its beat, each as long as the next one's
/// preutterance; those ending a phrase end a little into the rest after it.
/// </summary>
public static class UtauVccvPhonemizer
{
    /// <summary>The aliases that say a voicebank is VCCV English: the vowel of "and" from silence, a concatenating CV.</summary>
    public static readonly string[] Markers = ["-&", "_l&"];

    /// <summary>Whether <paramref name="bank"/> is a VCCV English bank.</summary>
    public static bool IsVccv(UtauVoicebank bank) => Markers.Any(m => bank.Get(m) is not null);

    // X-SAMPA (as UtauEnglishPhonemizer spells the words) in VCCV.
    private static readonly Dictionary<string, string> Symbols = new(StringComparer.Ordinal)
    {
        ["A"] = "a", ["{"] = "@", ["V"] = "u", ["@"] = "x", ["O"] = "9", ["aU"] = "8", ["aI"] = "I", ["E"] = "e",
        ["3"] = "3", ["eI"] = "A", ["I"] = "i", ["i"] = "E", ["oU"] = "O", ["OI"] = "Q", ["U"] = "6", ["u"] = "o",
        ["tS"] = "ch", ["D"] = "dh", ["dZ"] = "j", ["N"] = "ng", ["S"] = "sh", ["T"] = "th", ["j"] = "y", ["Z"] = "zh",
    };

    private static string Symbol(string xsampa) => Symbols.GetValueOrDefault(xsampa, xsampa);

    /// <summary>A vowel and the consonants about it, in VCCV.</summary>
    private sealed record Unit(List<string> Onset, string Vowel, List<string> Coda, double Start, double End, int Note, int Midi);

    /// <summary>A recording, and whether it begins on a vowel.</summary>
    private sealed record Piece(Oto Oto, bool FromVowel);

    /// <summary>The recordings the score sings, in time order.</summary>
    /// <exception cref="SingerException">A word that cannot be read, or a vowel the voicebank has no recording for;
    /// <see cref="SaidKind.NoSound"/>, with its note.</exception>
    public static List<UtauSegment> Segments(SungScore score, UtauVoicebank bank, string voice)
    {
        var phrases = UtauEnglishPhonemizer.Phrases(score, voice).Where(p => p.Count > 0).Select(p => p.Select(Spell).ToList()).ToList();
        var segments = new List<UtauSegment>();
        double before = double.PositiveInfinity;
        for (int p = 0; p < phrases.Count; p++)
        {
            double after = p + 1 < phrases.Count ? phrases[p + 1][0].Start - phrases[p][^1].End : double.PositiveInfinity;
            Phrase(segments, phrases[p], bank, voice, score, before, after);
            before = after;
        }
        return segments;
    }

    /// <summary>A unit in VCCV: its consonants mapped, and its vowel as VCCV colours it before them (the a of "and"
    /// before m and n, "pink" and "fang" before ng, which the last takes in).</summary>
    private static Unit Spell(UtauEnglishPhonemizer.Unit u)
    {
        var onset = u.Onset.Select(Symbol).ToList();
        var coda = u.Coda.Select(Symbol).ToList();
        string next = coda.Count > 0 ? coda[0] : "";
        string vowel = (u.Vowel, next) switch
        {
            ("{", "m" or "n") => "&",
            ("{" or "eI", "ng") => "Ang",
            ("I", "ng") => "1",
            ("oU", "l") or ("O", "r") => "0",
            _ => Symbol(u.Vowel),
        };
        if (vowel == "Ang")
        {
            coda.RemoveAt(0);
        }
        return new Unit(onset, vowel, coda, u.Start, u.End, u.Note, u.Midi);
    }

    private static void Phrase(List<UtauSegment> segments, List<Unit> units, UtauVoicebank bank, string voice, SungScore score, double before, double after)
    {
        for (int k = 0; k < units.Count; k++)
        {
            var u = units[k];
            var pieces = new List<Piece>();
            Oto? Find(string alias, int midi) => bank.Find(alias, midi);
            double room;
            int pieceNote;
            string? vowelBefore = null;
            var onset = u.Onset;
            if (k == 0)
            {
                room = Math.Min(UtauEnglishPhonemizer.StartSeconds, Math.Max(before - UtauPhonemizer.EndingRoom / 4, 0.04));
                pieceNote = u.Note;
            }
            else
            {
                var p = units[k - 1];
                var coda = p.Coda;
                if (coda.Count > 0 && onset.Count == 0)
                {
                    (coda, onset) = (coda[..^1], [coda[^1]]);   // "hand out": the d begins the next vowel
                }
                if (coda.Count == 0 && onset.Count > 0)
                {
                    // The connecting VC: into the cluster the bank has (a st), else into the first consonant (@ b).
                    var vc = (onset.Count > 1 ? Find(p.Vowel + " " + onset[0] + onset[1], p.Midi) : null)
                        ?? Find(p.Vowel + " " + onset[0], p.Midi) ?? Find(p.Vowel + onset[0], p.Midi);
                    if (vc is not null)
                    {
                        pieces.Add(new Piece(vc, true));
                    }
                }
                else if (coda.Count == 1)
                {
                    if ((Find(p.Vowel + coda[0], p.Midi) ?? Find(p.Vowel + " " + coda[0], p.Midi)) is { } vc)
                    {
                        pieces.Add(new Piece(vc, true));
                    }
                }
                else if (coda.Count > 1)
                {
                    if ((Find(p.Vowel + coda[0] + "-", p.Midi) ?? Find(p.Vowel + coda[0], p.Midi)) is { } vc)
                    {
                        pieces.Add(new Piece(vc, true));
                    }
                    for (int j = 1; j < coda.Count; j++)
                    {
                        if ((Find(coda[j - 1] + coda[j], p.Midi) ?? Find(coda[j - 1] + coda[j] + "-", p.Midi)) is { } cc)
                        {
                            pieces.Add(new Piece(cc, false));
                        }
                    }
                }
                if (coda.Count == 0 && onset.Count == 0)
                {
                    vowelBefore = p.Vowel;
                }
                room = (u.Start - segments[^1].Start) * UtauEnglishPhonemizer.RoomShare;
                pieceNote = p.Note;
            }
            var cv = Onset(pieces, u, onset, vowelBefore, k == 0, bank, voice, score);
            Lay(segments, pieces, cv, u.Start, room, pieceNote);
            segments.Add(new UtauSegment(cv, u.Start, u.End, u.Note));
        }
        End(segments, units[^1], bank, after);
    }

    /// <summary>The recording the vowel is sung on, a cluster laid before it added to <paramref name="pieces"/>.</summary>
    private static Oto Onset(List<Piece> pieces, Unit u, List<string> onset, string? vowelBefore, bool start, UtauVoicebank bank, string voice, SungScore score)
    {
        var tried = new List<string>();
        Oto? Try(string alias)
        {
            tried.Add(alias);
            return bank.Find(alias, u.Midi);
        }
        string v = u.Vowel;
        if (onset.Count == 0)
        {
            var cv = (start ? Try("-" + v) : null)
                ?? (vowelBefore is not null ? Try(vowelBefore + v) ?? Try("_" + v) : null)
                ?? Try(v);
            return cv ?? Refuse(u, tried, voice, score);
        }
        // The longest run of the onset's last consonants the bank has a CV of (skO, then kO).
        for (int s = onset.Count; s >= 1; s--)
        {
            string alias = string.Concat(onset.Skip(onset.Count - s)) + v;
            if (((start && s == onset.Count ? Try("-" + alias) : null) ?? Try(alias)) is { } cv)
            {
                if (s < onset.Count && Cluster(onset.Take(onset.Count - s + 1).ToList(), start, u.Midi, bank) is { } lead)
                {
                    pieces.Add(new Piece(lead, false));
                }
                return cv;
            }
        }
        // A cluster ending on l, r, w or y, then the concatenating CV (-pl then _l&).
        if (onset[^1] is "l" or "r" or "w" or "y" && Cluster(onset, start, u.Midi, bank) is { } cluster && Try("_" + onset[^1] + v) is { } concatenating)
        {
            pieces.Add(new Piece(cluster, false));
            return concatenating;
        }
        return Try(v) ?? Refuse(u, tried, voice, score);
    }

    /// <summary>A cluster's recording (<c>-pl</c>, <c>sk</c>): the whole of it, else from its second consonant.</summary>
    private static Oto? Cluster(List<string> consonants, bool start, int midi, UtauVoicebank bank)
    {
        for (int from = 0; from < consonants.Count - 1; from++)
        {
            string cluster = string.Concat(consonants.Skip(from));
            if (((start && from == 0 ? bank.Find("-" + cluster, midi) : null) ?? bank.Find(cluster, midi)) is { } oto)
            {
                return oto;
            }
        }
        return null;
    }

    private static Oto Refuse(Unit u, List<string> tried, string voice, SungScore score)
    {
        var n = score.Notes[u.Note];
        throw new SingerException(Said.Of(SaidKind.NoSound,
            $"{voice} has no sound for \"{n.Lyric}\" (note {u.Note} at {n.Start:0.###} s): its voicebank has none of the aliases {string.Join(", ", tried.Select(a => $"\"{a}\""))}",
            [u.Note], ("aliases", tried.ToArray())));
    }

    /// <summary>The pieces laid before <paramref name="beat"/>, each as long as the next recording's preutterance
    /// (0.03–0.25 s), all within <paramref name="room"/>; the sound before cut where they begin.</summary>
    private static void Lay(List<UtauSegment> segments, List<Piece> pieces, Oto cv, double beat, double room, int note)
    {
        if (pieces.Count == 0)
        {
            return;
        }
        var lengths = pieces.Select((p, k) => Math.Clamp((k + 1 < pieces.Count ? pieces[k + 1].Oto : cv).Preutter / 1000, 0.03, UtauPhonemizer.BridgeSeconds)).ToArray();
        double total = lengths.Sum(), scale = total > room && room > 0 ? room / total : 1;
        double at = beat - total * scale;
        if (segments.Count > 0 && segments[^1].End > at && segments[^1].Start < at)
        {
            segments[^1] = segments[^1] with { End = at };
        }
        for (int k = 0; k < pieces.Count; k++)
        {
            double to = at + lengths[k] * scale;
            segments.Add(new UtauSegment(pieces[k].Oto, at, to, note, Bridge: true, FromVowel: pieces[k].FromVowel));
            at = to;
        }
    }

    /// <summary>The phrase's end: <c>a-</c> where it ends on a vowel and has a rest to die into; else its consonants
    /// (<c>ab-</c>; <c>ip-</c> <c>ps-</c> <c>st-</c>), the last as long as its recording after its preutterance, ending a
    /// little into the rest and beginning no sooner than halfway through the vowel.</summary>
    private static void End(List<UtauSegment> segments, Unit u, UtauVoicebank bank, double after)
    {
        if (u.Coda.Count == 0)
        {
            if (after >= UtauPhonemizer.EndingRoom && bank.Find(u.Vowel + "-", u.Midi) is { } ending)
            {
                segments.Add(new UtauSegment(ending, u.End, u.End + Math.Min(UtauPhonemizer.EndingSeconds, after - UtauPhonemizer.EndingRoom / 4), u.Note));
            }
            return;
        }
        var k = u.Coda;
        var pieces = new List<Piece>();
        int s = k.Count;
        Oto? first = null;
        for (; s >= 1 && first is null; s--)
        {
            first = bank.Find(u.Vowel + string.Concat(k.Take(s)) + "-", u.Midi);
        }
        s++;   // (one past where the loop stopped)
        if (first is null)
        {
            s = 1;
            first = bank.Find(u.Vowel + " " + k[0], u.Midi);
        }
        if (first is not null)
        {
            pieces.Add(new Piece(first, true));
        }
        for (int j = s; j < k.Count; j++)
        {
            if ((bank.Find(k[j - 1] + k[j] + "-", u.Midi) ?? bank.Find(k[j - 1] + k[j], u.Midi)) is { } cc)
            {
                pieces.Add(new Piece(cc, false));
            }
        }
        if (pieces.Count == 0)
        {
            return;
        }
        var lengths = pieces.Select((p, j) => j + 1 < pieces.Count
            ? Math.Clamp(pieces[j + 1].Oto.Preutter / 1000, 0.03, UtauPhonemizer.BridgeSeconds)
            : Math.Clamp(After(p.Oto), 0.05, UtauPhonemizer.BridgeSeconds)).ToArray();
        double total = lengths.Sum();
        double endAt = u.End + Math.Min(Math.Min(UtauEnglishPhonemizer.ReleaseSeconds, total / 2), Math.Max(0, after - UtauPhonemizer.EndingRoom / 4));
        var vowel = segments[^1];
        double earliest = vowel.Start + (u.End - vowel.Start) / 2;
        double scale = endAt - total < earliest ? Math.Max(0.01, endAt - earliest) / total : 1;
        double at = endAt - total * scale;
        segments[^1] = vowel with { End = at };
        for (int j = 0; j < pieces.Count; j++)
        {
            double to = at + lengths[j] * scale;
            segments.Add(new UtauSegment(pieces[j].Oto, at, to, u.Note, Bridge: true, FromVowel: pieces[j].FromVowel));
            at = to;
        }
    }

    /// <summary>How long a recording sounds after its preutterance, in seconds: from its length where <c>oto.ini</c>
    /// gives it (a negative cutoff), else a guess.</summary>
    private static double After(Oto oto) => oto.Cutoff < 0 ? (-oto.Cutoff - oto.Preutter) / 1000 : 0.15;
}
