# Cantoria — roadmap

What comes after the first backend (`neutrino`, withdrawn 2026-12-16: `design.md` §3.1), in order,
and why. `design.md` says what Cantoria is; this page says where it goes. Dates are not promised;
each step has a *done when*. What is written below of NEUTRINO is the history of what was done.

## Aim

One contract (a sung score in seconds, a voice out), several engines behind it, on every
platform a notation program runs on, with no voice bundled and every voice's terms visible.
Cantoria is a library, a CLI and an editor extension — never an editor.

## A. Finish the first release

- **Publish**: the repository on GitHub, the extension on the Marketplace (win-x64).
- **Voice names are `engine/voice`** everywhere: `neutrino/MERROW`. *Done 2026-11-08 (0.2.0)*:
  the CLI printed them so already; the extension's setting, picker, `status().voice` and
  `sing` take the prefixed form, and the API gained `voices()` → `[{ id, engine, name, label,
  language?, licence? }]`. Additive, so `apiVersion` stays 1.
- ~~One NEUTRINO server for all its voices~~ — the `neutrino` backend was withdrawn (2026-12-16, `design.md` §3.1).
- **`serve` protocol notes**: a `{"command":"voices"}` request; a `{"command":"status"}` that
  answers the engine's state, so an editor need not restart the process to ask.

*Done when* a second backend can be added without touching a setting's shape.

## B. The `diffsinger` backend (in-process ONNX)

The main step: open voices in many languages, CPU or GPU, every platform. After OpenUtau's
C# implementation (MIT; notice in `THIRD-PARTY-NOTICES.md`), reading voices exported in the
OpenUtau DiffSinger format — a folder the user installs, as a sound font is.

1. **B1 — spike**: *done 2026-11-08* (Lily# session 1134; the probe and the numbers are in the
   owner's private lab, `sessions/p1134/`). A C# console over `Microsoft.ML.OnnxRuntime`
   (1.23.0) sang Cantoria's `examples/yukiyakonko.json` through a DiffSinger voice in the
   OpenUtau format, every stage included (dsdur linguistic + duration → timing aligned to the
   notes; dspitch → f0; acoustic → mel; the voice's bundled vocoder → samples). Checked by an
   autocorrelation pitch tracker per note: all 12 notes voiced, mean |sung − written| 0.19
   semitones. Times for 7 s of audio: CPU 5–18 s whole process (acoustic 1.3–14 s at 10–20
   steps; it swings), **DirectML warm 3.0 s whole process with the acoustic at 0.29 s** and the
   models' load being most of it → keep the sessions resident, as for NEUTRINO. What the format
   is, as met: each module (`dsdur/`, `dspitch/`, `dsvariance/`) has its own `dsconfig.yaml`,
   `phonemes.txt`, `.emb` speaker files and dictionaries; a Japanese dictionary's graphemes may
   be the kana themselves (TIGER) or romaji — try the kana first; `languages.json` only with
   `use_lang_id`; a voice may bundle `dsvocoder/`. The voice used (TIGER DS v106, CC BY-NC-ND +
   Commons Clause) and the OpenVPI vocoder (CC BY-NC-SA) were used for the local test only and
   nothing of them is in this repository.
2. **B2 — the pipeline**: *the library and the CLI done 2026-11-08* (Lily# session 1135:
   `Cantoria.Core/DiffSinger/`, `cantoria sing|voices|serve` with `engine/name` voices and
   `--voices-dir`; nets `DiffSingerCoreTests` and, where a voice is installed,
   `DiffSingerSingerTests` with the pitch check; the extension's side is B4). As planned:
   the spike ported into `Cantoria.Core/DiffSinger` as classes behind
   one `ISinger` (voice folder, speaker, provider): the voice and its modules, the phonemiser
   per the voice's language (Japanese first — kana morae to the dictionary's graphemes, kana or
   romaji; English and others through `dsdict-<lang>.yaml`), the linguistic and duration models
   for phoneme timing (a melisma note is an extra note of its word, done in the spike), the
   pitch model (or a plain curve from the notes when the voice has none), variance where present
   (untested in the spike: TIGER has none — test with a voice that has `dsvariance` first),
   acoustic, vocoder. `breath` becomes the voice's `AP` phoneme in the gap where its dictionary
   has one, else a rest. A net: a rendered phrase's pitch per note within half a semitone of the
   score (the spike's `analyze`).
3. **B3 — providers**: *DirectML done 2026-11-08* (0.4.0; Lily# session 1139): the Windows
   program is built on the DirectML package of ONNX Runtime, `Provider` is `Auto` (DirectML
   where there is a DirectX 12 device, else the CPU, with the reason said), `Cpu` (`--cpu`,
   `cantoria.general.useGPU` off) or `DirectML`; `design.md` §3.2. CUDA is not planned (the user's CUDA
   and cuDNN, hundreds of megabytes); CoreML waits for a macOS build (B5), where the standard
   package already carries it.
4. **B4 — `serve` and the extension**: *done 2026-11-08* (0.3.0): both engines resident in
   `serve`; the extension's `cantoria.voicesFolder` (`cantoria.diffsinger.voicesFolder` since 0.6.0) (and **Choose Voices Folder…**) beside
   `neutrinoFolder`, the voices list and the picker show both engines, either engine alone is a
   complete setup.
5. **B5 — platform builds**: *built 2026-11-08* (0.4.0; Lily# session 1140): `linux-x64` and
   `osx-arm64` published self-contained beside `win-x64`, one VSIX per target
   (`tools/pack-extension.ps1`), the execute bit restored by the extension, NEUTRINO told as
   Windows-only off Windows, `cantoria providers`; `.github/workflows/ci.yml` builds, tests and
   runs the program on the three platforms. ⚠️ Not yet heard on Linux or macOS: the build
   machine is Windows, and CI has no voice to sing with (every voice is its author's) — the
   first Linux or macOS phrase is the owner's, or whoever runs the VSIX there. CoreML is
   appended on request (`--provider coreml`), not by `auto`, until it has been heard.
   **Since 2026-11-28** CI can sing on macOS: Qixuan is fetchable, so `mac.yml` sings it on the
   runner on the CPU and through CoreML in several settings and keeps the WAVs (the owner has
   no Mac; the aim is the best run a Mac allows). After three runs (design §3.2): `auto` takes
   CoreML on macOS for the vocoder alone (5–7× faster there than ONNX Runtime's CPU; the
   duration and acoustic models fail as an ML Program and are no faster as a NeuralNetwork).
   The owner heard no difference between the CPU's and CoreML's vocoder (2026-11-28). Still
   open: a real Mac's GPU and Neural Engine (the
   runner has neither), which would show whether ALL or another compute-unit setting is best.

*Done when* the same score sings through `neutrino/…` and `diffsinger/…` by changing the voice
setting (done), and through `diffsinger/…` on Linux or macOS with no GPU (the build ships; the
hearing is open).

## C. Languages

Phonemisation is the backend's; the caller sends the text as sung and the language.

- Japanese: kana (now); romaji → kana in the Japanese phonemiser so every caller gets it;
  kanji is the caller's to read (Lily# attaches a reading to the syllable).
- Through DiffSinger voices: English, Chinese (Han characters by the word they stand in, across
  notes, from phrase-pinyin-data, else alone; or pinyin) and Korean (Hangul, a final consonant
  carried to a following vowel in the same note or the next one sung on from it, *done
  2026-11-21*; "sung on" is a hyphen, or no rest and no breath between, as Lily# parts a Korean
  word's syllables with spaces), and others as their dictionaries allow; the contract's
  `language` picks the dictionary; a final meeting a consonant changes by the standard
  pronunciation's rules (nasalisation 밥만 밤만, aspiration 축하 추카, ㄹ to ㄴ 십리 심니, ㄴㄹ to
  ㄹㄹ 신라 실라, tensing after ㄱ ㄷ ㅂ 학교 학꾜; *done 2026-11-21*); a mismatch is one
  sentence back. Not done: the tensing and the ㄴ a word has of its own (발병 발뼝, 앉고 안꼬,
  꽃잎 꼰닙); telling a word from an ending that looks the same (이름, 아래 are read as
  endings: 꽃 아래 sings 꼬차래, not 꼬다래); and a Mandarin word the table lacks. A final goes on
  as said at a word's end before any syllable not in `KoreanPhonemizer.Endings` (꽃 위 꼬뒤).
- An optional per-note `phonemes` override in the contract for what a dictionary gets wrong
  (stress, an unusual split, the Korean changes a word has of its own). Older engines ignore
  unknown fields already. *Done 2026-11-21*: the voice's symbols parted by spaces, the language
  prefix optional, sung by DiffSinger voices; a symbol a model lacks is refused naming the note
  as `NoSoundFor` does. NEUTRINO and VOICEVOX read the lyric.

## D. Expression hints

Optional fields on a note or a span, mapped by each backend to what it understands and
ignored otherwise: loudness (0..1, from dynamics), legato (from slurs), vibrato depth/rate,
a pitch-bend curve. The contract stays small; nothing here is required.

Where it stands (2026-11-21): loudness is `level`/`levelEnd`, applied to what was sung;
vibrato is `vibrato`/`vibratoRate` (a trial, DiffSinger); a voice's own inputs are `sing` and
`singTo`; the pitch bend is `bend`, points of (seconds from the note's start, cents), smooth
between them and nothing outside the note (a trial, DiffSinger; `Bend.cs`; the owner heard it
sing smoothly, 2026-11-28). Not done: legato
from slurs. Looked into 2026-11-21 and left: the voices have no input for it (TIGER's and
Nishiren's pitch models take `expr` and `note_rest`, no glide; `expr` is already `sing`), so it
could only be shorter consonants into the next note (as OpenUtau's velocity) and no gap - the
gap is the caller's already, and notes that touch are sung joined. And a slur in a song is
almost always a melisma, which Lily# sends as melisma notes: a slur across syllables would
seldom reach Cantoria. Taken up again if a score asks for it.

## E. More backends

In the order their value against their cost looks today:

| Backend | How | Languages | Notes |
|---|---|---|---|
| `voicevox` | invoked (local HTTP server, song mode) | ja | free, popular; verify the song endpoints and the terms |
| `sinsy` | in-process (thin native shim) | ja | **done 2026-11-28** (design §3.4): BSD, HMM, no GPU, the fallback that always sings; its voice NIT SONG070 F001 offered for download |
| `utau` | in-process (WORLD resampler as OpenUtau's worldline, MIT) | ja, en, zh, ko, … (per bank) | **done 2026-11-28** (design §3.5): CPU, thousands of free banks; Japanese VCV and CV banks the user installs; next CVVC and English, and offering a bank ([utau-voices-2026-11-28.md](utau-voices-2026-11-28.md)) |
| `cevio` | COM, Windows | ja, en | commercial; on request |
| `acestudio` | invoked (its local MCP server / `acestudio-cli`, the app running) | 8 | commercial (subscription, renders mostly in the cloud on credits); on request, and not before its agent access leaves "experimental" |
| `guide` | in-process, no model (vowel/formant synthesis) | any (vowels) | zero setup; a pitch guide for rehearsal; worth shipping only if it sounds acceptable |

ACE Studio was "no external API" until it shipped *External Agent Access* (seen 2026-11-28,
[docs](https://docs.acestudio.ai/ai-tools/ace-studio-mcp-server)): a local MCP server and
`acestudio-cli` through which an agent edits tracks, notes and lyrics in the open app and exports
WAV. It drives the GUI rather than taking a score and returning audio, and its docs warn that
commands may change between updates.

Not planned:

- Engines with no external API (Synthesizer V, VOCALOID).
- Engines that need a Python runtime as a product dependency. NNSVS (looked at 2026-11-28) is one:
  PyTorch at inference, no ONNX export; its only published models (trained on NIT SONG070) are
  "only permitted for research purpose"; no commit since 2023-10. Its one opening, Sinsy-style
  labels, Cantoria already makes in the sinsy shim; exporting its models to ONNX ourselves would
  pay only for a voice that exists solely as an NNSVS/ENUNU model.
- Any voice conversion.
- Instruments. Cantoria sings; neural instruments (MIDI to a played performance) are a different
  product. What exists, for if that changes: [instruments-2026-11-28.md](instruments-2026-11-28.md).

## F. A voice on every machine

Cantoria ships no voice. The extension offers to **download** one whose terms allow it, shows
those terms, and installs it into the voices folder; the Setup page lists each installed
voice's engine and licence. Which voice: research, licence first. Until one is found, Setup
points at where voices are published and what their terms say.

*Done when* a fresh machine can sing within ten minutes of installing the extension.

Research 2026-11-21: [voices-2026-11-21.md](voices-2026-11-21.md). The best fit found is the
DiffSinger voice Qixuan (zh, ja, en; its terms allow redistribution, songs for money, and new
inference programs) with OpenVPI's pc_nsf_hifigan vocoder (CC BY-NC-SA 4.0, integration allowed).
The owner heard it sing all three languages well (2026-11-21). Built the same day: `VoiceOffers`
(Core: the offer, its terms in points, its files pinned by SHA-256; fetched whole or not at all),
`cantoria offers` / `cantoria fetch`, and the extension's **Download a Voice…**, the first button
where it cannot sing. A voice and the vocoder it names unpacked side by side sing with nothing
set (`DiffSingerOptions.Vocoder()`). The fetch from GitHub and unpacking took 15 s here. The owner
ran the command inside VS Code and it worked (2026-11-26); it shipped in 0.6.0 (2026-11-27).
Not yet seen: the extension installed from the Marketplace on a machine with nothing set up
(the *done when*).

## G. For other callers

The CLI and the extension API are the public surface. A notation program that is not a VS
Code extension uses `cantoria serve` (JSON lines) or `cantoria sing`; a NuGet package of
`Cantoria.Core` when someone asks for in-process use. Nothing of Lily# is needed.
