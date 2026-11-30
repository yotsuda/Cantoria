// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using System.IO.Compression;
using System.Security.Cryptography;

namespace Cantoria;

/// <summary>One file of an offered voice: where its author publishes it, what it must be, and
/// the folder it is unpacked into under the voices folder.</summary>
/// <param name="Url">The author's own address for it.</param>
/// <param name="Size">Its length in bytes.</param>
/// <param name="Sha256">Its SHA-256, lower-case hex: a file that is not this is refused.</param>
/// <param name="Folder">The folder it becomes, under the voices folder.</param>
/// <param name="Vocoder">For a vocoder, the name in its <c>vocoder.yaml</c>: one already beside the
/// voices under any folder name is not fetched again. Null for a voice.</param>
/// <param name="Marker">The file in its folder that says it is installed: a DiffSinger voice's
/// <c>dsconfig.yaml</c>, a Sinsy voice's <c>.htsvoice</c>.</param>
public sealed record OfferedFile(string Url, long Size, string Sha256, string Folder, string? Vocoder = null, string Marker = "dsconfig.yaml");

/// <summary>
/// A voice whose terms allow a program to fetch it for the user from its author, with what the user
/// is to be told before (roadmap F; docs/voices-2026-11-21.md). Cantoria ships no voice: it offers,
/// shows the terms, and fetches the files its author publishes, checked against their SHA-256.
/// </summary>
/// <param name="Id">The short name it is asked for by (<c>qixuan</c>).</param>
/// <param name="Voice">The voice it installs, as <c>engine/name</c>.</param>
/// <param name="Title">What it is called to the user.</param>
/// <param name="Languages">What it sings.</param>
/// <param name="Terms">What the user is to know before: the points of its terms, in sentences.</param>
/// <param name="TermsUrl">Where its whole terms are.</param>
/// <param name="Files">What is fetched.</param>
/// <param name="From">The offers file it was read from (<see cref="VoiceOffers.Read"/>); null for one
/// Cantoria itself offers.</param>
public sealed record VoiceOffer(string Id, string Voice, string Title, IReadOnlyList<string> Languages,
    IReadOnlyList<string> Terms, string TermsUrl, IReadOnlyList<OfferedFile> Files, string? From = null)
{
    /// <summary>Bytes fetched when nothing of it is there yet.</summary>
    public long Size => Files.Sum(f => f.Size);

    /// <summary>The engine of <see cref="Voice"/>: whose voices folder it goes into.</summary>
    public string Engine => Voice[..Voice.IndexOf('/')];
}

/// <summary>How far a fetch is: the file (its folder), bytes received of its size.</summary>
public readonly record struct FetchProgress(string Folder, long Received, long Size);

/// <summary>The voices Cantoria can offer, and their fetching.</summary>
public static class VoiceOffers
{
    /// <summary>The offers, the first the one to suggest.</summary>
    public static IReadOnlyList<VoiceOffer> All { get; } =
    [
        new("qixuan", "diffsinger/Qixuan", "Qixuan 绮萱 2.7.0 (DiffSinger, by the DiffSinger community)", ["zh", "ja", "en"],
            [
                "Qixuan is free; it may not be sold, nor offered as a paid service.",
                "Songs made with it may be published and sold. Where you publish one, say in a visible place that it is synthesised with AI, and credit the voice \"绮萱 (Qixuan)\" and \"DiffSinger\".",
                "What it sings may not be used to train voice synthesis or voice conversion, and its model files may not be changed, converted or fine-tuned.",
                "Its character picture may not be used commercially or in AI image work.",
                "It sings through OpenVPI's vocoder pc_nsf_hifigan, fetched with it: CC BY-NC-SA 4.0 (its NOTICE.txt stays beside it); what it synthesises is not restricted.",
                "The terms are the voice author's, in Chinese (Terms_of_Use.zh-CN.pdf comes with the voice); read them before you use it.",
            ],
            "https://github.com/yqzhishen/qixuan-diffsinger/blob/main/terms_of_use/Terms_of_Use.zh-CN.md",
            [
                new("https://github.com/yqzhishen/qixuan-diffsinger/releases/download/v2.7.0/Qixuan_v2.7.0_DiffSinger_OpenUtau.zip",
                    420707627, "fe8ee7c95883d327a2b7facbbe832a7a53e1344918dc791ca83fc23b08034110", "Qixuan"),
                new("https://github.com/openvpi/vocoders/releases/download/pc-nsf-hifigan-44.1k-hop512-128bin-2025.02/pc_nsf_hifigan_44.1k_hop512_128bin_2025.02.oudep",
                    52760610, "ba7d43142d41f6900c8264b5662ca7125a50feb8760bb8b9615c61a8f5e6902e", "pc_nsf_hifigan_44.1k_hop512_128bin_2025.02",
                    Vocoder: "pc_nsf_hifigan_44.1k_hop512_128bin_2025.02"),
            ]),
        // Small (5 MB), sung by the engine inside the program on any machine: the voice that always sings.
        new("nitech-song070", "sinsy/nitech_jp_song070_f001", "NIT SONG070 F001 0.90 (Sinsy, by Nagoya Institute of Technology)", ["ja"],
            [
                "The voice is under Creative Commons Attribution 3.0: it may be shared and changed, and songs made with it may be published and sold.",
                "Where you publish a song made with it, credit the voice: \"HTS Voice NIT SONG070 F001, Nagoya Institute of Technology (Sinsy)\", and do not suggest that its authors endorse you or your work.",
                "It sings Japanese, from kana, in an HMM voice: plainer than the other engines' voices, and it needs no GPU and no other program.",
                "The licence comes with it (COPYING); read it before you use the voice.",
            ],
            "https://creativecommons.org/licenses/by/3.0/",
            [
                new("https://downloads.sourceforge.net/project/sinsy/HTS%20voice/hts_voice_nitech_jp_song070_f001-0.90/hts_voice_nitech_jp_song070_f001-0.90.tar.gz",
                    4758600, "461c94d2eadd4f81d31ae860527382002cb7bfc5a28b9648bfa96ca89b33b227", "hts_voice_nitech_jp_song070_f001-0.90",
                    Marker: "nitech_jp_song070_f001.htsvoice"),
            ]),
    ];

    /// <summary>The offer asked for by its id (any case) among <paramref name="offers"/> (else
    /// <see cref="All"/>), or null.</summary>
    public static VoiceOffer? Find(string id, IEnumerable<VoiceOffer>? offers = null)
        => (offers ?? All).FirstOrDefault(o => string.Equals(o.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>The engines an offer can install a voice for.</summary>
    public static IReadOnlyList<string> Engines { get; } = ["diffsinger", "sinsy", "utau"];

    /// <summary>
    /// The offers of an application's own offers file (issue #2): <c>{"offers":[{"id", "voice", "title",
    /// "languages", "terms", "termsUrl", "files":[{"url", "size", "sha256", "folder", "vocoder"?,
    /// "marker"?}]}]}</c>, as <see cref="VoiceOffer"/> and <see cref="OfferedFile"/> have them. Each file
    /// is pinned by its size and SHA-256 as Cantoria's own are, and fetched over https only. Whoever
    /// writes the file answers for its terms. An offer whose id is one of <see cref="All"/>'s is
    /// refused: it would change what that name fetches. Throws <see cref="InvalidDataException"/>
    /// naming what is wrong.
    /// </summary>
    public static IReadOnlyList<VoiceOffer> Read(string json, string from)
    {
        System.Text.Json.JsonDocument document;
        try
        {
            document = System.Text.Json.JsonDocument.Parse(json, new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (System.Text.Json.JsonException e)
        {
            throw new InvalidDataException($"{from}: {e.Message}");
        }
        using (document)
        {
            if (document.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object
                || !document.RootElement.TryGetProperty("offers", out var list) || list.ValueKind != System.Text.Json.JsonValueKind.Array)
            {
                throw new InvalidDataException($"{from}: not an offers file (an object with \"offers\": […])");
            }
            var offers = new List<VoiceOffer>();
            int index = 0;
            foreach (var o in list.EnumerateArray())
            {
                string where = $"{from}: offer {index++}";
                var offer = OfferOf(o, where, from);
                if (Find(offer.Id) is not null)
                {
                    throw new InvalidDataException($"{where}: \"{offer.Id}\" is the name of one Cantoria offers itself; give it another");
                }
                if (Find(offer.Id, offers) is not null)
                {
                    throw new InvalidDataException($"{where}: \"{offer.Id}\" is offered twice");
                }
                offers.Add(offer);
            }
            return offers;
        }
    }

    private static VoiceOffer OfferOf(System.Text.Json.JsonElement o, string where, string from)
    {
        if (o.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            throw new InvalidDataException($"{where}: not an object");
        }
        string id = Text(o, "id", where);
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9][A-Za-z0-9._-]*$"))
        {
            throw new InvalidDataException($"{where}: \"id\" is letters, digits, '.', '_' and '-' (\"{id}\")");
        }
        where = $"{from}: offer \"{id}\"";
        string voice = Text(o, "voice", where);
        int slash = voice.IndexOf('/');
        string engine = slash > 0 ? voice[..slash] : "";
        if (!Engines.Contains(engine) || slash == voice.Length - 1 || voice.IndexOfAny(['\\', ':'], slash) >= 0)
        {
            throw new InvalidDataException($"{where}: \"voice\" is engine/name, the engine one of {string.Join(", ", Engines)} (\"{voice}\")");
        }
        var languages = Texts(o, "languages", where);
        var terms = Texts(o, "terms", where);
        string termsUrl = Https(Text(o, "termsUrl", where), "termsUrl", where);
        if (!o.TryGetProperty("files", out var files) || files.ValueKind != System.Text.Json.JsonValueKind.Array || files.GetArrayLength() == 0)
        {
            throw new InvalidDataException($"{where}: \"files\" is a list of at least one file");
        }
        var offered = new List<OfferedFile>();
        foreach (var f in files.EnumerateArray())
        {
            offered.Add(FileOf(f, engine, $"{where}, file {offered.Count}"));
        }
        return new VoiceOffer(id, voice, Text(o, "title", where), languages, terms, termsUrl, offered, from);
    }

    private static OfferedFile FileOf(System.Text.Json.JsonElement f, string engine, string where)
    {
        if (f.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            throw new InvalidDataException($"{where}: not an object");
        }
        string url = Https(Text(f, "url", where), "url", where);
        if (!f.TryGetProperty("size", out var s) || !s.TryGetInt64(out long size) || size <= 0)
        {
            throw new InvalidDataException($"{where}: \"size\" is its length in bytes");
        }
        string sha = Text(f, "sha256", where).ToLowerInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(sha, "^[0-9a-f]{64}$"))
        {
            throw new InvalidDataException($"{where}: \"sha256\" is its SHA-256 in 64 hex digits");
        }
        string folder = Text(f, "folder", where);
        if (folder.StartsWith('.') || folder.IndexOfAny(['/', '\\', ':']) >= 0 || folder.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new InvalidDataException($"{where}: \"folder\" is one folder's name, not a path (\"{folder}\")");
        }
        string? vocoder = Optional(f, "vocoder", where);
        string? marker = Optional(f, "marker", where);
        if (marker is not null && (Path.IsPathRooted(marker) || marker.Replace('\\', '/').Split('/').Any(p => p is "" or "." or "..")))
        {
            throw new InvalidDataException($"{where}: \"marker\" is a file in its folder (\"{marker}\")");
        }
        marker ??= engine switch
        {
            "diffsinger" => "dsconfig.yaml",
            "utau" => "oto.ini",
            _ => throw new InvalidDataException($"{where}: a Sinsy voice names its \"marker\", the .htsvoice in its folder"),
        };
        return new OfferedFile(url, size, sha, folder, vocoder, marker);
    }

    private static string Text(System.Text.Json.JsonElement e, string name, string where)
        => Optional(e, name, where) ?? throw new InvalidDataException($"{where}: \"{name}\" is missing");

    private static string? Optional(System.Text.Json.JsonElement e, string name, string where)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind == System.Text.Json.JsonValueKind.Null)
        {
            return null;
        }
        return v.ValueKind == System.Text.Json.JsonValueKind.String && v.GetString()!.Trim() is { Length: > 0 } text
            ? text
            : throw new InvalidDataException($"{where}: \"{name}\" is a text");
    }

    private static IReadOnlyList<string> Texts(System.Text.Json.JsonElement e, string name, string where)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != System.Text.Json.JsonValueKind.Array || v.GetArrayLength() == 0
            || v.EnumerateArray().Any(t => t.ValueKind != System.Text.Json.JsonValueKind.String || string.IsNullOrWhiteSpace(t.GetString())))
        {
            throw new InvalidDataException($"{where}: \"{name}\" is a list of at least one text");
        }
        return [.. v.EnumerateArray().Select(t => t.GetString()!.Trim())];
    }

    private static string Https(string url, string name, string where)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            ? url
            : throw new InvalidDataException($"{where}: \"{name}\" is an https address (\"{url}\")");

    /// <summary>Whether a file of an offer is already under <paramref name="voicesFolder"/>: its folder
    /// holding what it holds, or, for a vocoder, one of that name in any folder beside the voices.</summary>
    public static bool IsThere(OfferedFile file, string voicesFolder)
    {
        if (file.Vocoder is null)
        {
            return File.Exists(Path.Combine(voicesFolder, file.Folder, file.Marker));
        }
        if (!Directory.Exists(voicesFolder))
        {
            return false;
        }
        return Directory.EnumerateDirectories(voicesFolder).Any(d =>
        {
            string yaml = Path.Combine(d, "vocoder.yaml");
            try
            {
                return File.Exists(yaml) && string.Equals(DiffSinger.DsVocoderConfig.Load(yaml).Name, file.Vocoder, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception e) when (e is IOException or YamlDotNet.Core.YamlException)
            {
                return false;
            }
        });
    }

    /// <summary>
    /// Fetches what of <paramref name="offer"/> is not under <paramref name="voicesFolder"/> yet, checks
    /// each file's length and SHA-256, and unpacks it into its folder (a zip holding one folder is
    /// unpacked from inside it). A file is fetched beside its folder and unpacked there before it
    /// takes the folder's name, so a fetch stopped or failed leaves nothing half there. Answers the
    /// folders made.
    /// </summary>
    public static async Task<IReadOnlyList<string>> FetchAsync(VoiceOffer offer, string voicesFolder, HttpClient http,
        IProgress<FetchProgress>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(voicesFolder);
        var made = new List<string>();
        foreach (var file in offer.Files)
        {
            if (IsThere(file, voicesFolder))
            {
                continue;
            }
            string target = Path.Combine(voicesFolder, file.Folder);
            if (Directory.Exists(target))
            {
                throw new IOException($"{target} is there and is not {file.Folder} as {offer.Title} has it: move it away, or fetch into another voices folder");
            }
            string part = Path.Combine(voicesFolder, $".{file.Folder}.download");
            string unpacking = Path.Combine(voicesFolder, $".{file.Folder}.unpacking");
            TryDelete(part);         // what a fetch that was killed left
            TryDelete(unpacking);
            try
            {
                await DownloadAsync(file, part, http, progress, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                Unpack(part, unpacking);
                MoveWhenLetGo(unpacking, target, ct);
                made.Add(target);
            }
            finally
            {
                TryDelete(part);
                TryDelete(unpacking);
            }
        }
        return made;
    }

    private static async Task DownloadAsync(OfferedFile file, string part, HttpClient http, IProgress<FetchProgress>? progress, CancellationToken ct)
    {
        using var answer = await http.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!answer.IsSuccessStatusCode)
        {
            throw new IOException($"{file.Url} answered {(int)answer.StatusCode} {answer.ReasonPhrase}");
        }
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long received = 0;
        await using (var from = await answer.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var to = File.Create(part))
        {
            var buffer = new byte[1 << 16];
            long told = -1;
            int n;
            while ((n = await from.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                received += n;
                if (received > file.Size)
                {
                    throw new IOException($"{file.Url} is longer than the {file.Size} bytes it was published with: not fetched");
                }
                sha.AppendData(buffer, 0, n);
                await to.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                if (received - told >= 1 << 20 || received == file.Size)
                {
                    progress?.Report(new FetchProgress(file.Folder, received, file.Size));
                    told = received;
                }
            }
        }
        string hash = Convert.ToHexStringLower(sha.GetHashAndReset());
        if (received != file.Size || hash != file.Sha256)
        {
            throw new IOException($"{file.Url} is not the file it was published as ({received} bytes, SHA-256 {hash}; expected {file.Size}, {file.Sha256}): not installed");
        }
    }

    /// <summary>Unpacks a zip or a gzipped tar (told by its first bytes, not its name: SourceForge's
    /// addresses end in /download) into <paramref name="folder"/>; an archive whose every entry is in
    /// one folder is unpacked from inside it. An entry that would land outside is refused, and in a
    /// tar only files and folders are taken (no links).</summary>
    internal static void Unpack(string archive, string folder)
    {
        var head = new byte[2];
        using (var f = File.OpenRead(archive))
        {
            f.ReadExactly(head);
        }
        if (head[0] == 0x1f && head[1] == 0x8b)
        {
            UnpackTarGz(archive, folder);
            return;
        }
        using var zip = ZipFile.OpenRead(archive);
        var entries = zip.Entries.Select(e => (Name: e.FullName.Replace('\\', '/'), Write: (Action<string>)(to => e.ExtractToFile(to, overwrite: false)))).ToList();
        Place(archive, entries, folder);
    }

    private static void UnpackTarGz(string archive, string folder)
    {
        // A tar is read once, in order: its files are taken into memory first (an offered tar is a few MB).
        var entries = new List<(string Name, Action<string> Write)>();
        using (var gz = new GZipStream(File.OpenRead(archive), CompressionMode.Decompress))
        using (var tar = new System.Formats.Tar.TarReader(gz))
        {
            while (tar.GetNextEntry() is { } e)
            {
                string name = e.Name.Replace('\\', '/');
                if (e.EntryType is System.Formats.Tar.TarEntryType.Directory)
                {
                    entries.Add((name.EndsWith('/') ? name : name + "/", _ => { }));
                }
                else if (e.EntryType is System.Formats.Tar.TarEntryType.RegularFile or System.Formats.Tar.TarEntryType.V7RegularFile && e.DataStream is { } data)
                {
                    var bytes = new MemoryStream();
                    data.CopyTo(bytes);
                    var content = bytes.ToArray();
                    entries.Add((name, to => File.WriteAllBytes(to, content)));
                }
            }
        }
        Place(archive, entries, folder);
    }

    private static void Place(string archive, IReadOnlyList<(string Name, Action<string> Write)> entries, string folder)
    {
        var names = entries.Select(e => e.Name).Where(n => n.Length > 0).ToList();
        string? top = names.Count > 0 && names[0].IndexOf('/') is > 0 and var slash ? names[0][..(slash + 1)] : null;
        string strip = top is not null && names.All(n => n.StartsWith(top, StringComparison.Ordinal)) ? top : "";
        string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(folder);
        foreach (var (name, write) in entries)
        {
            if (name.Length <= strip.Length)
            {
                continue;
            }
            string to = Path.GetFullPath(Path.Combine(folder, name[strip.Length..]));
            if (!to.StartsWith(root, StringComparison.Ordinal))
            {
                throw new IOException($"{Path.GetFileName(archive)}: \"{name}\" would be unpacked outside its folder; not installed");
            }
            if (name.EndsWith('/'))
            {
                Directory.CreateDirectory(to);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (File.Exists(to))
            {
                throw new IOException($"{Path.GetFileName(archive)}: \"{name}\" is in it twice; not installed");
            }
            write(to);
        }
    }

    /// <summary>
    /// Directory.Move, tried again for a few seconds while it is refused: on Windows a virus scanner
    /// (Defender) opens the files just unpacked to look at them, and a folder with a file open in it
    /// cannot be renamed ("Access to the path … is denied"). Seen once in the tests on 2026-11-26.
    /// </summary>
    private static void MoveWhenLetGo(string from, string to, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Move(from, to);
                return;
            }
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < 20 && !Directory.Exists(to))
            {
                ct.WaitHandle.WaitOne(250);
                ct.ThrowIfCancellationRequested();
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            else if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
