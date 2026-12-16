// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria;

/// <summary>Lyrics in kana, as the engines that read only kana take them (Sinsy, a Japanese UTAU voicebank).</summary>
public static class Kana
{
    /// <summary>The lyric a melisma note is sung with: "carry the vowel on".</summary>
    public const string MelismaLyric = "ー";

    /// <summary>Why <paramref name="engine"/> cannot read the score's words, or null: it reads kana, and on
    /// anything else it would sing nothing or noise. Punctuation is left to it.</summary>
    public static Said? NotKanaProblem(SungScore score, string engine)
    {
        var at = Enumerable.Range(0, score.Notes.Count)
            .Where(i => !score.Notes[i].Melisma && score.Notes[i].Lyric!.Any(c => char.IsLetterOrDigit(c) && c is not (>= '぀' and <= 'ヿ'))).ToList();
        var other = at.Select(i => score.Notes[i].Lyric!).Distinct(StringComparer.Ordinal).ToList();
        return other.Count == 0 ? null
            : Said.Of(SaidKind.NotReadable, $"{engine} sings kana, and {other.Count} syllable(s) are not: {string.Join(", ", other.Take(8))}{(other.Count > 8 ? ", …" : "")}", at);
    }
}
