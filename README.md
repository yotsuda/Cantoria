# Cantoria

A singing engine for notation software: give it notes with lyrics, get back a
voice singing them. Voices from different engines can sing one score together.

*Cantoria* (Italian) is the gallery of a church where the singers stand: the
place where voices gather. A score player cannot sing with a sound font, and
that is the one thing this library adds.

## What it is

- A **.NET library** (`Cantoria.Core`) with one small contract: a *score* of sung
  notes in, mono audio out (`ISinger`).
- A **command-line tool** (`cantoria`) that reads that score as JSON and
  writes a WAV, so any editor or notation program can call it without linking
  to it.
- A **VS Code extension** (`yotsuda.cantoria`, in `editors/vscode`) that carries the
  CLI, holds the settings (where each engine is, which voices) and sings for other
  extensions through an API — how Lily# sings its lyrics. A voice is named
  `engine/name` there (`neutrino/MERROW`), so a second engine's voice needs no new setting.
- **Backends** behind the same contract:
  - `diffsinger` — in-process inference of
    [DiffSinger](https://github.com/openvpi/DiffSinger) voices in the OpenUtau
    format (a folder with `dsconfig.yaml`, as OpenUtau installs them) through
    ONNX Runtime, after the C# implementation in
    [OpenUtau](https://github.com/stakira/OpenUtau). Japanese lyrics (kana),
    and English, Chinese and Korean where the voice has that language's dictionary
    (`dsdict-en.yaml`, `dsdict-zh.yaml`, `dsdict-ko.yaml`). An English word the
    voice's dictionary does not list is read as the CMU Pronouncing Dictionary
    lists it, or by a model trained on that dictionary. On Windows the models run
    on the GPU through DirectML (any DirectX 12 device; the CPU where there is
    none, or with `--cpu`); on Linux and macOS on the CPU (CoreML on request,
    `--provider coreml`, untested).
  - `neutrino` — drives a user's own installation of
    [NEUTRINO](https://studio-neutrino.com/) (closed-source freeware, Japanese
    voices, Windows only) as a separate process.
  - `voicevox` — sings through a running
    [VOICEVOX](https://voicevox.hiroshiba.jp/) over its local API (Japanese
    voices); the user's own installation, never redistributed.
  - `sinsy` — [Sinsy](http://sinsy.sourceforge.net/) and hts_engine API
    (Modified BSD), built into the program as a small native library, so it
    sings on any machine with no GPU and nothing else installed: Japanese from
    kana, with an HTS voice (`.htsvoice`) in the Sinsy voices folder
    (`--sinsy-dir`, default `~/Cantoria/Sinsy`). Plainer than the others, and
    the voice that always sings: `cantoria fetch nitech-song070` (the
    extension's **Download a Voice**) fetches NIT SONG070 F001 (CC BY 3.0, 5 MB).
    An HMM voice sings only the range it was trained on; a phrase under it is
    sung higher and moved back down.
  - `utau` — UTAU voicebanks (a folder of recordings with `oto.ini`), sung by
    Cantoria's own resampler over [WORLD](https://github.com/mmorise/World)
    (Modified BSD, built into the program like Sinsy): no GPU, no UTAU. Japanese
    from kana, VCV (連続音), CVVC and CV (単独音) banks, with `prefix.map` for banks
    recorded at several pitches; English with an English CVVC bank in X-SAMPA
    (Kasane Teto English) or a VCCV English bank (Hitsune Kumi English), its words read as the DiffSinger voices read a word their
    dictionary lacks; Korean from Hangul with a Korean CVVC bank in romanised aliases
    (Hitsune Kumi Korean); Mandarin from Han characters or pinyin with a Chinese CVVC bank of the
    JOAN & OSCAR list (Hitsune Kumi Chinese). The voicebank folders are in the UTAU voices
    folder (`--utau-dir`, default `~/Cantoria/UTAU`). Each voicebank is its
    author's, under its own terms.

  The program is published for win-x64, win-arm64 (Windows on ARM, with DirectML),
  linux-x64 and osx-arm64, and has been heard only on Windows x64 so far; the CI
  builds and sings it on each, Windows on ARM on an ARM64 runner.

Cantoria ships **no voice**. A voice (a trained model, a singing library) is
its author's work under its author's terms; the user installs one and points
Cantoria at it, exactly as a score player is pointed at a sound font.

## Status

Early. All five backends sing. A voice is named `engine/name`, one voice a sing: voices that
sing together are each sung, and their sounds laid together by the caller.

```
cantoria sing examples/yukiyakonko.json -o yuki.wav --voice neutrino/MERROW --neutrino-dir "C:\path\to\NEUTRINO"
cantoria sing examples/yukiyakonko.json -o yuki.wav --voice diffsinger/TIGER --voices-dir "C:\path\to\voices"
cantoria sing examples/yukiyakonko.json -o yuki.wav --voice voicevox/ずんだもん-ノーマル
cantoria sing examples/yukiyakonko.json -o yuki.wav --voice sinsy/nitech_jp_song070_f001   # after `cantoria fetch nitech-song070`
cantoria sing examples/yukiyakonko.json -o yuki.wav --voice utau/重音テト --utau-dir "C:\path\to\voicebanks"
cantoria voices --neutrino-dir … --voices-dir …                    # each voice, its gender and languages; --language en for those that sing it
cantoria plan score.json --gender female --neutrino-dir … --voices-dir …
```

`cantoria plan` answers who would sing a score on this machine, **without singing it**: for each
voice asked for — by name, by gender alone, in the score's language — the installed voice that
would, or that none can and why. A line an asked voice, `--json` for a program; exit code 0 when
each has a singer, 3 when one has none:

```
> cantoria plan asked.json          # {"asked":[{"part":"melody","voice":"neutrino/MERROW","language":"ja"},
                                    #           {"part":"alto","gender":"female","language":"la"},
                                    #           {"part":"tenor","gender":"male","language":"en"}]}
melody: neutrino/MERROW, ja -> neutrino/MERROW
alto: female, la -> no installed voice sings Latin (la); installed voices sing ja, en, zh, ko
tenor: male, en -> diffsinger/TIGER
```

A voice asked for by name sings when it is installed. Otherwise, and for a gender alone, that
gender's default voice does: the one set (`--default-female-voice`, `--default-male-voice`), else
the first installed voice that says it is that gender and sings the language — and when there is
none, the other gender's, which the line says. `sing --voice` takes the voice the plan answers.

How a voice says its gender, by engine (`cantoria voices` shows what each installed voice says):

| Engine | Where its gender comes from |
|---|---|
| NEUTRINO | the voice's `info.toml` |
| Sinsy | the voice's name, by the Nitech custom (`…_f001` female, `…_m001` male) |
| DiffSinger | the voice folder's `cantoria.yaml` (below), else Cantoria's table, by the voice's folder name: **female** Qixuan, Chiaki; **male** TIGER |
| VOICEVOX | Cantoria's table, by the character's name |
| UTAU | the voicebank folder's `cantoria.yaml` (below) |

A voice that says no gender sings when asked for by name; for a gender alone it is chosen only when
no installed voice says either gender. Nishiren and 満別花丸 are left out of the tables on purpose:
neither is presented as female or male. To add or
correct a voice, change its line in both
[`VoiceGenders.cs`](src/Cantoria.Core/VoiceGenders.cs) and
[`diffSingerGenders.ts`](editors/vscode/src/diffSingerGenders.ts) /
[`voicevoxGenders.ts`](editors/vscode/src/voicevoxGenders.ts) (a test holds them to each other) and
send a pull request. A DiffSinger voice's languages are those of the dictionaries it carries
(`dsdur/dsdict-<lang>.yaml`) that Cantoria reads: ja, en, zh, ko; an UTAU voicebank's are those its
aliases are in (kana: ja; an English CVVC bank's: en).

A voice's author, or an application that installs a voice, can say what the voice cannot tell itself
in a `cantoria.yaml` in the voice's folder (beside `dsconfig.yaml`, or `oto.ini` for a voicebank),
both lines optional:

```yaml
gender: female        # or male
languages: [ja, en]   # the first is the voice's main language
```

`gender` wins over Cantoria's table. `languages` chooses among the languages Cantoria can read for
the voice and puts them in its order; a language it cannot read for the voice (one with no
dictionary) is left out, since the voice would not sing it, and when none of those listed can be
read the voice says what its dictionaries say.

NEUTRINO writes the 8-second WAV in a few seconds (the first run loads its
models); a DiffSinger voice takes a few seconds on the CPU, under a second on a
GPU once its models are resident. `cantoria serve`
keeps the engines warm for an editor (JSON lines on stdin and stdout; the next
NEUTRINO render of a score takes under half a second). See
[docs/design.md](docs/design.md).

### Offers of your own

`cantoria offers` lists the voices Cantoria can fetch from their authors, and `cantoria fetch <id>`
fetches one into its engine's voices folder. An application can offer more voices — ones whose
authors allow a program to download them — without waiting for a Cantoria release, by passing an
offers file to both commands with `--offers <file>`:

```json
{
  "offers": [
    {
      "id": "my-voice",
      "voice": "diffsinger/MyVoice",
      "title": "My Voice 1.0 (DiffSinger, by its author)",
      "languages": ["ja", "en"],
      "terms": ["What the user is to know before: the points of its terms, one sentence each."],
      "termsUrl": "https://example.org/my-voice/terms",
      "files": [
        { "url": "https://example.org/my-voice/MyVoice_1.0.zip", "size": 123456789,
          "sha256": "<its SHA-256 in hex>", "folder": "MyVoice" }
      ]
    }
  ]
}
```

- `voice` is `diffsinger/…`, `sinsy/…` or `utau/…`; it goes into that engine's voices folder
  (`--voices-dir`, `--sinsy-dir`, `--utau-dir`, or as `sing` finds it).
- Each file is fetched over https and checked against its `size` and `sha256`; one that is not
  that is refused and nothing is left. A zip (or a `.tar.gz`) whose entries are all in one folder
  is unpacked from inside it, into `folder`.
- `marker` is the file whose presence says a file is already installed: by default
  `dsconfig.yaml` for a DiffSinger voice and `oto.ini` for an UTAU voicebank; a Sinsy voice names
  its `.htsvoice`. A DiffSinger vocoder is a file with `"vocoder"`, the name in its `vocoder.yaml`:
  one of that name already beside the voices is not fetched again.
- An id that Cantoria itself offers is refused. `offers --json` gives `from`, the offers file, for
  each offer that came from one.
- Whoever writes the offers file answers for its terms: Cantoria shows them, it does not check them.

## The score

```json
{
  "sampleRate": 44100,
  "language": "ja",
  "notes": [
    { "start": 0.000, "duration": 0.682, "pitch": 60, "lyric": "ゆ" },
    { "start": 0.682, "duration": 0.227, "pitch": 62, "melisma": true },
    { "start": 0.909, "duration": 0.682, "pitch": 60, "lyric": "き" },
    { "start": 1.591, "duration": 0.227, "pitch": 62, "lyric": "や", "breath": true }
  ]
}
```

- Times are **seconds**: tempo, meter and repeats are the caller's business,
  already resolved. Gaps between notes are rests.
- `pitch` is a MIDI note number (60 = C4); fractional values are allowed.
- `language` says the words' language (`ja`, `en`, `zh`, `ko`; a voice that says what it sings
  refuses another's words, and `cantoria plan` says so beforehand). `lyric` is the
  syllable, in the language's own script: hiragana or katakana for `ja`, a
  syllable of the word for `en`, with `hyphen: true` on a note whose next
  syllable is of the same word, a Han character or pinyin for `zh`, a Hangul
  syllable or its romanisation for `ko`. A note with `melisma: true` continues the previous syllable's vowel
  and has no lyric of its own.
- `breath: true` marks a phrase end after the note (the singer breathes), and
  `inhale: true` an audible breath before the next one. `level` and `levelEnd`
  scale the sung audio across the note (absent: 1).
- `phonemes` says what a note sings where the reading is wrong, in the voice's own phoneme
  symbols parted by spaces: `{ "lyric": "병", "phonemes": "pp y eo NG" }` sings 발병 as 발뼝.
  The language prefix a voice may use (`ko/`) can be left out. The lyric stays (it names the
  note in messages), the notes around it are read as before, and a symbol the voice does not
  have is refused with the note named. DiffSinger voices sing it; the other engines read the
  lyric.
- `bend` bends a note's pitch (a trial): points `[seconds from the note's start, cents]`,
  in time order. `[[0, -200], [0.12, 0]]` scoops up into the note, `[[0.6, 0], [1, -700]]`
  falls off a note of one second. Between points the pitch moves smoothly, before the first
  and after the last it holds, and outside the note it is nothing. Every engine sings it, and
  `vibrato` (cents each way) and `vibratoRate` (swings a second) too.
- `expressions` are words of singing on a syllable's note (a trial): `breathy`, `whisper`,
  `tense`, `relaxed`, `dark`, `bright` for the voice, and `breathOut`, `crisp`, `kobushi` once.
  Each engine sings those it can (DiffSinger: what the voice's models take; UTAU: all; NEUTRINO
  and VOICEVOX: `breathOut`, `crisp`, `kobushi`; Sinsy: `whisper`, `breathOut`, `kobushi`), says
  which it does not at their syllables, and sings those without them. `serve`'s `parameters`
  lists a voice's.

## Compatibility

Cantoria is before 1.0 and promises no compatibility yet. An application that calls it should ship
the version it was tested with and read the CHANGELOG
([editors/vscode/CHANGELOG.md](editors/vscode/CHANGELOG.md)) before taking a newer one.

- **Before 1.0**, a minor version (0.6 → 0.7) may change what a caller relies on. Each such change
  is marked **Breaking** in the CHANGELOG, with what to do instead. A patch version (0.6.0 → 0.6.1)
  does not break anything.
- **From 1.0**, these follow semantic versioning: only a major version breaks them.
  - the `sing` command line: its options and what they mean (`-o`, `--voice`, the folders,
    `--cpu`, `--provider`, `--json`, …), and those of `voices`, `plan`, `offers` and `fetch`;
  - the score JSON (the fields under "The score" above), and the offers file of `--offers`;
  - the JSON a program reads: `serve`'s requests and answers, and `--json` of `sing`, `voices`,
    `plan`, `offers`, `fetch` and `providers`, including the `kind` and `problem` names
    (docs/design.md §4.1);
  - the exit codes: 0 sung (or, for `plan`, everyone has a singer), 1 not sung, 2 a command line,
    score or setting that is wrong, 3 `plan` with someone who has no singer.
- **Adding is not breaking**: a new option, a new field in a reply or a score, a new `kind`, a new
  engine or voice. A caller ignores fields it does not know.
- **Not covered**: the words of messages on stderr and of `message` fields (read the `kind` or
  `problem` instead), how a voice sounds (the engines' tuning changes between versions), the files
  under the program's folder, and the C# API of `Cantoria.Core`.

## Relation to Lily#

Cantoria was started for [Lily#](https://github.com/yotsuda/LilySharp), a
music notation compiler, so that its preview could sing the lyrics. It is a
separate project on purpose: Lily# is GPL-3.0 and Cantoria is Apache-2.0, so
Lily# may use Cantoria but Cantoria must never depend on Lily#, and anyone
else's notation program may use Cantoria too.

## License

Apache License 2.0 — see [LICENSE](LICENSE). Third-party works and how each
is used are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
