// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using System.Text.RegularExpressions;

namespace Cantoria;

/// <summary>
/// What a voice's folder says of the voice in its <c>cantoria.yaml</c> (issue #3), for what Cantoria
/// cannot tell from the voice itself: its gender, and the languages it sings. Both are optional:
/// <code>
/// gender: female
/// languages: [ja, en]
/// </code>
/// Read the same way by the extension's <c>voiceFileOf</c> (<c>editors/vscode/src/core.ts</c>): only
/// <c>key: value</c> lines, a list written <c>[a, b]</c> or as <c>- a</c> lines under its key, quotes
/// and <c>#</c> comments dropped. A DiffSinger voice and an UTAU voicebank read it.
/// </summary>
/// <param name="Gender"><c>female</c> or <c>male</c>; null where it says neither. It wins over
/// <see cref="VoiceGenders"/>.</param>
/// <param name="Languages">The languages it says, in its order; null where it says none.</param>
public sealed partial record VoiceFile(string? Gender, IReadOnlyList<string>? Languages)
{
    /// <summary>The file's name in a voice's folder.</summary>
    public const string Name = "cantoria.yaml";

    /// <summary>Saying nothing.</summary>
    public static VoiceFile None { get; } = new(null, null);

    /// <summary>What <c>cantoria.yaml</c> in <paramref name="voiceFolder"/> says; <see cref="None"/> where there is none.</summary>
    public static VoiceFile Read(string voiceFolder)
    {
        try
        {
            string path = Path.Combine(voiceFolder, Name);
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : None;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return None;
        }
    }

    /// <summary>What the text of a <c>cantoria.yaml</c> says.</summary>
    public static VoiceFile Parse(string yaml)
    {
        var values = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        List<string>? list = null;
        foreach (var raw in yaml.Replace("\r", "").Split('\n'))
        {
            string line = Comment().Replace(raw, "").TrimEnd();
            if (line.Trim().Length == 0)
            {
                continue;
            }
            if (Item().Match(line) is { Success: true } item)
            {
                list?.Add(Unquote(item.Groups[1].Value));
                continue;
            }
            list = null;
            if (KeyValue().Match(line) is not { Success: true } kv)
            {
                continue;
            }
            string value = kv.Groups[2].Value.Trim();
            var items = new List<string>();
            values[kv.Groups[1].Value] = items;
            if (value.Length == 0)
            {
                list = items;     // its - lines follow
            }
            else if (value.StartsWith('[') && value.EndsWith(']'))
            {
                items.AddRange(value[1..^1].Split(',').Select(Unquote).Where(v => v.Length > 0));
            }
            else
            {
                items.Add(Unquote(value));
            }
        }
        string? gender = values.TryGetValue("gender", out var g) && g.Count == 1 && g[0].ToLowerInvariant() is "female" or "male" ? g[0].ToLowerInvariant() : null;
        var languages = values.TryGetValue("languages", out var l)
            ? l.Select(v => VoiceEntries.LanguageTag(v)?.ToLowerInvariant()).OfType<string>().Distinct().ToList()
            : null;
        return new VoiceFile(gender, languages is { Count: > 0 } ? languages : null);
    }

    /// <summary>
    /// The languages a voice sings, of <paramref name="readable"/>, those its engine can read for it
    /// (a DiffSinger voice's dictionaries, an UTAU voicebank's aliases): the ones this file says, in
    /// its order, where it says any of them; else all of <paramref name="readable"/>. A language the
    /// file says that the engine cannot read for the voice is not sung, so it is not said.
    /// </summary>
    public IReadOnlyList<string> LanguagesOf(IReadOnlyList<string> readable)
    {
        var said = Languages?.Where(readable.Contains).ToList();
        return said is { Count: > 0 } ? said : readable;
    }

    private static string Unquote(string v)
    {
        v = v.Trim();
        return v.Length >= 2 && v[0] is '"' or '\'' && v[^1] == v[0] ? v[1..^1].Trim() : v;
    }

    [GeneratedRegex(@"\s+#.*$|^\s*#.*$")]
    private static partial Regex Comment();

    [GeneratedRegex(@"^\s*-\s*(.*)$")]
    private static partial Regex Item();

    [GeneratedRegex(@"^([A-Za-z_][A-Za-z0-9_-]*)\s*:(.*)$")]
    private static partial Regex KeyValue();
}
