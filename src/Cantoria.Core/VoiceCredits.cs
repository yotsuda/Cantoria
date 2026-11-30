// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria;

/// <summary>
/// The credit a voice's terms ask of a published work made with it, word for word as the terms give
/// it, for a caller to show where the song is published (a video's description, a track's notes).
/// Written down where the terms were read; a voice not here may still ask for one: its terms say.
/// </summary>
public static class VoiceCredits
{
    /// <summary>By the voice's folder name, the first part of <c>diffsinger/NAME</c>; a voice's speakers share its line.</summary>
    public static readonly IReadOnlyDictionary<string, string> DiffSinger = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Its terms (Terms_of_Use.zh-CN, 2.7.0): name "绮萱" and "DiffSinger", and say visibly that it is synthesised with AI.
        ["Qixuan"] = "绮萱 (Qixuan), DiffSinger; synthesised with AI",

        // Its terms (chiaki.ch, 2026-11-25): "Vocal: Chiaki".
        ["Chiaki"] = "Vocal: Chiaki",
    };

    /// <summary>By the voice's name, <c>sinsy/NAME</c>.</summary>
    public static readonly IReadOnlyDictionary<string, string> Sinsy = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // CC BY 3.0, the credit its offer gives (VoiceOffers).
        ["nitech_jp_song070_f001"] = "HTS Voice NIT SONG070 F001, Nagoya Institute of Technology (Sinsy)",
    };

    /// <summary>
    /// The credit for the voice <paramref name="id"/> (<c>engine/name</c>, as a singer names itself),
    /// or null where none is written down. Every VOICEVOX character is credited as VOICEVOX's terms ask,
    /// <c>VOICEVOX:</c> and the character's name (a style's name is the character's, a hyphen, the style).
    /// </summary>
    public static string? Of(string id)
    {
        var parts = id.Split('/', 2);
        if (parts.Length < 2)
        {
            return null;
        }
        string name = parts[1];
        return parts[0] switch
        {
            "diffsinger" => DiffSinger.GetValueOrDefault(name.Split('/')[0]),
            "sinsy" => Sinsy.GetValueOrDefault(name),
            "voicevox" when name.LastIndexOf('-') is > 0 and var dash => $"VOICEVOX:{name[..dash]}",
            _ => null,
        };
    }
}
