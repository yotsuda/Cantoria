// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

// The extension's pure half: the score's shape, the key a rendered voice is named by, the lines
// of `cantoria serve`'s wire, where the program and the voices are looked for. No vscode, no
// process here — test/core.test.ts drives it under node.

import { createHash } from 'crypto';
import { diffSingerGender } from './diffSingerGenders';
import { voicevoxGender } from './voicevoxGenders';

/** One sung note (the README's score): seconds, MIDI pitch, the syllable as pronounced. */
export interface CantoriaNote {
    start: number;
    duration: number;
    pitch: number;
    lyric?: string;
    melisma?: boolean;
    breath?: boolean;
    /** The note's loudness as a factor on the sung audio (a score's dynamics); absent is 1. */
    level?: number;
    /** The factor at the note's end, for a swell across it; absent is `level`. */
    levelEnd?: number;
    /** An audible breath between this note and the next (a breath mark), where a rest is only silence. */
    inhale?: boolean;
    /** The next syllable is of the same word (`Twin- kle`): an English voice looks up the whole word. */
    hyphen?: boolean;
    /** A vibrato written on the note: its swing each way in cents, and its swings a second
     *  (a trial; a DiffSinger voice sings it). */
    vibrato?: number;
    vibratoRate?: number;
    /** Settings of how the voice sings that begin at this note and hold until the next written
     *  for the same name, as a dynamic does: a number, or `"default"` for the score's own value. */
    sing?: Record<string, number | string>;
    /** Settings ARRIVED at with this note: reached at its start, gliding from where the value
     *  before was written. For a setting whose scope is `curve`. */
    singTo?: Record<string, number | string>;
    /** What the note sings, in the voice's own phoneme symbols parted by spaces (`"pp y eo NG"`),
     *  for what the dictionary or the reading rules get wrong. A DiffSinger voice sings it; the
     *  other engines read the lyric. */
    phonemes?: string;
    /** A pitch bend (a trial): points `[seconds from the note's start, cents]` in time order,
     *  smooth between them, held before the first and after the last, nothing outside the note.
     *  A DiffSinger voice sings it. */
    bend?: [number, number][];
}

/** The score a caller hands `sing`: notes in seconds; the sample rate and language optional. */
export interface CantoriaScore {
    sampleRate?: number;
    language?: string;
    /** How the voice sings the whole score, by the names the voice takes (`parameters(voice)`): a
     *  number, or a word. A name the voice does not take is not sung, and said in the answer's `notes`. */
    sing?: Record<string, number | string>;
    notes: CantoriaNote[];
}

/** The engines this extension sings through; the first is what a bare voice name means. */
export const ENGINES = ['neutrino', 'diffsinger', 'voicevox', 'sinsy', 'utau'] as const;
export type EngineName = typeof ENGINES[number];

/** A voice as the API names it: `engine/name`, e.g. `neutrino/MERROW` — the form `sing`'s
 *  `voice`, the default-voice settings and `status().voice` take, so a second engine's voice
 *  needs no new setting. */
export interface VoiceEntry {
    /** `engine/name`. */
    id: string;
    engine: EngineName;
    /** The engine's own name for the voice: for NEUTRINO, its folder under `model\`; for DiffSinger, its folder under the voices folder. */
    name: string;
    /** What the voice calls itself (NEUTRINO's `info.toml` speaker name, a DiffSinger voice's `character.yaml` name), else `name`. */
    label: string;
    /** The language it sings, as a BCP-47 tag where known (`ja`); the first of `languages` when it has several. */
    language?: string;
    /** Every language it sings, where it says (a DiffSinger voice's dictionaries the engine can read). */
    languages?: string[];
    /** `male` or `female`, where the voice says (NEUTRINO's `info.toml`). */
    gender?: string;
    /** The terms it is used under, where the voice or its engine states them; a NEUTRINO voice
     *  leaves it to NEUTRINO's agreement and says nothing here. */
    licence?: string;
}

/** `engine/name`. */
export function voiceId(engine: string, name: string): string { return `${engine}/${name}`; }

/** Whether a voice says it sings `language`. */
export function singsLanguage(voice: Pick<VoiceEntry, 'language' | 'languages'>, language: string): boolean {
    return voice.languages?.includes(language) ?? voice.language === language;
}

/** The first voice listed that says it is `gender` and sings `language` (the same one every time,
 *  so a score sounds alike from one playing to the next). A voice that does not say is not guessed at. */
export function firstOfGender(voices: readonly Listed[], gender: string, language?: string): string | undefined {
    return voices.find(v => v.gender === gender && (!language || singsLanguage(v, language)))?.id;
}

export type VoiceGender = 'female' | 'male';

/** The settings `cantoria.general.defaultFemaleVoice` and `cantoria.general.defaultMaleVoice`; '' is not set. */
export type DefaultVoices = Readonly<Record<VoiceGender, string>>;

type Listed = Pick<VoiceEntry, 'id' | 'gender' | 'language' | 'languages'>;

/** The gender a word of a score's `singer` says, or undefined when it says none. */
export function genderOfWord(word: string): VoiceGender | undefined {
    if (['female', 'soprano', 'mezzosoprano', 'alto', 'contralto'].includes(word)) { return 'female'; }
    return ['male', 'tenor', 'baritone', 'bass'].includes(word) ? 'male' : undefined;
}

function normalVoice(text: string): string { const v = splitVoiceId(text); return voiceId(v.engine, v.name); }

/**
 * The default voice of a gender on this machine: the setting's, else the first installed voice that
 * says it is that gender and sings `language`. With none, the other gender's sings, and a sentence
 * says so. A missing voice never stops the music.
 */
export function defaultVoiceFor(voices: readonly Listed[], defaults: DefaultVoices, gender: VoiceGender, language?: string): { voice: string; note?: string } {
    const installed = (g: VoiceGender) => {
        const written = defaults[g].trim();
        const voice = written ? normalVoice(written) : undefined;
        return voice && voices.some(v => v.id === voice) ? voice : undefined;
    };
    const own = installed(gender) ?? firstOfGender(voices, gender, language);
    const written = defaults[gender].trim();
    if (own) {
        return written && own !== normalVoice(written) ? { voice: own, note: `${normalVoice(written)} is not installed; singing with ${own}` } : { voice: own };
    }
    const other: VoiceGender = gender === 'male' ? 'female' : 'male';
    const spare = installed(other) ?? firstOfGender(voices, other, language)
        ?? voices.find(v => !language || !v.language || singsLanguage(v, language))?.id ?? voices[0]?.id ?? normalVoice('');
    return { voice: spare, note: `no installed voice for these words says it is ${gender}; singing with ${spare}` };
}

/**
 * The voice a score's `singer` string comes to on this machine (Lily#'s `singer "…"`): the voice it
 * names when that is installed; else the default voice of the gender it says, or of `options.gender`
 * (what the part sounds like, the score's reader says), with a sentence when it was not the one asked for.
 */
export function resolveSinger(written: string, voices: readonly Listed[], defaults: DefaultVoices,
    options?: { language?: string; gender?: string }): { voice: string; note?: string } {
    const asked = written.trim();
    const said = genderOfWord(asked);
    const fallback = defaultVoiceFor(voices, defaults, said ?? (options?.gender === 'male' ? 'male' : 'female'), options?.language);
    if (asked.includes('/')) {
        const voice = normalVoice(asked);
        return voices.some(v => v.id === voice) ? { voice } : { voice: fallback.voice, note: `${voice} is not installed; singing with ${fallback.voice}` };
    }
    if (!asked || said) { return fallback; }
    return { voice: fallback.voice, note: `the singer "${asked}" names no voice; singing with ${fallback.voice}` };
}

/** Why `voice` cannot sing words in `language`, or undefined — a voice that does not say what it sings is let try. */
export function languageProblem(voice: Pick<VoiceEntry, 'id' | 'language' | 'languages'> | undefined, language: string | undefined): string | undefined {
    return voice?.language && language && !singsLanguage(voice, language)
        ? `${voice.id} sings ${(voice.languages ?? [voice.language]).join(', ')}, and these words are ${language}` : undefined;
}

/** The engine and the name a voice setting or option means: `neutrino/MERROW`; a bare `MERROW`
 *  is the first engine's; empty is its default voice. The engine is not checked here. */
export function splitVoiceId(text: string | undefined): { engine: string; name: string } {
    const t = (text ?? '').trim();
    const slash = t.indexOf('/');
    if (slash < 0) { return { engine: ENGINES[0], name: t || 'MERROW' }; }
    return { engine: t.slice(0, slash).trim().toLowerCase() || ENGINES[0], name: t.slice(slash + 1).trim() || 'MERROW' };
}

/** What a NEUTRINO voice's `info.toml` says of its speaker: `[speaker] name = "Merrow"` and
 *  `language = "Japanese"`, `gender = "female"`; any missing when the file does not say. */
export function speakerOf(toml: string): { name?: string; language?: string; gender?: string } {
    const section = /^\s*\[speaker\]\s*$([\s\S]*?)(?=^\s*\[|(?![\s\S]))/m.exec(toml)?.[1] ?? '';
    const value = (key: string) => new RegExp(`^\\s*${key}\\s*=\\s*"([^"]*)"`, 'm').exec(section)?.[1]?.trim() || undefined;
    return { name: value('name'), language: value('language'), gender: value('gender') };
}

const LANGUAGE_TAGS: Record<string, string> = { japanese: 'ja', english: 'en', chinese: 'zh', mandarin: 'zh', korean: 'ko' };

/** A language as a BCP-47 tag: a name the voices write (`Japanese`), or a tag already (`ja`, `en-US`); undefined otherwise. */
export function languageTag(name: string | undefined): string | undefined {
    const n = (name ?? '').trim();
    if (!n) { return undefined; }
    return LANGUAGE_TAGS[n.toLowerCase()] ?? (/^[a-z]{2,3}(-[A-Za-z0-9]{2,8})*$/.test(n) ? n : undefined);
}

/** The voices under a NEUTRINO folder as the API lists them: voicesIn, each read for its speaker. */
export function voiceEntriesIn(folder: string, listDirs: (dir: string) => string[], exists: (p: string) => boolean,
    readText: (p: string) => string | undefined, join: (...parts: string[]) => string): VoiceEntry[] {
    return voicesIn(folder, listDirs, exists, join).map(name => {
        const info = readText(join(folder, 'model', name, 'info.toml'));
        const speaker = info ? speakerOf(info) : {};
        const entry: VoiceEntry = { id: voiceId('neutrino', name), engine: 'neutrino', name, label: speaker.name || name };
        const language = languageTag(speaker.language);
        if (language) { entry.language = language; }
        if (speaker.gender) { entry.gender = speaker.gender.toLowerCase(); }
        return entry;
    });
}

/** The DiffSinger voices under a folder: its subfolders holding a `dsconfig.yaml` (as the engine lists them). */
export function diffSingerVoicesIn(folder: string, listDirs: (dir: string) => string[], exists: (p: string) => boolean,
    join: (...parts: string[]) => string): string[] {
    if (!folder || !exists(folder)) { return []; }
    return listDirs(folder).filter(name => exists(join(folder, name, 'dsconfig.yaml'))).sort();
}

/** A voice one folder too deep: `inner` (holding the `dsconfig.yaml`) inside `outer`, a subfolder of the voices folder. */
export interface VoiceTooDeep { outer: string; inner: string }

/**
 * The voices one folder too deep under the voices folder: a subfolder with no `dsconfig.yaml` of
 * its own whose own subfolders hold one. A voice's zip mostly holds a folder of its own, and
 * Windows' "Extract All" unpacks it into a folder named after the zip: `voices\MyVoice_v1.0\MyVoice\dsconfig.yaml`,
 * which is listed as no voice (2026-11-26). Not read where it is: `diffsinger/A/B` already names
 * voice A's speaker B, so the voice is moved up instead (`moveVoiceUp`).
 */
export function voicesTooDeep(folder: string, listDirs: (dir: string) => string[], exists: (p: string) => boolean,
    join: (...parts: string[]) => string): VoiceTooDeep[] {
    if (!folder || !exists(folder)) { return []; }
    return listDirs(folder).filter(outer => !outer.startsWith('.') && !exists(join(folder, outer, 'dsconfig.yaml'))).sort()
        .flatMap(outer => diffSingerVoicesIn(join(folder, outer), listDirs, exists, join).map(inner => ({ outer, inner })));
}

/** The file operations `moveVoiceUp` needs (Node's fs, or a test's). */
export interface MoveOps {
    exists(p: string): boolean;
    rename(from: string, to: string): void;
    /** The names in a folder, files and folders. */
    entries(dir: string): string[];
    removeEmptyFolder(dir: string): void;
}

/**
 * Moves a voice found one folder too deep up into the voices folder: `voices\outer\inner` becomes
 * `voices\inner`, and `outer` is removed when nothing else is left in it (a readme beside the voice
 * keeps it). Through a hidden name first, so that `MyVoice\MyVoice` comes out as `MyVoice`.
 * Answers the voice's folder name, or throws, the voice left where it was, when that name is taken.
 */
export function moveVoiceUp(folder: string, deep: VoiceTooDeep, ops: MoveOps, join: (...parts: string[]) => string): string {
    const from = join(folder, deep.outer, deep.inner);
    const target = join(folder, deep.inner);
    if (deep.outer !== deep.inner && ops.exists(target)) {
        throw new Error(`${target} is there already: rename one of the two`);
    }
    const passing = join(folder, `.${deep.inner}.moving`);
    ops.rename(from, passing);
    if (ops.entries(join(folder, deep.outer)).length === 0) { ops.removeEmptyFolder(join(folder, deep.outer)); }
    if (ops.exists(target)) {
        ops.rename(passing, from);
        throw new Error(`${target} holds other files beside the voice: move the voice out of it by hand, or rename it`);
    }
    ops.rename(passing, target);
    return deep.inner;
}

/** The lines that show where a DiffSinger voice goes, for a message: the voices folder, two voices in it, and the mistake. */
export function voicesFolderPicture(folder: string): string {
    return [
        `${folder}   ← the DiffSinger voices folder (only DiffSinger's: NEUTRINO and VOICEVOX keep their own voices)`,
        '    Qixuan\\dsconfig.yaml   →   diffsinger/Qixuan',
        '    MyVoice\\dsconfig.yaml   →   diffsinger/MyVoice',
        'Not one folder deeper, as "Extract All" leaves a zip that holds a folder of its own:',
        '    MyVoice_v1.0\\MyVoice\\dsconfig.yaml   (not found: Cantoria offers to move it up)',
    ].join('\n');
}

/** What a DiffSinger voice's `character.yaml` calls it: its `name:` line, unquoted; undefined when there is none. */
export function characterNameOf(yaml: string): string | undefined {
    const m = /^\s*name\s*:\s*(.+?)\s*$/m.exec(yaml);
    if (!m) { return undefined; }
    const v = m[1].replace(/^(["'])(.*)\1$/, '$2').trim();
    return v || undefined;
}

/** The speakers a voice's root `dsconfig.yaml` lists, by the last segment of each. */
export function diffSingerSpeakersOf(dsconfig: string): string[] {
    const block = /^speakers:[ \t]*\n((?:[ \t]*-[^\n]*(?:\n|$))+)/m.exec(dsconfig.replace(/\r/g, ''))?.[1] ?? '';
    return block.split('\n').map(l => l.replace(/^\s*-\s*/, '').replace(/["']/g, '').replace(/\s+#.*$/, '').trim()).filter(Boolean).map(s => s.split(/[/\\]/).pop()!);
}

/** What a voice's `character.yaml` calls each speaker: `subbanks` of `color` and `suffix`, by the suffix's last segment. */
function speakerColors(character: string | undefined): Map<string, string> {
    const colors = new Map<string, string>();
    for (const m of (character ?? '').matchAll(/color:\s*['"]?([^'",}\n]+?)['"]?\s*,\s*suffix:\s*['"]?([^'"}\s]+)/g)) {
        colors.set(m[2].split(/[/\\]/).pop()!, m[1].replace(/^\d+\s+/, '').trim());
    }
    return colors;
}

/** What a voice folder's `cantoria.yaml` says, as the program reads it (VoiceFile.Parse): `gender: female`
 *  or `male`, `languages: [ja, en]` (or `- ja` lines under it), quotes and `#` comments dropped. */
export function voiceFileOf(yaml: string | undefined): { gender?: 'female' | 'male'; languages?: string[] } {
    const values = new Map<string, string[]>();
    let list: string[] | undefined;
    const unquote = (v: string) => { v = v.trim(); return v.length >= 2 && (v[0] === '"' || v[0] === "'") && v[v.length - 1] === v[0] ? v.slice(1, -1).trim() : v; };
    for (const raw of (yaml ?? '').replace(/\r/g, '').split('\n')) {
        const line = raw.replace(/\s+#.*$|^\s*#.*$/, '').trimEnd();
        if (!line.trim()) { continue; }
        const item = /^\s*-\s*(.*)$/.exec(line);
        if (item) { list?.push(unquote(item[1])); continue; }
        list = undefined;
        const kv = /^([A-Za-z_][A-Za-z0-9_-]*)\s*:(.*)$/.exec(line);
        if (!kv) { continue; }
        const value = kv[2].trim();
        const items: string[] = [];
        values.set(kv[1].toLowerCase(), items);
        if (!value) { list = items; }
        else if (value.startsWith('[') && value.endsWith(']')) { items.push(...value.slice(1, -1).split(',').map(unquote).filter(Boolean)); }
        else { items.push(unquote(value)); }
    }
    const said: { gender?: 'female' | 'male'; languages?: string[] } = {};
    const g = values.get('gender');
    if (g?.length === 1 && ['female', 'male'].includes(g[0].toLowerCase())) { said.gender = g[0].toLowerCase() as 'female' | 'male'; }
    const languages = [...new Set((values.get('languages') ?? []).map(languageTag).filter((l): l is string => !!l).map(l => l.toLowerCase()))];
    if (languages.length > 0) { said.languages = languages; }
    return said;
}

/** The languages a voice sings, of those its engine can read for it: the ones its `cantoria.yaml` says,
 *  in its order, where it says any of them; else all of them (VoiceFile.LanguagesOf). */
export function voiceLanguagesOf(said: { languages?: string[] }, readable: string[]): string[] {
    const chosen = (said.languages ?? []).filter(l => readable.includes(l));
    return chosen.length > 0 ? chosen : readable;
}

/** The DiffSinger voices under a folder as the API lists them: the voices' folders, each read for its name,
 *  and after each voice its other speakers (`TIGER/tiger_disco`), the plain name being the first. */
export function diffSingerEntriesIn(folder: string, listDirs: (dir: string) => string[], exists: (p: string) => boolean,
    readText: (p: string) => string | undefined, join: (...parts: string[]) => string): VoiceEntry[] {
    return diffSingerVoicesIn(folder, listDirs, exists, join).flatMap(name => {
        const character = readText(join(folder, name, 'character.yaml'));
        const label = (character && characterNameOf(character)) || name;
        const entry: VoiceEntry = { id: voiceId('diffsinger', name), engine: 'diffsinger', name, label };
        // The voices sing what their dictionaries spell, in the languages the engine can read through them.
        // A voice's cantoria.yaml says its gender, and which of those languages it sings.
        const said = voiceFileOf(readText(join(folder, name, 'cantoria.yaml')));
        const languages = voiceLanguagesOf(said, ['ja', 'en', 'zh', 'ko'].filter(l => exists(join(folder, name, 'dsdur', `dsdict-${l}.yaml`))));
        if (languages.length > 0) { entry.language = languages[0]; entry.languages = languages; }
        const gender = said.gender ?? diffSingerGender(name);
        if (gender) { entry.gender = gender; }
        const colors = speakerColors(character);
        return [entry, ...diffSingerSpeakersOf(readText(join(folder, name, 'dsconfig.yaml')) ?? '').slice(1).map(speaker =>
            ({ ...entry, id: voiceId('diffsinger', `${name}/${speaker}`), name: `${name}/${speaker}`, label: `${label} (${colors.get(speaker) ?? speaker})` }))];
    });
}

/** Where the Sinsy voices are when the setting is empty, as the program has it: `~/Cantoria/Sinsy`. */
export function defaultSinsyFolder(home: string, join: (...parts: string[]) => string): string {
    return join(home, 'Cantoria', 'Sinsy');
}

/** The Sinsy voices in a folder, by name, as the program lists them (SinsyOptions.Voices): each
 *  `.htsvoice` in it or one folder down, by its file's name; the one in the folder itself, else the
 *  first folder's, of two of a name; sorted by UTF-16 code unit. */
export function sinsyVoicesIn(folder: string, listDirs: (dir: string) => string[], listFiles: (dir: string) => string[],
    exists: (p: string) => boolean, join: (...parts: string[]) => string): string[] {
    if (!folder || !exists(folder)) { return []; }
    const voices = (dir: string) => listFiles(dir).filter(f => f.endsWith('.htsvoice')).sort().map(f => f.slice(0, -'.htsvoice'.length));
    const names = new Set<string>(voices(folder));
    for (const dir of listDirs(folder).sort()) { for (const name of voices(join(folder, dir))) { names.add(name); } }
    return [...names].sort();
}

/** The Sinsy voices as the API lists them: Japanese, and male or female where the name says by the
 *  Nitech custom (`nitech_jp_song070_f001`: `_f` and a number, `_m` for a male singer). */
export function sinsyEntriesIn(folder: string, listDirs: (dir: string) => string[], listFiles: (dir: string) => string[],
    exists: (p: string) => boolean, join: (...parts: string[]) => string): VoiceEntry[] {
    return sinsyVoicesIn(folder, listDirs, listFiles, exists, join).map(name => {
        const g = /_([fm])\d+$/.exec(name)?.[1];
        return { id: voiceId('sinsy', name), engine: 'sinsy' as const, name, label: name, language: 'ja', ...(g ? { gender: g === 'f' ? 'female' : 'male' } : {}) };
    });
}

/** Where the UTAU voicebanks are when the setting is empty, as the program has it: `~/Cantoria/UTAU`. */
export function defaultUtauFolder(home: string, join: (...parts: string[]) => string): string {
    return join(home, 'Cantoria', 'UTAU');
}

/** The extension's settings the program reads from `cantoria.json` too: each `''` when not set. */
export interface ProgramSettings {
    neutrinoFolder: string; voicesFolder: string; vocoderFolder: string; sinsyFolder: string; utauFolder: string;
    voicevoxUrl: string; defaultFemale: string; defaultMale: string;
}

/** The folder of the program's `cantoria.json` (the program's `Engines.SettingsFolder`): `%APPDATA%\Cantoria` on
 *  Windows, named as the product as most folders there are (owner's decision 2026-12-02), `$XDG_CONFIG_HOME/cantoria`
 *  (else `~/.config/cantoria`) elsewhere, as a command's config is named there. */
export function programSettingsFolder(platform: string, env: Readonly<Record<string, string | undefined>>, home: string,
    join: (...parts: string[]) => string): string {
    return platform === 'win32'
        ? join(env.APPDATA ?? join(home, 'AppData', 'Roaming'), 'Cantoria')
        : join(env.XDG_CONFIG_HOME || join(home, '.config'), 'cantoria');
}

/** Of a folder's entries, the one that is `wanted` in other cases (`cantoria` for `Cantoria`), to be renamed to it;
 *  undefined when `wanted` is there as it is, or not at all. Windows reads either, and shows the name it was made with. */
export function otherCaseOf(names: readonly string[], wanted: string): string | undefined {
    if (names.includes(wanted)) { return undefined; }
    return names.find(n => n.toLowerCase() === wanted.toLowerCase());
}

/**
 * `cantoria.json` with the extension's settings written in (the program's `Engines.Configure` reads it), so that
 * the program run by itself — `cantoria voices`, by Lily#'s tools for another AI app — finds the voices the
 * extension does (Lily#'s request 2026-12-02: its voice list asked the program, and the folders were the
 * extension's settings alone). A setting that is set wins; one not set leaves what the file says, and the
 * file's other keys stay. The new text, or undefined when nothing changes — or when the file is not JSON
 * the extension can read, which it does not write over.
 */
export function programSettingsText(current: string | undefined, s: ProgramSettings): string | undefined {
    let json: Record<string, unknown>;
    try {
        const parsed: unknown = current === undefined || current.trim() === '' ? {} : JSON.parse(current);
        if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) { return undefined; }
        json = parsed as Record<string, unknown>;
    } catch {
        return undefined;
    }
    let changed = false;
    const put = (section: string, key: string, value: string) => {
        if (value.trim() === '') { return; }
        const old = json[section];
        const at = typeof old === 'object' && old !== null && !Array.isArray(old) ? old as Record<string, unknown> : {};
        if (at[key] === value) { return; }
        json[section] = { ...at, [key]: value };
        changed = true;
    };
    put('neutrino', 'folder', s.neutrinoFolder);
    put('diffsinger', 'voices', s.voicesFolder);
    put('diffsinger', 'vocoder', s.vocoderFolder);
    put('sinsy', 'voices', s.sinsyFolder);
    put('utau', 'voices', s.utauFolder);
    put('voicevox', 'url', s.voicevoxUrl === VOICEVOX_URL ? '' : s.voicevoxUrl);
    put('default', 'female', s.defaultFemale);
    put('default', 'male', s.defaultMale);
    return changed ? JSON.stringify(json, null, 2) + '\n' : undefined;
}

/** The UTAU voicebanks in a folder, by name, as the program lists them (UtauOptions.Voices): each
 *  folder in it with an `oto.ini` in it or in one of its folders (the name matched whatever its case),
 *  sorted by UTF-16 code unit. */
export function utauVoicesIn(folder: string, listDirs: (dir: string) => string[], listFiles: (dir: string) => string[],
    exists: (p: string) => boolean, join: (...parts: string[]) => string): string[] {
    if (!folder || !exists(folder)) { return []; }
    const hasOto = (dir: string) => listFiles(dir).some(f => f.toLowerCase() === 'oto.ini');
    return listDirs(folder).filter(d => hasOto(join(folder, d)) || listDirs(join(folder, d)).some(s => hasOto(join(folder, d, s)))).sort();
}

/** Why a folder chosen as the UTAU voicebanks folder cannot be it (Lily#'s request 6, 2026-12-03); none when it
 *  holds a voicebank. The likely slip is choosing a voicebank itself: one with its `oto.ini`, `character.txt` or
 *  `prefix.map` in it (its pitch folders would otherwise pass as voicebanks of their own), and the folder that
 *  holds it is named instead. */
export function utauFolderProblems(folder: string, listDirs: (dir: string) => string[], listFiles: (dir: string) => string[],
    exists: (p: string) => boolean, join: (...parts: string[]) => string, parent: (p: string) => string): string[] {
    const own = listFiles(folder).map(f => f.toLowerCase());
    if (['oto.ini', 'character.txt', 'prefix.map'].some(f => own.includes(f))) {
        return [`${folder} is a voicebank itself: choose the folder that holds it (${parent(folder)}), where each voicebank is a folder of its own`];
    }
    return utauVoicesIn(folder, listDirs, listFiles, exists, join).length > 0 ? []
        : [`no UTAU voicebank in ${folder} (a voicebank is a folder in it with an oto.ini, in that folder or one below it)`];
}

/** Bytes as text: UTF-8 where they decode as UTF-8 (a BOM dropped), else Shift_JIS, as UTAU writes. */
export function utauText(bytes: Uint8Array): string {
    try {
        return new TextDecoder('utf-8', { fatal: true, ignoreBOM: false }).decode(bytes);
    } catch {
        return new TextDecoder('shift_jis').decode(bytes);
    }
}

/** The aliases that say an UTAU voicebank sings English (UtauEnglishPhonemizer.Markers): an English
 *  CVVC bank's schwa or "cat" vowel from silence, or into it. */
export const UTAU_ENGLISH_MARKERS = ['- @', '@ -', '- {', '{ -'];

/** The aliases that say an UTAU voicebank is VCCV English (UtauVccvPhonemizer.Markers): the vowel of "and"
 *  from silence, a concatenating CV. */
export const UTAU_VCCV_MARKERS = ['-&', '_l&'];

/** The aliases that say an UTAU voicebank sings Korean (UtauKoreanPhonemizer.Markers): ㅓ and ㅡ from silence. */
export const UTAU_KOREAN_MARKERS = ['- eo', '- eu'];

/** The aliases that say an UTAU voicebank sings Mandarin (UtauChinesePhonemizer.Markers): zhi from silence, the
 *  final of zhi alone. */
export const UTAU_CHINESE_MARKERS = ['- zhi', 'h-i'];

/** The languages a voicebank of these aliases sings, as the program reads them (UtauVoicebank.LanguagesOf):
 *  `ja` where an alias is kana, `en` where one is an English marker, `ko` a Korean one, `zh` a Chinese one;
 *  `ja` where none. */
export function utauLanguagesOf(aliases: Iterable<string>): string[] {
    let kana = false, english = false, korean = false, chinese = false;
    for (const alias of aliases) {
        kana ||= /[ぁ-ヿ]/.test(alias);
        english ||= UTAU_ENGLISH_MARKERS.includes(alias) || UTAU_VCCV_MARKERS.includes(alias);
        korean ||= UTAU_KOREAN_MARKERS.includes(alias);
        chinese ||= UTAU_CHINESE_MARKERS.includes(alias);
    }
    const languages = [...(kana ? ['ja'] : []), ...(english ? ['en'] : []), ...(korean ? ['ko'] : []), ...(chinese ? ['zh'] : [])];
    return languages.length > 0 ? languages : ['ja'];
}

/** The aliases of every `oto.ini` in a voicebank, as the program reads them (UtauVoicebank.Load): its
 *  own, and those anywhere in its folders. */
export function utauAliasesIn(folder: string, listDirs: (dir: string) => string[], listFiles: (dir: string) => string[],
    join: (...parts: string[]) => string, readBytes: (p: string) => Uint8Array | undefined): string[] {
    const aliases: string[] = [];
    const read = (dir: string, deep: boolean) => {
        for (const f of listFiles(dir).filter(f => f.toLowerCase() === 'oto.ini')) {
            const bytes = readBytes(join(dir, f));
            for (const line of bytes ? utauText(bytes).split('\n') : []) {
                // An empty alias is the file's name without its extension.
                const m = /^([^=]+)=([^,\r]*)/.exec(line);
                if (m) { aliases.push(m[2].trim() || m[1].trim().replace(/^.*[\\/]/, '').replace(/\.[^.]*$/, '')); }
            }
        }
        if (deep) { for (const d of listDirs(dir)) { read(join(dir, d), true); } }
    };
    read(folder, false);
    for (const d of listDirs(folder)) { read(join(folder, d), true); }
    return aliases;
}

/** The UTAU voicebanks as the API lists them (VoiceEntries.Utau): each singing the languages its aliases
 *  say (`utauLanguagesOf`), by the `name=` of its `character.txt` where it has one. */
export function utauEntriesIn(folder: string, listDirs: (dir: string) => string[], listFiles: (dir: string) => string[],
    exists: (p: string) => boolean, join: (...parts: string[]) => string, readBytes: (p: string) => Uint8Array | undefined): VoiceEntry[] {
    return utauVoicesIn(folder, listDirs, listFiles, exists, join).map(name => {
        const bytes = readBytes(join(folder, name, 'character.txt'));
        const label = bytes ? utauText(bytes).split('\n').map(l => l.replace(/\r$/, '')).find(l => l.toLowerCase().startsWith('name='))?.slice(5).trim() : undefined;
        const yaml = readBytes(join(folder, name, 'cantoria.yaml'));
        const said = voiceFileOf(yaml ? new TextDecoder('utf-8').decode(yaml) : undefined);
        const languages = voiceLanguagesOf(said, utauLanguagesOf(utauAliasesIn(join(folder, name), listDirs, listFiles, join, readBytes)));
        return { id: voiceId('utau', name), engine: 'utau' as const, name, label: label || name, language: languages[0], languages, ...(said.gender ? { gender: said.gender } : {}) };
    });
}

/** Where VOICEVOX answers unless the setting says otherwise. */
export const VOICEVOX_URL = 'http://127.0.0.1:50021';

/** The port of an engine Cantoria starts: not VOICEVOX's own, which the user's VOICEVOX opens on. */
export const VOICEVOX_OWN_PORT = 50121;
export const VOICEVOX_OWN_URL = `http://127.0.0.1:${VOICEVOX_OWN_PORT}`;

/** The engine program under a VOICEVOX folder: an install's `vv-engine`, or the engine folder itself. */
export function voicevoxRunIn(folder: string, exists: (p: string) => boolean, join: (...parts: string[]) => string): string | undefined {
    return [join(folder, 'vv-engine', 'run.exe'), join(folder, 'run.exe'), join(folder, 'vv-engine', 'run'), join(folder, 'run')].find(exists);
}

/** What "Find Engines on This Computer" found: a folder for each setting it could fill. */
export interface FoundEngines { voicevoxFolder?: string; diffsingerVoicesFolder?: string; diffsingerVocoderFolder?: string; utauVoicesFolder?: string }

/**
 * The engines that stand where their own programs put them (owner's request 2026-11-18: one step
 * less on the way to a first voice), so that no folder has to be looked for:
 * - VOICEVOX: the installer's folder, whose engine is `vv-engine` (its README: "Windows でインストール先を
 *   変更していない場合は %LOCALAPPDATA%/Programs/VOICEVOX/vv-engine/run.exe"; a Mac's is under the app's
 *   `Contents/Resources`), and — the installer that downloads the engine at first launch, 0.26 —
 *   a folder of its user data's `vvpp-engines` (its main.ts: `path.join(app.getPath("userData"),
 *   "vvpp-engines")`; user data is the platform's application data, `voicevox`).
 * - DiffSinger: OpenUtau's `Singers` (its PathManager: Documents\OpenUtau on Windows once installed,
 *   ~/Library/OpenUtau on a Mac, $XDG_DATA_HOME or ~/.local/share/OpenUtau on Linux), where it
 *   holds a DiffSinger voice; and a vocoder among its `Dependencies`.
 * - UTAU: the same `Singers`, where OpenUtau holds UTAU voicebanks too (a folder with an `oto.ini`,
 *   as utauVoicesIn lists them): one folder can be both, each engine reading only its own voices.
 *   SEEN 2026-11-18 with VOICEVOX.Web.Setup.0.26.3.exe: installed to %LOCALAPPDATA%\Programs\VOICEVOX
 *   with no vv-engine in it, and at its first start the engine came down to
 *   %APPDATA%\voicevox\vvpp-engines\VOICEVOX_Engine+<uuid>\run.exe (its manifest's command is
 *   run.exe); this function found that folder, and the engine started from it answered /singers.
 * NEUTRINO is unpacked wherever its user likes: it has no place to look in.
 * `home` is the user's folder; `env` the environment's variables that name the others.
 */
export function findEngines(platform: string, home: string, env: Record<string, string | undefined>,
    listDirs: (dir: string) => string[], exists: (p: string) => boolean, join: (...parts: string[]) => string,
    listFiles: (dir: string) => string[]): FoundEngines {
    const found: FoundEngines = {};
    const local = env.LOCALAPPDATA ?? join(home, 'AppData', 'Local'), roaming = env.APPDATA ?? join(home, 'AppData', 'Roaming');
    const installs = platform === 'win32' ? [join(local, 'Programs', 'VOICEVOX')]
        : platform === 'darwin' ? ['/Applications/VOICEVOX.app/Contents/Resources', join(home, 'Applications', 'VOICEVOX.app', 'Contents', 'Resources')]
        : [];
    const userData = platform === 'win32' ? join(roaming, 'voicevox')
        : platform === 'darwin' ? join(home, 'Library', 'Application Support', 'voicevox')
        : join(env.XDG_CONFIG_HOME ?? join(home, '.config'), 'voicevox');
    const downloaded = join(userData, 'vvpp-engines');
    found.voicevoxFolder = [...installs, ...listDirs(downloaded).sort().map(name => join(downloaded, name))]
        .find(folder => voicevoxRunIn(folder, exists, join) !== undefined);

    // Documents may be kept in OneDrive (seen 2026-11-18 on an installed OpenUtau: Program Files\OpenUtau
    // with its installed.txt, the data under OneDrive\Documents\OpenUtau): the environment names it.
    const documents = [join(home, 'Documents'), ...[env.OneDrive, env.OneDriveConsumer, env.OneDriveCommercial, join(home, 'OneDrive')]
        .filter((d): d is string => !!d).map(d => join(d, 'Documents'))];
    const openUtau = platform === 'win32' ? [...new Set(documents)].map(d => join(d, 'OpenUtau'))
        : platform === 'darwin' ? [join(home, 'Library', 'OpenUtau')]
        : [join(env.XDG_DATA_HOME ?? join(home, '.local', 'share'), 'OpenUtau')];
    found.diffsingerVoicesFolder = openUtau.map(data => join(data, 'Singers'))
        .find(singers => diffSingerVoicesIn(singers, listDirs, exists, join).length > 0);
    found.diffsingerVocoderFolder = openUtau.flatMap(data => listDirs(join(data, 'Dependencies')).sort().map(name => join(data, 'Dependencies', name)))
        .find(folder => exists(join(folder, 'vocoder.yaml')));
    found.utauVoicesFolder = openUtau.map(data => join(data, 'Singers'))
        .find(singers => utauVoicesIn(singers, listDirs, listFiles, exists, join).length > 0);
    for (const key of Object.keys(found) as (keyof FoundEngines)[]) { if (found[key] === undefined) { delete found[key]; } }
    return found;
}

/** A voice the program can fetch from its authors (`cantoria offers --json`; roadmap F). */
export interface VoiceOffer { id: string; voice: string; engine?: string; title: string; languages: string[]; size: number; terms: string[]; termsUrl: string }

/** Where an offered voice goes when no DiffSinger voices folder is set: one of the user's own, easy to find, named for the engine (the owner's choice 2026-11-26: `~/Cantoria/voices` read as every engine's). Its vocoders go in it too, beside the voices. */
export function defaultVoicesFolder(home: string, join: (...parts: string[]) => string): string {
    return join(home, 'Cantoria', 'DiffSinger');
}

/** Where this machine runs DiffSinger (`cantoria providers --json`): its hardware GPUs (Windows), `DirectML`, `CoreML` (macOS: the vocoder) or `CPU`, and why the CPU. */
export interface ProvidersHere { gpus: string[]; auto: string; note?: string }

/** The engines that sing quickly on any CPU (Sinsy: an HMM voice, 7 s of song in 0.5 s); a DiffSinger voice is quick on a GPU only. */
const QUICK_ON_CPU = new Set(['sinsy']);
const LANGUAGE_NAMES: Record<string, string> = { ja: 'Japanese', en: 'English', zh: 'Chinese', ko: 'Korean' };

/** A line of Download a Voice's list: what it says of the offer, and whether it is the one recommended here. */
export interface OfferRow { offer: VoiceOffer; label: string; description: string; detail: string; recommended: boolean }

/**
 * Download a Voice's lines, the recommended one first (the owner asked, 2026-11-28): on a machine
 * where DiffSinger would sing on the CPU, a voice whose engine is quick there and sings the score's
 * language (`language`, when the caller knows it; Japanese is what Sinsy sings) is recommended, and
 * each line says how quickly it sings here. Where the machine is not known (`here` undefined), the
 * offers as they come, with nothing said of speed.
 */
export function offerRows(offers: VoiceOffer[], installed: Set<string>, here: ProvidersHere | undefined, language?: string): OfferRow[] {
    const engineOf = (o: VoiceOffer) => o.engine ?? o.voice.split('/')[0];
    const onCpu = here !== undefined && here.auto === 'CPU';
    const sings = (o: VoiceOffer) => !language || o.languages.includes(language);
    const recommended = onCpu ? offers.find(o => QUICK_ON_CPU.has(engineOf(o)) && sings(o)) : undefined;
    const speed = (o: VoiceOffer): string => {
        if (!here) { return ''; }
        if (QUICK_ON_CPU.has(engineOf(o))) { return 'quick on any computer'; }
        if (onCpu) { return 'slow here: no GPU'; }
        // macOS: CoreML takes the vocoder; the acoustic model, most of the time, stays on the CPU.
        if (here.auto === 'CoreML') { return 'on the CPU here, CoreML for its vocoder'; }
        return `on your GPU${here.gpus[0] ? ` (${here.gpus[0]})` : ''}`;
    };
    const fetched = 'Fetched for you from its author, once you agree to its terms';
    const rows = offers.map(o => ({
        offer: o,
        label: o === recommended ? `$(star-full) ${o.title}` : o.title,
        description: [o.languages.join(', '), `${Math.round(o.size / 1048576)} MB`, speed(o), installed.has(o.voice) ? 'installed' : ''].filter(Boolean).join(' · '),
        detail: o === recommended
            ? `Recommended here: this computer has no GPU for DiffSinger, and it sings ${(language ? [language] : o.languages).map(l => LANGUAGE_NAMES[l] ?? l).join(', ')} quickly on the CPU. ${fetched}`
            : fetched,
        recommended: o === recommended,
    }));
    return [...rows.filter(r => r.recommended), ...rows.filter(r => !r.recommended)];
}

/** What the user reads before an offered voice is fetched: what it is, how much, where to, and its terms. */
export function offerDetail(offer: VoiceOffer, folder: string): string {
    return [
        `${offer.title} sings ${offer.languages.join(', ')}. ${Math.round(offer.size / 1048576)} MB from its authors' own pages, into ${folder}.`,
        '',
        ...offer.terms.map(t => `• ${t}`),
    ].join('\n');
}

/** What a line of `cantoria fetch --json` says: the bytes received so far over every file
 *  (`received` holds each file's), or what was installed; undefined for a line that is neither. */
export function fetchLine(line: string, received: Map<string, number>): { received: number } | { installed: string; folders: string[] } | undefined {
    let message: { progress?: { folder: string; received: number }; installed?: string; folders?: string[] };
    try { message = JSON.parse(line); } catch { return undefined; }
    if (message.progress) {
        received.set(message.progress.folder, message.progress.received);
        return { received: [...received.values()].reduce((a, b) => a + b, 0) };
    }
    if (message.installed) { return { installed: message.installed, folders: message.folders ?? [] }; }
    return undefined;
}

/** Whether a score's `singer` calls for a VOICEVOX voice: it names one, or it names none and the
 *  default voice is one, or nothing else is installed. No `language`: no words are being sung. */
export function needsVoicevox(written: string, defaults: DefaultVoices, otherVoices: number, language: string | undefined): boolean {
    const asked = written.trim();
    if (asked.startsWith('voicevox/')) { return true; }
    if (!language || asked.includes('/')) { return false; }
    return otherVoices === 0 || [defaults.female, defaults.male].some(v => v.trim().startsWith('voicevox/'));
}

/** The singing styles of a running VOICEVOX (its `GET /singers`) as the API lists them. The credit
 *  VOICEVOX's terms ask of a published work is the voice's `licence`. */
export function voicevoxEntriesFrom(singers: unknown): VoiceEntry[] {
    if (!Array.isArray(singers)) { return []; }
    const entries: VoiceEntry[] = [];
    for (const singer of singers as { name?: string; styles?: { name?: string; type?: string }[] }[]) {
        for (const style of singer.styles ?? []) {
            if ((style.type !== 'sing' && style.type !== 'frame_decode') || !singer.name || !style.name) { continue; }
            const name = `${singer.name}-${style.name}`;
            const gender = voicevoxGender(singer.name);
            entries.push({ id: voiceId('voicevox', name), engine: 'voicevox', name, label: `${singer.name} (${style.name})`, language: 'ja', licence: `Credit "VOICEVOX:${singer.name}" and follow the character's terms`, ...(gender ? { gender } : {}) });
        }
    }
    return entries;
}

/** What a DiffSinger voices folder must be: a folder (its voices are listed; none is a warning, not an error). */
export function voicesFolderProblems(folder: string, exists: (p: string) => boolean): string[] {
    const f = folder.trim();
    if (!f) { return []; }
    return exists(f) ? [] : [`the DiffSinger voices folder does not exist: ${f}`];
}

/** What is wrong with a score's SHAPE, in words; empty when it can be sent. The engine checks
 *  the music (order, overlap, a lyric on every sung note) and answers in its own words. */
export function scoreProblems(score: unknown): string[] {
    const problems: string[] = [];
    if (!score || typeof score !== 'object') { return ['the score is not an object']; }
    const s = score as Partial<CantoriaScore>;
    if (!Array.isArray(s.notes)) { return ['the score has no "notes" array']; }
    if (s.notes.length === 0) { problems.push('the score has no notes'); }
    s.notes.forEach((n, i) => {
        if (!n || typeof n !== 'object') { problems.push(`note ${i} is not an object`); return; }
        for (const field of ['start', 'duration', 'pitch'] as const) {
            if (typeof n[field] !== 'number' || !Number.isFinite(n[field])) { problems.push(`note ${i}: "${field}" is not a number`); }
        }
        if (!n.melisma && (typeof n.lyric !== 'string' || n.lyric.length === 0)) { problems.push(`note ${i}: no lyric (write one, or mark the note melisma)`); }
    });
    return problems.slice(0, 8);
}

/** What a rendered voice is cached and named by: the voice (its `engine/name`) and the score's bytes. */
export function voiceKey(score: CantoriaScore, voice: string): string {
    return createHash('sha1').update(voice).update('\n').update(JSON.stringify(score)).digest('hex');
}

/**
 * One thing the engine says of a score, as data (docs/design.md, "What a singer says"): its `kind`
 * (a name that does not change; a caller shows the `message` of one it does not know), the `notes`
 * it is about by their place in the score's notes from 0 (all of them), its kind's fields, and the
 * sentence.
 */
export interface Said {
    kind: string;
    notes?: number[];
    message: string;
    [field: string]: unknown;
}

/** A failure to sing, with why as data (`problem`) beside its sentence. */
export class SingError extends Error {
    constructor(readonly problem: Said) { super(problem.message); }
}

/** One line of `cantoria serve`'s stdout. */
export interface ServeAnswer {
    ready?: boolean; backend?: string; voices?: string[];
    id?: string; wav?: string; duration?: number; sampleRate?: number; seconds?: number; error?: string;
    /** Where a DiffSinger voice's models ran: `DirectML` or `CPU` (0.4.0); absent for NEUTRINO. */
    provider?: string;
    /** The credit the voice's terms ask of a published work (`VoiceCredits`), where Cantoria has it written down. */
    credit?: string;
    /** What the singer has to say of the score it sang: a setting the voice does not take, a value
     *  brought within its range. Sentences for whoever wrote the score. */
    notes?: string[];
    /** The same as data (Lily#'s request 3): one a thing, with its kind, the notes it is about and its fields. */
    said?: Said[];
    /** Why the score was not sung, as data: beside `error`, whose sentence is its `message`. */
    problem?: Said;
    /** The answer to `{"command":"parameters","voice":…}`. */
    parameters?: SingParameter[];
    /** The answer to `{"command":"plan",…}`. Its `ready` is inside it: the first line's is the engine's own. */
    plan?: SingerPlan;
    /** How far a request is, a line a phrase sung: not an answer — the request's id is inside it,
     *  so a reader that knows only answers takes the line for none of its own. */
    progress?: { id: string } & SingProgress;
}

/** A setting a voice takes in a score's `sing`: its name; where it can change (`curve`: at any
 *  note, and it can glide; `phrase`: where a phrase ends; `voice`: once a score); what it does;
 *  and for a number the range that means something, the value that changes nothing, the unit. */
export interface SingParameter {
    name: string; scope: 'curve' | 'phrase' | 'voice'; what: string; min?: number; max?: number; default?: number; unit?: string;
    /** The value is a NAME, not a number (a support voice's); `values` lists the names that mean something. */
    word?: boolean; values?: string[];
}

/** What a score asks a singer for (`plan`): a voice by name — an `engine/name`, or a
 *  `singer` line's word — a gender alone, the words' language; each optional. `part` and
 *  `key` are the caller's own names for the line, given back as they came. */
export interface PlanAsk { part?: string; key?: string; voice?: string; gender?: string; language?: string }

/** Who sings what was asked: the installed voice (`engine/name`), with a `note` when it is not the
 *  one asked for; or `null`, and the `reason` in words a score's writer can act on, with `problem` beside
 *  it: the reason as data (`no-voice`, `not-installed`, `language`, `no-vocoder`, …; docs/design.md §4.1).
 *  `languages`: what that voice sings where it says; with no voice, what the installed voices sing between them. */
export interface PlannedSinger {
    part?: string; key?: string;
    asked: { voice?: string; gender?: string; language?: string };
    voice: string | null; note?: string; reason: string | null; problem?: Said; languages?: string[];
}

/** The answer of `plan`: `ready` when everything asked for has a singer. */
export interface SingerPlan { ready: boolean; singers: PlannedSinger[] }

/** One request for who would sing what is asked: the program resolves it (its SingerResolver, the
 *  rule's one home) over the voices it lists, with the default voices this extension holds.
 *  `voicevoxUrl`: where VOICEVOX answers; '' when it was asked and does not (the program then
 *  does not wait for it again); absent, the program asks where it always does. */
export function planLine(id: string, asked: readonly PlanAsk[], defaults: DefaultVoices, voicevoxUrl?: string): string {
    return JSON.stringify({ id, command: 'plan', asked, defaults: { female: defaults.female.trim(), male: defaults.male.trim() }, voicevoxUrl }) + '\n';
}

/** What `plan` is asked: the list a caller hands it, or a score — one voice, in its language
 *  (Japanese when it says none, as it is sung), by `options.voice` or `options.gender`. */
export function planAsked(score: CantoriaScore | { asked: readonly PlanAsk[] }, options?: { voice?: string; gender?: string }): PlanAsk[] {
    if ('asked' in score && Array.isArray(score.asked)) { return [...score.asked]; }
    return [{ ...(options?.voice ? { voice: options.voice } : {}), ...(options?.gender ? { gender: options.gender } : {}), language: (score as CantoriaScore).language ?? 'ja' }];
}

/** The plan when the program cannot be asked (it is not there, no engine is set up): no one sings, and why. */
export function planOfNoOne(asked: readonly PlanAsk[], reason: string): SingerPlan {
    return {
        ready: asked.length === 0,
        singers: asked.map(({ part, key, ...rest }) => ({ ...(part !== undefined ? { part } : {}), ...(key !== undefined ? { key } : {}), asked: rest, voice: null, reason, problem: { kind: 'failed', message: reason } })),
    };
}

/** One request for the settings a voice takes. */
export function parametersLine(id: string, voice: string): string {
    return JSON.stringify({ id, command: 'parameters', voice }) + '\n';
}

/** How far a score is while it is sung: the seconds of music to sing ANEW (phrases kept from an
 *  earlier sing are not in them) and how many are done. From 0 to `toSing`: full when the score is. */
export interface SingProgress { toSing: number; sung: number }

/** The answer a line holds, or null for a line that is not one. */
export function parseLine(line: string): ServeAnswer | null {
    const text = line.trim();
    if (!text.startsWith('{')) { return null; }
    try {
        const parsed: unknown = JSON.parse(text);
        return parsed && typeof parsed === 'object' ? parsed as ServeAnswer : null;
    } catch {
        return null;
    }
}

/** One request of `cantoria serve`'s stdin. */
export function requestLine(id: string, score: CantoriaScore, voice: string, output: string, voicevoxUrl?: string): string {
    return JSON.stringify({ id, score, voice, output, voicevoxUrl }) + '\n';
}

/** Lets go of request `id` at its next phrase. */
export function cancelLine(id: string): string {
    return JSON.stringify({ command: 'cancel', id }) + '\n';
}

/** The shutdown request. */
export const SHUTDOWN_LINE = '{"command":"shutdown"}\n';

/** The arguments of the resident engine: where the WAVs go, the GPU or not, the threads, the DiffSinger folders when set, the disk its renders may take. */
export function serveArgs(outDir: string, gpu: boolean, threads: number, voicesFolder = '', vocoderFolder = '', cacheSizeMB = 0, sinsyFolder = '', utauFolder = ''): string[] {
    const args = ['serve', '--out-dir', outDir, '--threads', String(Math.max(1, Math.floor(threads) || 1))];
    if (!gpu) { args.push('--cpu'); }
    if (voicesFolder.trim()) { args.push('--voices-dir', voicesFolder.trim()); }
    if (vocoderFolder.trim()) { args.push('--vocoder-dir', vocoderFolder.trim()); }
    if (cacheSizeMB > 0) { args.push('--cache-mb', String(Math.floor(cacheSizeMB))); }
    if (sinsyFolder.trim()) { args.push('--sinsy-dir', sinsyFolder.trim()); }
    if (utauFolder.trim()) { args.push('--utau-dir', utauFolder.trim()); }
    return args;
}

/** The bundled program's runtime identifier for this machine: `win-x64`, `osx-arm64`, …; undefined elsewhere. */
export function rid(platform: string, arch: string): string | undefined {
    const os = platform === 'win32' ? 'win' : platform === 'darwin' ? 'osx' : platform === 'linux' ? 'linux' : undefined;
    return os && (arch === 'x64' || arch === 'arm64') ? `${os}-${arch}` : undefined;
}

/** The VS Code platform target a runtime identifier's VSIX is published as (`win-x64` → `win32-x64`). */
export function vsixTarget(r: string): string {
    return r.replace(/^win-/, 'win32-').replace(/^osx-/, 'darwin-');
}

/** The sentence for a missing program: what this machine is, what this VSIX bundles (`bundled`:
 *  the folders under `bin/`), and which package to install instead — "Install from VSIX…" takes a
 *  package built for another platform without a word (2026-11-08: the darwin-arm64 one went onto
 *  a Windows machine, and nothing sang). */
export function missingProgramNote(platform: string, arch: string, bundled: string[]): string {
    const r = rid(platform, arch);
    const machine = `this machine is ${platform}-${arch}` + (r ? ` (${r})` : ', which no bundled build is made for');
    const has = bundled.length > 0 ? `this VSIX bundles ${bundled.join(', ')}` : 'this VSIX bundles no program';
    const fix = r && bundled.length > 0 && !bundled.includes(r)
        ? ` — it is the package for another platform; install cantoria-${vsixTarget(r)}-<version>.vsix`
        : r ? ` — install the ${vsixTarget(r)} package` : '';
    return `the cantoria program was not found: ${machine}, ${has}${fix} (developers set cantoria.developer.program)`;
}

/** Where the `cantoria` program is looked for, in order: the setting (a developer's build), the
 *  one bundled under `bin/<rid>/`, then the bare name on the PATH. */
export function programCandidates(platform: string, arch: string, extensionPath: string, setting: string | undefined,
    join: (...parts: string[]) => string): string[] {
    const list: string[] = [];
    const own = (setting ?? '').trim();
    if (own) { list.push(own); }
    const r = rid(platform, arch);
    const exe = platform === 'win32' ? 'cantoria.exe' : 'cantoria';
    if (r) { list.push(join(extensionPath, 'bin', r, exe)); }
    list.push(exe);
    return list;
}

/** The voices installed under NEUTRINO's folder: the folders of `model/` that hold an `info.toml`
 *  (as the engine lists them). */
export function voicesIn(folder: string, listDirs: (dir: string) => string[], exists: (p: string) => boolean,
    join: (...parts: string[]) => string): string[] {
    const model = join(folder, 'model');
    if (!exists(model)) { return []; }
    return listDirs(model).filter(name => exists(join(model, name, 'info.toml'))).sort();
}

/** What a NEUTRINO folder must hold to be one; an empty setting is no problem of its own (another engine may be set up).
 *  NEUTRINO runs on Windows only: a folder set elsewhere is told so instead of being searched. */
export function neutrinoFolderProblems(folder: string, exists: (p: string) => boolean, join: (...parts: string[]) => string,
    platform: string = 'win32'): string[] {
    const f = folder.trim();
    if (!f) { return []; }
    if (platform !== 'win32') { return ['NEUTRINO runs on Windows only: leave the NEUTRINO folder empty here and set up a DiffSinger voices folder']; }
    const problems: string[] = [];
    if (!exists(f)) { return [`the NEUTRINO folder does not exist: ${f}`]; }
    // Either package (the engine's NeutrinoOptions.Validate): the one with the tuning tool has the
    // server and its client, the plain one neutrino.exe alone, which sings without a server.
    const has = (name: string) => exists(join(f, 'bin', name));
    if (!(has('neutrino_server.exe') && has('neutrino_client.exe')) && !has('neutrino.exe')) {
        return [`not a NEUTRINO (Tau v3.2+) folder: neither bin\\neutrino_server.exe with bin\\neutrino_client.exe nor bin\\neutrino.exe is under ${f}`];
    }
    for (const file of [['bin', 'musicXMLtoLabel.exe'], ['settings', 'dic']]) {
        if (!exists(join(f, ...file))) { problems.push(`not a NEUTRINO (Tau v3.2+) folder: ${file.join('\\')} is missing under ${f}`); break; }
    }
    return problems;
}
