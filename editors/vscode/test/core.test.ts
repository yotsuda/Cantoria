// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

import { describe, it } from 'node:test';
import * as assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import {
    MoveOps, moveVoiceUp, voicesTooDeep, voicesFolderPicture,
    ENGINES, characterNameOf, diffSingerEntriesIn, diffSingerSpeakersOf, diffSingerVoicesIn, languageProblem, languageTag, missingProgramNote, neutrinoFolderProblems, parseLine, programCandidates,
    planAsked, planLine, planOfNoOne,
    cancelLine, defaultVoiceFor, firstOfGender, genderOfWord, requestLine, resolveSinger, rid, scoreProblems, serveArgs, speakerOf, splitVoiceId, voiceEntriesIn, voiceId, voiceKey, voicesFolderProblems, voicesIn, voicevoxEntriesFrom, vsixTarget,
    findEngines, VoiceOffer, defaultVoicesFolder, fetchLine, offerDetail, offerRows, defaultSinsyFolder, sinsyEntriesIn, sinsyVoicesIn, defaultUtauFolder, utauAliasesIn, utauEntriesIn, utauFolderProblems, utauLanguagesOf, utauVoicesIn, utauText,
    voiceFileOf, voiceLanguagesOf, programSettingsFolder, programSettingsText, otherCaseOf, VOICEVOX_URL,
} from '../src/core';
import { DIFFSINGER_GENDERS, diffSingerGender } from '../src/diffSingerGenders';

// Lily#'s request 2026-12-02: its voice list asks the program, which read only the environment and cantoria.json —
// the folders were the extension's settings alone.
describe('the settings the program reads too', () => {
    const none = { neutrinoFolder: '', voicesFolder: '', vocoderFolder: '', sinsyFolder: '', utauFolder: '', voicevoxUrl: VOICEVOX_URL, defaultFemale: '', defaultMale: '' };
    it('are written into cantoria.json, a setting that is set winning and the file\'s other keys kept', () => {
        const text = programSettingsText(undefined, { ...none, neutrinoFolder: 'C:\\NEUTRINO', voicesFolder: 'C:\\voices', defaultFemale: 'neutrino/MERROW' });
        assert.deepEqual(JSON.parse(text!), { neutrino: { folder: 'C:\\NEUTRINO' }, diffsinger: { voices: 'C:\\voices' }, default: { female: 'neutrino/MERROW' } });
        const mine = '{ "diffsinger": { "voices": "D:\\\\old", "vocoder": "D:\\\\vocoder" }, "mine": 1 }';
        assert.deepEqual(JSON.parse(programSettingsText(mine, { ...none, voicesFolder: 'C:\\voices', voicevoxUrl: 'http://127.0.0.1:50121' })!),
            { diffsinger: { voices: 'C:\\voices', vocoder: 'D:\\vocoder' }, mine: 1, voicevox: { url: 'http://127.0.0.1:50121' } });
    });
    it('leave the file alone when nothing changes, or when it is not JSON the extension can read', () => {
        assert.equal(programSettingsText(undefined, none), undefined);
        assert.equal(programSettingsText('{ "neutrino": { "folder": "C:\\\\N" } }', { ...none, neutrinoFolder: 'C:\\N' }), undefined);
        assert.equal(programSettingsText('{ broken', { ...none, neutrinoFolder: 'C:\\N' }), undefined);
        assert.equal(programSettingsText('[1]', { ...none, neutrinoFolder: 'C:\\N' }), undefined);
    });
    it('are where the program reads them', () => {
        const join = (...p: string[]) => p.join('/');
        // Owner's decision 2026-12-02: on Windows named as the product, as most folders of %APPDATA% are.
        assert.equal(programSettingsFolder('win32', { APPDATA: 'C:/Users/u/AppData/Roaming' }, 'C:/Users/u', join), 'C:/Users/u/AppData/Roaming/Cantoria');
        assert.equal(programSettingsFolder('linux', {}, '/home/u', join), '/home/u/.config/cantoria');
        assert.equal(programSettingsFolder('darwin', { XDG_CONFIG_HOME: '/x' }, '/Users/u', join), '/x/cantoria');
    });
    it('rename a folder made in other cases before, and nothing else', () => {
        assert.equal(otherCaseOf(['Code', 'cantoria', 'npm'], 'Cantoria'), 'cantoria');
        assert.equal(otherCaseOf(['Cantoria', 'cantoria'], 'Cantoria'), undefined);
        assert.equal(otherCaseOf(['Code'], 'Cantoria'), undefined);
    });
});
import { VOICEVOX_GENDERS, voicevoxGender } from '../src/voicevoxGenders';

const join = (...parts: string[]) => parts.join('\\');

describe('a score\'s singer on this machine', () => {
    const list = [
        { id: 'n/A', gender: 'female', language: 'ja' },
        { id: 'n/B', language: 'ja' },
        { id: 'n/C', gender: 'male', language: 'en' },
        { id: 'n/D', gender: 'male', language: 'ja' },
        { id: 'n/E', gender: 'male', language: 'ja' },
        { id: 'n/F', gender: 'female', language: 'ja' },
    ];
    const unset = { female: '', male: '' };

    it('sings a voice that is named and installed', () => {
        assert.deepEqual(resolveSinger('n/B', list, unset), { voice: 'n/B' });
    });

    it('takes the setting for a gender, else the first such voice for the words\' language', () => {
        assert.deepEqual(resolveSinger('male', list, unset, { language: 'ja' }), { voice: 'n/D' });
        assert.deepEqual(resolveSinger('male', list, unset, { language: 'en' }), { voice: 'n/C' });
        assert.deepEqual(resolveSinger('female', list, unset, { language: 'ja' }), { voice: 'n/A' });
        assert.deepEqual(resolveSinger('male', list, { female: '', male: 'n/E' }, { language: 'ja' }), { voice: 'n/E' });
        assert.deepEqual(resolveSinger('female', list, { female: 'n/F', male: '' }, { language: 'ja' }), { voice: 'n/F' });
    });

    it('reads a part\'s words, and with no singer the gender the score\'s reader says', () => {
        assert.equal(genderOfWord('soprano'), 'female');
        assert.equal(genderOfWord('alto'), 'female');
        assert.equal(genderOfWord('tenor'), 'male');
        assert.equal(genderOfWord('bass'), 'male');
        assert.equal(genderOfWord('lead'), undefined);
        assert.deepEqual(resolveSinger('tenor', list, unset, { language: 'ja', gender: 'female' }), { voice: 'n/D' });
        assert.deepEqual(resolveSinger('', list, unset, { language: 'ja', gender: 'male' }), { voice: 'n/D' });
        assert.deepEqual(resolveSinger('  ', list, unset, { language: 'ja' }), { voice: 'n/A' });
    });

    it('falls to the other gender, and to a voice that names none, and says so', () => {
        const femaleOnly = list.filter(v => v.gender !== 'male');
        const r = resolveSinger('male', femaleOnly, unset, { language: 'ja' });
        assert.equal(r.voice, 'n/A');
        assert.match(r.note!, /no installed voice for these words says it is male/);
        const silent = defaultVoiceFor([{ id: 'x/Y' }], unset, 'male');
        assert.equal(silent.voice, 'x/Y');
        assert.ok(silent.note);
    });

    it('says when a name or a setting is not there, or a word names no voice', () => {
        const missing = resolveSinger('diffsinger/NOPE', list, unset, { language: 'ja', gender: 'male' });
        assert.equal(missing.voice, 'n/D');
        assert.match(missing.note!, /diffsinger\/NOPE is not installed; singing with n\/D/);
        const setting = resolveSinger('male', list, { female: '', male: 'n/GONE' }, { language: 'ja' });
        assert.equal(setting.voice, 'n/D');
        assert.match(setting.note!, /n\/GONE is not installed/);
        assert.match(resolveSinger('lead', list, unset, { language: 'ja' }).note!, /"lead" names no voice; singing with n\/A/);
    });

    it('lists no one for a gender no voice says', () => {
        assert.equal(firstOfGender(list, 'male', 'ko'), undefined);
    });

    it('refuses words in a language the voice says it does not sing, and lets a silent voice try', () => {
        assert.match(languageProblem({ id: 'neutrino/MERROW', language: 'ja' }, 'en')!, /sings ja, and these words are en/);
        // One voice a singer: a + joins nothing (it did until 2026-11-18), so the whole is a voice's name, which is not installed.
        assert.match(resolveSinger('n/A+d/B', [{ id: 'n/A' }, { id: 'd/B' }], { female: '', male: '' }).note!, /n\/A\+d\/B is not installed/);
        assert.equal(languageProblem({ id: 'neutrino/MERROW', language: 'ja' }, 'ja'), undefined);
        assert.equal(languageProblem({ id: 'd/T', language: 'ja', languages: ['ja', 'en'] }, 'en'), undefined, 'a voice of several languages');
        assert.match(languageProblem({ id: 'd/T', language: 'ja', languages: ['ja', 'en'] }, 'ko')!, /sings ja, en, and these words are ko/);
        assert.deepEqual(resolveSinger('male', [{ id: 'd/M', gender: 'male', language: 'ja', languages: ['ja', 'en'] }], { female: '', male: '' }, { language: 'en' }), { voice: 'd/M' });
        assert.equal(languageProblem({ id: 'x/y' }, 'en'), undefined);
        assert.equal(languageProblem(undefined, 'en'), undefined);
    });
});

describe('the score a caller hands sing', () => {
    const score = { sampleRate: 48000, language: 'ja', notes: [
        { start: 0, duration: 0.5, pitch: 60, lyric: 'ゆ' }, { start: 0.5, duration: 0.25, pitch: 62, melisma: true },
    ] };

    it('is checked for its shape only; the music is the engine\'s to judge', () => {
        assert.deepEqual(scoreProblems(score), []);
        assert.deepEqual(scoreProblems(null), ['the score is not an object']);
        assert.deepEqual(scoreProblems({}), ['the score has no "notes" array']);
        assert.deepEqual(scoreProblems({ notes: [] }), ['the score has no notes']);
        assert.deepEqual(scoreProblems({ notes: [{ start: 0, duration: 1, pitch: 60 }] }), ['note 0: no lyric (write one, or mark the note melisma)']);
        assert.deepEqual(scoreProblems({ notes: [{ start: 'a', duration: 1, pitch: 60, lyric: 'x' }] }), ['note 0: "start" is not a number']);
    });

    it('is keyed by the voice and its bytes', () => {
        const a = voiceKey(score, 'MERROW');
        assert.match(a, /^[0-9a-f]{40}$/);
        assert.equal(voiceKey(score, 'MERROW'), a);
        assert.notEqual(voiceKey(score, 'OTHER'), a);
        assert.notEqual(voiceKey({ ...score, notes: score.notes.slice(0, 1) }, 'MERROW'), a);
    });
});

describe('the engine\'s wire', () => {
    it('reads the answers and leaves the chatter alone', () => {
        assert.deepEqual(parseLine('{"ready":true,"backend":"neutrino","voices":["MERROW"],"outDir":"x"}'), { ready: true, backend: 'neutrino', voices: ['MERROW'], outDir: 'x' });
        assert.deepEqual(parseLine('{"id":"k","wav":"C:\\\\v\\\\k.wav","duration":8,"sampleRate":48000,"seconds":0.4}'), { id: 'k', wav: 'C:\\v\\k.wav', duration: 8, sampleRate: 48000, seconds: 0.4 });
        assert.deepEqual(parseLine('{"id":"k","error":"no lyric"}'), { id: 'k', error: 'no lyric' });
        // How far a request is: not an answer - no id of its own, the request's inside it - so a
        // reader that knows only answers (an older extension, another program) passes it by.
        const far = parseLine('{"progress":{"id":"k.1","toSing":12.5,"sung":4}}');
        assert.deepEqual(far, { progress: { id: 'k.1', toSing: 12.5, sung: 4 } });
        assert.equal((far as { id?: string }).id, undefined);
        const engine = fs.readFileSync(path.join(__dirname, '..', '..', 'src', 'engine.ts'), 'utf8');
        // Heard before the answers are looked for, by whoever asked the render that request is.
        assert.match(engine, /if \(answer\.progress\) \{[\s\S]{0,420}hear\(\{ toSing, sung \}\)[\s\S]{0,120}return;\s*\}\s*const asked = answer\.id/);
        assert.match(engine, /rendered\.then\(over, over\);/);
        // The settings a voice takes, and what the singer says of a score's: both come as answers.
        assert.deepEqual(parseLine('{"id":"parameters.1","parameters":[{"name":"breathiness","scope":"curve","what":"breath","min":-12,"max":12,"default":0,"unit":"dB"}]}')!.parameters,
            [{ name: 'breathiness', scope: 'curve', what: 'breath', min: -12, max: 12, default: 0, unit: 'dB' }]);
        assert.deepEqual(parseLine('{"id":"k","wav":"w","notes":["x does not take the setting \\"tension\\""]}')!.notes, ['x does not take the setting "tension"']);
        // …and the credit the voice's terms ask, passed on to whoever asked the render.
        assert.equal(parseLine('{"id":"k","wav":"w","credit":"Vocal: Chiaki"}')!.credit, 'Vocal: Chiaki');
        assert.match(engine, /waiting\.resolve\(\{ wav: answer\.wav, duration: answer\.duration \?\? 0, sampleRate: answer\.sampleRate \?\? 0, notes: answer\.notes, \.\.\.\(answer\.said \? \{ said: answer\.said \} : \{\}\), \.\.\.\(answer\.credit \? \{ credit: answer\.credit \} : \{\}\) \}\);/);
        // What the singer says, as data too (Lily#'s request 3): each thing with its kind and notes; a
        // failure with why, as a SingError whose problem is the answer's.
        const said = parseLine('{"id":"k","wav":"w","said":[{"kind":"unsung-expression","notes":[4,5],"word":"whisper","message":"m"}]}')!.said!;
        assert.deepEqual(said, [{ kind: 'unsung-expression', notes: [4, 5], word: 'whisper', message: 'm' }]);
        assert.deepEqual(parseLine('{"id":"k","error":"e","problem":{"kind":"no-sound","notes":[12],"phoneme":"yeo","message":"e"}}')!.problem,
            { kind: 'no-sound', notes: [12], phoneme: 'yeo', message: 'e' });
        assert.match(engine, /waiting\.reject\(new SingError\(answer\.problem \?\? \{ kind: 'failed', message \}\)\);/);
        assert.match(engine, /const asked = answer\.id \? this\.asking\.get\(answer\.id\) : undefined;/);
        const program = fs.readFileSync(path.join(__dirname, '..', '..', '..', '..', 'src', 'Cantoria.Cli', 'Program.cs'), 'utf8');
        assert.match(program, /if \(request\.Command == "parameters"\)/);
        assert.match(program, /notes = said\.Count > 0 \? said\.Select\(s => s\.Message\)\.ToList\(\) : null,/);
        assert.match(program, /said = said\.Count > 0 \? said\.Select\(s => s\.ToJson\(\)\)\.ToList\(\) : null,/);
        assert.match(program, /new \{ id, error = e\.Message, problem = problem\.ToJson\(\) \}/);
        // `sing --json` answers as serve does, on one line (Lily#'s `lysc wav --singer` reads it).
        assert.match(program, /Answer\(new \{ error = problem\.Message, problem = problem\.ToJson\(\) \}\);/);
        assert.match(program, /said = said\.Count > 0 \? said\.Select\(s => s\.ToJson\(\)\)\.ToList\(\) : null,\s*\}\);\s*\}\s*return 0;/);
        assert.match(program, /new \{ progress = new \{ id = asked, toSing = Math\.Round\(p\.ToSing, 3\), sung = Math\.Round\(p\.Sung, 3\) \} \}/);
        assert.equal(parseLine('cantoria: serving neutrino from …'), null);
        assert.equal(parseLine('{broken'), null);
    });

    it('writes one request a line and names the WAV by the key', () => {
        const line = requestLine('k1', { notes: [] }, 'MERROW', 'C:\\v\\k1.wav');
        assert.ok(line.endsWith('\n'));
        assert.deepEqual(JSON.parse(line), { id: 'k1', score: { notes: [] }, voice: 'MERROW', output: 'C:\\v\\k1.wav' });
    });

    it('starts the engine resident, with the GPU unless told not to, and the DiffSinger folders when set', () => {
        assert.deepEqual(serveArgs('C:\\v', true, 4), ['serve', '--out-dir', 'C:\\v', '--threads', '4']);
        assert.deepEqual(serveArgs('C:\\v', false, 0), ['serve', '--out-dir', 'C:\\v', '--threads', '1', '--cpu']);
        assert.deepEqual(serveArgs('C:\\v', true, 4, 'C:\\voices', ' '), ['serve', '--out-dir', 'C:\\v', '--threads', '4', '--voices-dir', 'C:\\voices']);
        assert.deepEqual(serveArgs('C:\\v', true, 4, '', 'C:\\voc'), ['serve', '--out-dir', 'C:\\v', '--threads', '4', '--vocoder-dir', 'C:\\voc']);
        assert.deepEqual(JSON.parse(cancelLine('k.1')), { command: 'cancel', id: 'k.1' });
        assert.deepEqual(serveArgs('C:\\v', true, 4, '', '', 500), ['serve', '--out-dir', 'C:\\v', '--threads', '4', '--cache-mb', '500']);
        assert.deepEqual(serveArgs('C:\\v', true, 4, '', '', 0, 'C:\\sinsy'), ['serve', '--out-dir', 'C:\\v', '--threads', '4', '--sinsy-dir', 'C:\\sinsy']);
        assert.deepEqual(serveArgs('C:\\v', true, 4, '', '', 0, '', 'C:\\utau'), ['serve', '--out-dir', 'C:\\v', '--threads', '4', '--utau-dir', 'C:\\utau']);
        assert.equal(JSON.parse(requestLine('k', { notes: [] }, 'voicevox/x', 'o', 'http://x:1')).voicevoxUrl, 'http://x:1');
        assert.deepEqual(voicevoxEntriesFrom({ detail: 'no' }), [], 'not a list of singers');
        assert.deepEqual(voicevoxEntriesFrom([{ name: 'ず', styles: [{ name: 'ふつう', type: 'talk' }, { name: 'ノーマル', type: 'frame_decode' }] }]),
            [{ id: 'voicevox/ず-ノーマル', engine: 'voicevox', name: 'ず-ノーマル', label: 'ず (ノーマル)', language: 'ja', licence: 'Credit "VOICEVOX:ず" and follow the character\'s terms' }]);
    });

    // As the program lists them (SinsyOptions.Voices, VoiceEntries.Sinsy; SinsySingerTests holds the same case).
    it('lists the Sinsy voices: each .htsvoice in the folder or one down, by name, its gender from the name', () => {
        const join = (...p: string[]) => p.join('/');
        const files: Record<string, string[]> = {
            S: ['b_voice_m001.htsvoice', 'readme.txt'],
            'S/hts_voice_nitech_jp_song070_f001-0.90': ['nitech_jp_song070_f001.htsvoice', 'COPYING'],
            'S/deeper': [], 'S/deeper/deeper': ['too_deep.htsvoice'],
        };
        const dirs = (d: string) => Object.keys(files).filter(k => k.startsWith(d + '/') && !k.slice(d.length + 1).includes('/')).map(k => k.slice(d.length + 1));
        const exists = (p: string) => p in files;
        assert.deepEqual(sinsyVoicesIn('S', dirs, d => files[d] ?? [], exists, join), ['b_voice_m001', 'nitech_jp_song070_f001']);
        assert.deepEqual(sinsyEntriesIn('S', dirs, d => files[d] ?? [], exists, join), [
            { id: 'sinsy/b_voice_m001', engine: 'sinsy', name: 'b_voice_m001', label: 'b_voice_m001', language: 'ja', gender: 'male' },
            { id: 'sinsy/nitech_jp_song070_f001', engine: 'sinsy', name: 'nitech_jp_song070_f001', label: 'nitech_jp_song070_f001', language: 'ja', gender: 'female' },
        ]);
        assert.deepEqual(sinsyVoicesIn('nowhere', dirs, () => [], exists, join), []);
        assert.equal(defaultSinsyFolder('/home/u', join), '/home/u/Cantoria/Sinsy');
    });

    // As the program lists them (UtauOptions.Voices, VoiceEntries.Utau; UtauTests holds the same case).
    it('lists the UTAU voicebanks: each folder with an oto.ini in it or one down, by the name its character.txt gives', () => {
        const join = (...p: string[]) => p.join('/');
        const files: Record<string, string[]> = {
            U: ['readme.txt'],
            'U/teto': ['character.txt'], 'U/teto/cv': ['OTO.INI', 'a.wav'],
            'U/ritsu': ['oto.ini'],
            'U/teto-en': [], 'U/teto-en/en': [], 'U/teto-en/en/deep': ['oto.ini'],
            'U/notes': ['readme.txt'],
        };
        const dirs = (d: string) => Object.keys(files).filter(k => k.startsWith(d + '/') && !k.slice(d.length + 1).includes('/')).map(k => k.slice(d.length + 1));
        const exists = (p: string) => p in files;
        // 重音テト in Shift_JIS, as UTAU writes it.
        const sjis = new Uint8Array([0x6e, 0x61, 0x6d, 0x65, 0x3d, 0x8f, 0x64, 0x89, 0xb9, 0x83, 0x65, 0x83, 0x67, 0x0d, 0x0a]);
        const otos: Record<string, string> = {
            // An empty alias is its file's name: か is kana.
            'U/teto/cv/OTO.INI': '_か.wav=か,0,100,-500,60,20\r\nか.wav=,0\r\n',
            'U/ritsu/oto.ini': 'a.wav=ka,0\r\n',
            'U/teto-en/en/deep/oto.ini': 'a.wav=- @,0\r\na.wav=b@,0\r\n',
        };
        const read = (p: string) => p === 'U/teto/character.txt' ? sjis : p in otos ? new TextEncoder().encode(otos[p]) : undefined;
        assert.deepEqual(utauVoicesIn('U', dirs, d => files[d] ?? [], exists, join), ['ritsu', 'teto']);
        assert.deepEqual(utauEntriesIn('U', dirs, d => files[d] ?? [], exists, join, read), [
            { id: 'utau/ritsu', engine: 'utau', name: 'ritsu', label: 'ritsu', language: 'ja', languages: ['ja'] },
            { id: 'utau/teto', engine: 'utau', name: 'teto', label: '重音テト', language: 'ja', languages: ['ja'] },
        ]);
        // The aliases of every oto.ini, however deep (as the program reads a voicebank), say what it sings.
        assert.deepEqual(utauAliasesIn('U/teto', dirs, d => files[d] ?? [], join, read), ['か', 'か']);
        assert.deepEqual(utauLanguagesOf(utauAliasesIn('U/teto-en', dirs, d => files[d] ?? [], join, read)), ['en']);
        assert.deepEqual(utauLanguagesOf(['か', '{ -']), ['ja', 'en']);
        assert.deepEqual(utauLanguagesOf(['- eo', 'a k']), ['ko']);     // a Korean CVVC bank (Hitsune Kumi)
        assert.deepEqual(utauLanguagesOf(['ka']), ['ja']);
        assert.deepEqual(utauLanguagesOf(['-&', 'a b']), ['en']);       // VCCV English (Hitsune Kumi English)
        assert.deepEqual(utauLanguagesOf(['- zhi', 'a b']), ['zh']);    // JOAN & OSCAR Chinese (Hitsune Kumi Chinese)
        assert.equal(utauText(new Uint8Array([0xef, 0xbb, 0xbf, 0xe3, 0x81, 0x82])), 'あ');   // UTF-8, its BOM dropped
        assert.deepEqual(utauVoicesIn('nowhere', dirs, () => [], exists, join), []);
        // Choose UTAU Voicebanks Folder… (Lily#'s request 6): the folder holding them passes; a voicebank itself
        // (its character.txt here; its pitch folder cv/ would pass as a voicebank) names its parent; an empty one is said so.
        const parent = (p: string) => p.slice(0, p.lastIndexOf('/')) || p;
        assert.deepEqual(utauFolderProblems('U', dirs, d => files[d] ?? [], exists, join, parent), []);
        assert.match(utauFolderProblems('U/teto', dirs, d => files[d] ?? [], exists, join, parent)[0], /^U\/teto is a voicebank itself: choose the folder that holds it \(U\)/);
        assert.match(utauFolderProblems('U/ritsu', dirs, d => files[d] ?? [], exists, join, parent)[0], /is a voicebank itself/);
        assert.match(utauFolderProblems('U/notes', dirs, d => files[d] ?? [], exists, join, parent)[0], /^no UTAU voicebank in U\/notes/);
        assert.equal(defaultUtauFolder('/home/u', join), '/home/u/Cantoria/UTAU');
    });

    it('takes a VOICEVOX voice\'s gender from the table, and leaves one it does not list unsaid', () => {
        const styles = [{ name: 'ノーマル', type: 'frame_decode' }];
        assert.equal(voicevoxEntriesFrom([{ name: '春日部つむぎ', styles }])[0].gender, 'female');
        assert.equal(voicevoxEntriesFrom([{ name: '玄野武宏', styles }])[0].gender, 'male');
        assert.ok(!('gender' in voicevoxEntriesFrom([{ name: 'だれか', styles }])[0]));
        assert.equal(voicevoxGender('constructor'), undefined, 'a name that is an Object member is not listed');
        assert.equal(firstOfGender(voicevoxEntriesFrom([{ name: '玄野武宏', styles }]), 'male', 'ja'), 'voicevox/玄野武宏-ノーマル');
    });

    it('asks the program who would sing, and reads its plan', () => {
        const line = planLine('plan.1', [{ part: 'alto', gender: 'female', language: 'la' }], { female: ' neutrino/MERROW ', male: '' }, 'http://x:1');
        assert.ok(line.endsWith('\n'));
        assert.deepEqual(JSON.parse(line), { id: 'plan.1', command: 'plan', asked: [{ part: 'alto', gender: 'female', language: 'la' }], defaults: { female: 'neutrino/MERROW', male: '' }, voicevoxUrl: 'http://x:1' });
        assert.ok(!('voicevoxUrl' in JSON.parse(planLine('p', [], { female: '', male: '' }))));
        assert.equal(JSON.parse(planLine('p', [], { female: '', male: '' }, '')).voicevoxUrl, '', 'VOICEVOX was asked and does not answer');
        assert.match(fs.readFileSync(path.join(__dirname, '..', '..', 'src', 'extension.ts'), 'utf8'), /\.plan\(asked, defaults, voicevox\.answering \?\? ''\)/);
        // The answer's `ready` is inside `plan`: at the top it would be taken for the engine's first line.
        const answer = parseLine('{"id":"plan.1","plan":{"ready":false,"singers":[{"part":"alto","asked":{"gender":"female","language":"la"},"voice":null,"reason":"no installed voice sings Latin (la); installed voices sing ja, en","languages":["ja","en"]}]}}')!;
        assert.equal(answer.ready, undefined);
        assert.deepEqual(answer.plan, { ready: false, singers: [{ part: 'alto', asked: { gender: 'female', language: 'la' }, voice: null, reason: 'no installed voice sings Latin (la); installed voices sing ja, en', languages: ['ja', 'en'] }] });
        const engine = fs.readFileSync(path.join(__dirname, '..', '..', 'src', 'engine.ts'), 'utf8');
        assert.match(engine, /child\.stdin!\.write\(planLine\(id, asked, defaults, voicevoxUrl\)/);
        assert.match(engine, /if \(answer\.plan\) \{ resolve\(answer\.plan\); \}/);
        const program = fs.readFileSync(path.join(__dirname, '..', '..', '..', '..', 'src', 'Cantoria.Cli', 'Program.cs'), 'utf8');
        assert.match(program, /if \(request\.Command == "plan"\)/);
        assert.match(program, /\["id"\] = id, \["plan"\] = plan\.ToJson\(\)/);
        // The API: an additive method beside voices(), the version as it was.
        const extension = fs.readFileSync(path.join(__dirname, '..', '..', 'src', 'extension.ts'), 'utf8');
        assert.match(extension, /plan: \(score, options\) => plan\(context, score, options\),/);
        assert.match(extension, /apiVersion: 1,/);
    });

    it('takes what a plan is asked from a list, or from a score and its voice or gender', () => {
        const asked = [{ part: 'alto', key: 'a1', gender: 'female', language: 'la' }, { voice: 'neutrino/MERROW' }];
        assert.deepEqual(planAsked({ asked }), asked);
        assert.deepEqual(planAsked({ language: 'en', notes: [] }, { voice: 'diffsinger/TIGER' }), [{ voice: 'diffsinger/TIGER', language: 'en' }]);
        assert.deepEqual(planAsked({ notes: [] }, { gender: 'male' }), [{ gender: 'male', language: 'ja' }], 'a score that says no language is sung as Japanese');
        assert.deepEqual(planAsked({ notes: [] }), [{ language: 'ja' }]);
    });

    it('plans no one when the program cannot be asked, and says why', () => {
        assert.deepEqual(planOfNoOne([{ part: 'alto', key: 'a1', gender: 'female', language: 'la' }, {}], 'no engine is set up'), {
            ready: false,
            singers: [
                { part: 'alto', key: 'a1', asked: { gender: 'female', language: 'la' }, voice: null, reason: 'no engine is set up', problem: { kind: 'failed', message: 'no engine is set up' } },
                { asked: {}, voice: null, reason: 'no engine is set up', problem: { kind: 'failed', message: 'no engine is set up' } },
            ],
        });
        assert.equal(planOfNoOne([], 'x').ready, true);
    });

    it('holds the genders the program\'s own tables hold', () => {
        // The program resolves a plan's voices by its own copy (src/Cantoria.Core/VoiceGenders.cs):
        // a voice in one table and not the other would be planned for one singer and sung by another.
        const tables = fs.readFileSync(path.join(__dirname, '..', '..', '..', '..', 'src', 'Cantoria.Core', 'VoiceGenders.cs'), 'utf8');
        const written = Object.fromEntries([...tables.matchAll(/^\s*\["([^"]+)"\] = "(female|male)",/gm)].map(m => [m[1], m[2]]));
        assert.deepEqual(written, { ...DIFFSINGER_GENDERS, ...VOICEVOX_GENDERS });
    });

    it('writes only female or male in the table', () => {
        assert.deepEqual([...new Set(Object.values(VOICEVOX_GENDERS))].sort(), ['female', 'male']);
    });
});

describe('where the program and the voices are', () => {
    it('names the bundled build by the machine', () => {
        assert.equal(rid('win32', 'x64'), 'win-x64');
        assert.equal(rid('win32', 'arm64'), 'win-arm64');
        assert.equal(vsixTarget('win-arm64'), 'win32-arm64');
        assert.equal(rid('darwin', 'arm64'), 'osx-arm64');
        assert.equal(rid('linux', 'x64'), 'linux-x64');
        assert.equal(rid('freebsd', 'x64'), undefined);
    });

    it('says which package a machine needs when the bundled program is for another platform', () => {
        assert.equal(vsixTarget('win-x64'), 'win32-x64');
        assert.equal(vsixTarget('osx-arm64'), 'darwin-arm64');
        assert.equal(vsixTarget('linux-x64'), 'linux-x64');
        assert.equal(missingProgramNote('win32', 'x64', ['osx-arm64']),
            'the cantoria program was not found: this machine is win32-x64 (win-x64), this VSIX bundles osx-arm64 — it is the package for another platform; install cantoria-win32-x64-<version>.vsix (developers set cantoria.developer.program)');
        assert.equal(missingProgramNote('linux', 'x64', []),
            'the cantoria program was not found: this machine is linux-x64 (linux-x64), this VSIX bundles no program — install the linux-x64 package (developers set cantoria.developer.program)');
        assert.match(missingProgramNote('freebsd', 'x64', ['win-x64']), /which no bundled build is made for/);
    });

    it('looks for the program in the setting, the bundle, then the PATH', () => {
        assert.deepEqual(programCandidates('win32', 'x64', 'C:\\ext', 'C:\\dev\\cantoria.exe', join),
            ['C:\\dev\\cantoria.exe', 'C:\\ext\\bin\\win-x64\\cantoria.exe', 'cantoria.exe']);
        assert.deepEqual(programCandidates('darwin', 'arm64', '/ext', '  ', (...p) => p.join('/')),
            ['/ext/bin/osx-arm64/cantoria', 'cantoria']);
    });

    it('lists the voices as the engine does: the model folders holding an info.toml', () => {
        const tree = new Set(['N\\model', 'N\\model\\MERROW\\info.toml', 'N\\model\\KIRITAN\\info.toml', 'N\\model\\_broken']);
        const dirs = (d: string) => d === 'N\\model' ? ['_broken', 'MERROW', 'KIRITAN'] : [];
        assert.deepEqual(voicesIn('N', dirs, p => tree.has(p), join), ['KIRITAN', 'MERROW']);
        assert.deepEqual(voicesIn('X', dirs, p => tree.has(p), join), []);
    });

    // A voice is named engine/name everywhere (docs/roadmap.md A), so a second engine's voice
    // needs no new setting; a bare name is the first engine's.
    it('names a voice engine/name, and reads either form', () => {
        assert.deepEqual(ENGINES, ['neutrino', 'diffsinger', 'voicevox', 'sinsy', 'utau']);
        assert.equal(voiceId('neutrino', 'MERROW'), 'neutrino/MERROW');
        assert.deepEqual(splitVoiceId('neutrino/MERROW'), { engine: 'neutrino', name: 'MERROW' });
        assert.deepEqual(splitVoiceId(' Neutrino/KIRITAN '), { engine: 'neutrino', name: 'KIRITAN' });
        assert.deepEqual(splitVoiceId('MERROW'), { engine: 'neutrino', name: 'MERROW' });
        assert.deepEqual(splitVoiceId(''), { engine: 'neutrino', name: 'MERROW' });
        assert.deepEqual(splitVoiceId(undefined), { engine: 'neutrino', name: 'MERROW' });
        assert.deepEqual(splitVoiceId('diffsinger/C:/voices/x'), { engine: 'diffsinger', name: 'C:/voices/x' });
    });

    it('reads a NEUTRINO voice\'s speaker from its info.toml, and lists the voices as entries', () => {
        const merrow = 'version = "v3.2.2"\ntype = "stable"\n\n[speaker]\nname = "Merrow"\ntype = "standard"\ngender = "female"\nlanguage = "Japanese"\n\n[timing]\nname = "not the speaker"\n';
        assert.deepEqual(speakerOf(merrow), { name: 'Merrow', language: 'Japanese', gender: 'female' });
        assert.deepEqual(speakerOf('[timing]\nname = "x"\n'), { name: undefined, language: undefined, gender: undefined });
        assert.deepEqual(speakerOf(''), { name: undefined, language: undefined, gender: undefined });
        assert.equal(languageTag('Japanese'), 'ja');
        assert.equal(languageTag('english'), 'en');
        assert.equal(languageTag('en-US'), 'en-US');
        assert.equal(languageTag('Klingon'), undefined);
        assert.equal(languageTag(undefined), undefined);
        const tree = new Set(['N\\model', 'N\\model\\MERROW\\info.toml', 'N\\model\\KIRITAN\\info.toml']);
        const dirs = (d: string) => d === 'N\\model' ? ['MERROW', 'KIRITAN'] : [];
        const text = (p: string) => p === 'N\\model\\MERROW\\info.toml' ? merrow : undefined;
        assert.deepEqual(voiceEntriesIn('N', dirs, p => tree.has(p), text, join), [
            { id: 'neutrino/KIRITAN', engine: 'neutrino', name: 'KIRITAN', label: 'KIRITAN' },
            { id: 'neutrino/MERROW', engine: 'neutrino', name: 'MERROW', label: 'Merrow', language: 'ja', gender: 'female' },
        ]);
    });

    it("lists the other speakers of a voice after it, named as its character.yaml names them", () => {
        const yaml = 'hidden_size: 256\nspeakers:\n  - dsacoustic/tiger_fresh\n  - dsacoustic/tiger_disco\n  - dsacoustic/plain\n\nnext: 1\n';
        assert.deepEqual(diffSingerSpeakersOf(yaml), ['tiger_fresh', 'tiger_disco', 'plain']);
        assert.deepEqual(diffSingerSpeakersOf('hidden_size: 256\n'), []);
        const text = (p: string) => p.endsWith('dsconfig.yaml') ? yaml : `name: "T"\nsubbanks:\n- {color: '02 Disco', suffix: dsacoustic/tiger_disco} # soft\n`;
        const entries = diffSingerEntriesIn('V', d => d === 'V' ? ['T'] : [], p => p === 'V' || p.endsWith('dsconfig.yaml') || p.endsWith('dsdict-en.yaml'), text, join);
        assert.deepEqual(entries.map(e => [e.id, e.label, e.languages]), [
            ['diffsinger/T', 'T', ['en']],
            ['diffsinger/T/tiger_disco', 'T (Disco)', ['en']],
            ['diffsinger/T/plain', 'T (plain)', ['en']],
        ]);
    });

    it('takes a DiffSinger voice\'s gender from the table, for its speakers too, and leaves one it does not list unsaid', () => {
        const dsconfig = 'speakers:\n  - a/first\n  - a/second\n';
        const text = (p: string) => p.endsWith('dsconfig.yaml') ? dsconfig : undefined;
        const entries = (voice: string) => diffSingerEntriesIn('V', d => d === 'V' ? [voice] : [], p => p === 'V' || p.endsWith('dsconfig.yaml'), text, join);
        assert.deepEqual(entries('TIGER').map(e => e.gender), ['male', 'male']);
        assert.deepEqual(entries('Nishiren').map(e => e.gender), [undefined, undefined]);
        assert.deepEqual(entries('Unlisted').map(e => e.gender), [undefined, undefined]);
        assert.equal(diffSingerGender('constructor'), undefined);
        assert.ok(Object.values(DIFFSINGER_GENDERS).every(g => g === 'female' || g === 'male'));
    });

    // Issue #3, as the program reads it (SingerPlanTests.AVoicesCantoriaYaml_…, ACantoriaYaml_…).
    it("takes a voice's gender and languages from its cantoria.yaml, over the table and the dictionaries", () => {
        assert.deepEqual(voiceFileOf('gender: male\nlanguages: [ja, "en"]\n'), { gender: 'male', languages: ['ja', 'en'] });
        assert.deepEqual(voiceFileOf('languages:\n- Korean\n- zh\n'), { languages: ['ko', 'zh'] });
        assert.deepEqual(voiceFileOf('gender: [female, male]\n'), {});
        assert.deepEqual(voiceFileOf(undefined), {});
        assert.deepEqual(voiceLanguagesOf({ languages: ['la'] }, ['ja']), ['ja']);
        const files: Record<string, string> = {
            'V\\TIGER\\cantoria.yaml': "# what the table does not know\ngender: Female\nlanguages:\n  - en\n  - 'ja'   # first is English\n  - la\n",
        };
        const exists = (p: string) => p === 'V' || p.endsWith('dsconfig.yaml') || /dsdict-(ja|en|zh)\.yaml$/.test(p);
        const [tiger] = diffSingerEntriesIn('V', d => d === 'V' ? ['TIGER'] : [], exists, p => files[p], join);
        assert.deepEqual([tiger.gender, tiger.language, tiger.languages], ['female', 'en', ['en', 'ja']]);
    });

    it('finds a voice one folder too deep, as "Extract All" leaves a zip holding a folder of its own', () => {
        const tree = new Set(['V', 'V\\Qixuan\\dsconfig.yaml', 'V\\MyVoice_v1.0\\MyVoice\\dsconfig.yaml', 'V\\Pack\\A\\dsconfig.yaml', 'V\\Pack\\B\\dsconfig.yaml', 'V\\notes\\readme.txt',
            'V\\.x.unpacking\\Y\\dsconfig.yaml', 'V\\Qixuan\\sub\\dsconfig.yaml']);
        const dirs = (d: string) => [...new Set([...tree].filter(p => p.startsWith(d + '\\')).map(p => p.slice(d.length + 1).split('\\')).filter(s => s.length > 1).map(s => s[0]))];
        const exists = (p: string) => [...tree].some(t => t === p || t.startsWith(p + '\\'));
        assert.deepEqual(voicesTooDeep('V', dirs, exists, join), [
            { outer: 'MyVoice_v1.0', inner: 'MyVoice' }, { outer: 'Pack', inner: 'A' }, { outer: 'Pack', inner: 'B' },
        ]);
        assert.deepEqual(voicesTooDeep('', dirs, exists, join), []);
        assert.match(voicesFolderPicture('C:\\v'), /^C:\\v .*\n {4}Qixuan\\dsconfig\.yaml {3}→ {3}diffsinger\/Qixuan\n[\s\S]*MyVoice_v1\.0\\MyVoice\\dsconfig\.yaml/);
    });

    it('moves a voice up a folder, removing the folder it leaves when nothing else is in it', () => {
        const fake = (paths: string[]) => {
            const tree = new Set(paths);
            const ops: MoveOps & { tree: Set<string> } = {
                tree,
                exists: p => [...tree].some(t => t === p || t.startsWith(p + '\\')),
                rename: (from, to) => {
                    if (ops.exists(to)) { throw new Error(`${to} exists`); }
                    for (const t of [...tree].filter(t => t === from || t.startsWith(from + '\\'))) { tree.delete(t); tree.add(to + t.slice(from.length)); }
                },
                entries: d => [...new Set([...tree].filter(t => t.startsWith(d + '\\')).map(t => t.slice(d.length + 1).split('\\')[0]))],
                removeEmptyFolder: d => { tree.delete(d); },
            };
            return ops;
        };
        // "Extract All": the zip's own folder inside one named after the zip.
        let ops = fake(['V\\MyVoice_v1.0\\MyVoice\\dsconfig.yaml']);
        assert.equal(moveVoiceUp('V', { outer: 'MyVoice_v1.0', inner: 'MyVoice' }, ops, join), 'MyVoice');
        assert.deepEqual([...ops.tree], ['V\\MyVoice\\dsconfig.yaml']);
        // The same name twice: it comes out as one.
        ops = fake(['V\\MyVoice\\MyVoice\\dsconfig.yaml']);
        assert.equal(moveVoiceUp('V', { outer: 'MyVoice', inner: 'MyVoice' }, ops, join), 'MyVoice');
        assert.deepEqual([...ops.tree], ['V\\MyVoice\\dsconfig.yaml']);
        // A readme beside the voice keeps the outer folder.
        ops = fake(['V\\Pack\\A\\dsconfig.yaml', 'V\\Pack\\readme.txt']);
        moveVoiceUp('V', { outer: 'Pack', inner: 'A' }, ops, join);
        assert.deepEqual([...ops.tree].sort(), ['V\\A\\dsconfig.yaml', 'V\\Pack\\readme.txt']);
        // The name taken: nothing moves.
        ops = fake(['V\\Pack\\A\\dsconfig.yaml', 'V\\A\\dsconfig.yaml']);
        assert.throws(() => moveVoiceUp('V', { outer: 'Pack', inner: 'A' }, ops, join), /V\\A is there already/);
        assert.deepEqual([...ops.tree].sort(), ['V\\A\\dsconfig.yaml', 'V\\Pack\\A\\dsconfig.yaml']);
        // The same name with a readme beside it: it goes back where it was.
        ops = fake(['V\\MyVoice\\MyVoice\\dsconfig.yaml', 'V\\MyVoice\\readme.txt']);
        assert.throws(() => moveVoiceUp('V', { outer: 'MyVoice', inner: 'MyVoice' }, ops, join), /holds other files/);
        assert.deepEqual([...ops.tree].sort(), ['V\\MyVoice\\MyVoice\\dsconfig.yaml', 'V\\MyVoice\\readme.txt']);
    });

    it('lists the DiffSinger voices: the subfolders with a dsconfig.yaml, each named by its character.yaml', () => {
        const tree = new Set(['V', 'V\\TIGER\\dsconfig.yaml', 'V\\TIGER\\character.yaml', 'V\\TIGER\\dsdur\\dsdict-ja.yaml', 'V\\Plain\\dsconfig.yaml', 'V\\notes']);
        const dirs = (d: string) => d === 'V' ? ['notes', 'TIGER', 'Plain'] : [];
        const text = (p: string) => p === 'V\\TIGER\\character.yaml' ? 'name: "TIGER DS v106"\nauthor: x\n' : undefined;
        assert.deepEqual(diffSingerVoicesIn('V', dirs, p => tree.has(p), join), ['Plain', 'TIGER']);
        assert.deepEqual(diffSingerVoicesIn('', dirs, p => tree.has(p), join), []);
        assert.deepEqual(diffSingerEntriesIn('V', dirs, p => tree.has(p), text, join), [
            { id: 'diffsinger/Plain', engine: 'diffsinger', name: 'Plain', label: 'Plain' },
            { id: 'diffsinger/TIGER', engine: 'diffsinger', name: 'TIGER', label: 'TIGER DS v106', language: 'ja', languages: ['ja'], gender: 'male' },
        ]);
        assert.equal(characterNameOf("name: 'Momo'\n"), 'Momo');
        assert.equal(characterNameOf('singer_type: diffsinger\n'), undefined);
        assert.deepEqual(voicesFolderProblems('', () => false), []);
        assert.deepEqual(voicesFolderProblems('V', () => false), ['the DiffSinger voices folder does not exist: V']);
    });

    it('says what a NEUTRINO folder lacks (an empty setting is no problem of its own)', () => {
        assert.deepEqual(neutrinoFolderProblems('', () => true, join), []);
        assert.deepEqual(neutrinoFolderProblems('N', () => false, join), ['the NEUTRINO folder does not exist: N']);
        const neither = 'not a NEUTRINO (Tau v3.2+) folder: neither bin\\neutrino_server.exe with bin\\neutrino_client.exe nor bin\\neutrino.exe is under N';
        // Half a server is none.
        const has = new Set(['N', 'N\\bin\\neutrino_server.exe', 'N\\bin\\musicXMLtoLabel.exe', 'N\\settings\\dic']);
        assert.deepEqual(neutrinoFolderProblems('N', p => has.has(p), join), [neither]);
        assert.deepEqual(neutrinoFolderProblems('N', p => p === 'N', join), [neither]);
        const all = new Set(['N', 'N\\bin\\neutrino_server.exe', 'N\\bin\\neutrino_client.exe', 'N\\bin\\musicXMLtoLabel.exe', 'N\\settings\\dic']);
        assert.deepEqual(neutrinoFolderProblems('N', p => all.has(p), join), []);
        // The plain package: neutrino.exe alone, no server.
        const plain = new Set(['N', 'N\\bin\\neutrino.exe', 'N\\bin\\musicXMLtoLabel.exe', 'N\\settings\\dic']);
        assert.deepEqual(neutrinoFolderProblems('N', p => plain.has(p), join), []);
        plain.delete('N\\bin\\musicXMLtoLabel.exe');
        assert.deepEqual(neutrinoFolderProblems('N', p => plain.has(p), join), ['not a NEUTRINO (Tau v3.2+) folder: bin\\musicXMLtoLabel.exe is missing under N']);
        // Off Windows a NEUTRINO folder is not searched: it cannot run there.
        assert.deepEqual(neutrinoFolderProblems('N', p => all.has(p), join, 'linux'),
            ['NEUTRINO runs on Windows only: leave the NEUTRINO folder empty here and set up a DiffSinger voices folder']);
        assert.deepEqual(neutrinoFolderProblems('', () => true, join, 'darwin'), []);
    });
});

describe('the manifest', () => {
    const manifest = JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'package.json'), 'utf8'));
    const props = Object.assign({}, ...manifest.contributes.configuration.map((c: { properties: object }) => c.properties));

    it('puts the general settings first, the engines in alphabetical order, the developer\'s last', () => {
        const sections = [...manifest.contributes.configuration].sort((a: { order: number }, b: { order: number }) => a.order - b.order);
        assert.deepEqual(sections.map((c: { title: string }) => c.title), ['General', 'DiffSinger', 'NEUTRINO', 'Sinsy', 'UTAU', 'VOICEVOX', 'Developer']);
    });

    it('groups the settings by what they are for', () => {
        const groups = Object.fromEntries(manifest.contributes.configuration.map((c: { title: string; properties: object }) => [c.title, Object.keys(c.properties).map(k => k.replace('cantoria.', '')).sort()]));
        assert.deepEqual(groups, {
            General: ['general.cacheSizeMB', 'general.defaultFemaleVoice', 'general.defaultMaleVoice', 'general.useGPU'],
            NEUTRINO: ['neutrino.installFolder', 'neutrino.threads'],
            DiffSinger: ['diffsinger.vocoderFolder', 'diffsinger.voicesFolder'],
            Sinsy: ['sinsy.voicesFolder'],
            UTAU: ['utau.voicesFolder'],
            VOICEVOX: ['voicevox.address', 'voicevox.installFolder'],
            Developer: ['developer.program'],
        });
    });

    // VS Code makes a setting's label from its key and allows no other (microsoft/vscode, settingsTreeModels.ts: settingKeyToDisplayFormat):
    // `diffsingerVoicesFolder` shows as "Diffsinger Voices Folder". What comes before the key's last dot is dropped where
    // it begins the id of the setting's section (trimCategoryForGroup), so the engines' names stand only in the sections'
    // titles, written as they are spelt, and each label is plain ("Voices Folder" under "DiffSinger") (2026-11-26).
    it('gives each section an id its keys begin with, so that a label shows no category before it', () => {
        for (const section of manifest.contributes.configuration as { id: string; title: string; properties: object }[]) {
            for (const key of Object.keys(section.properties)) {
                const category = key.slice(0, key.lastIndexOf('.'));
                assert.ok(section.id === category || section.id.startsWith(category + '.'), `${key} under ${section.id}`);
            }
        }
    });

    // Without an order the Settings editor lists a heading's settings by key (settingsTree.ts
    // sortSettings): the optional VOICEVOX Address came above its Install Folder (owner's report
    // 2026-11-26). With one, they show as written: what is needed first, what is optional after.
    it('orders each heading\'s settings as they are written', () => {
        for (const section of manifest.contributes.configuration as { title: string; properties: Record<string, { order?: number }> }[]) {
            const orders = Object.values(section.properties).map(p => p.order);
            assert.deepEqual(orders, orders.map((_, i) => i + 1), section.title);
        }
    });

    const commands = (manifest.contributes.commands as { command: string }[]).map(c => c.command);

    it('holds the settings, each engine setting machine-overridable', () => {
        for (const name of ['cantoria.neutrino.installFolder', 'cantoria.diffsinger.voicesFolder', 'cantoria.diffsinger.vocoderFolder', 'cantoria.voicevox.installFolder', 'cantoria.voicevox.address', 'cantoria.general.defaultFemaleVoice', 'cantoria.general.defaultMaleVoice', 'cantoria.general.useGPU', 'cantoria.neutrino.threads', 'cantoria.developer.program', 'cantoria.general.cacheSizeMB']) {
            assert.ok(props[name], `${name} is contributed`);
            assert.equal(props[name].scope, 'machine-overridable', name);
        }
        assert.equal(props['cantoria.general.defaultFemaleVoice'].default, '');
        assert.equal(props['cantoria.general.defaultMaleVoice'].default, '');
        assert.match(props['cantoria.neutrino.installFolder'].markdownDescription, /command:cantoria\.chooseNeutrinoFolder/);
        assert.match(props['cantoria.general.defaultFemaleVoice'].markdownDescription, /command:cantoria\.chooseFemaleVoice/);
        assert.match(props['cantoria.general.defaultMaleVoice'].markdownDescription, /command:cantoria\.chooseMaleVoice/);
        assert.match(props['cantoria.diffsinger.voicesFolder'].markdownDescription, /command:cantoria\.chooseVoicesFolder/);
        assert.match(props['cantoria.diffsinger.vocoderFolder'].markdownDescription, /command:cantoria\.chooseVocoderFolder/);
        assert.match(props['cantoria.utau.voicesFolder'].markdownDescription, /command:cantoria\.chooseUtauFolder/);
    });

    it('contributes the twelve commands and starts on nothing but them and the API', () => {
        assert.deepEqual(commands.sort(), ['cantoria.addOwnVoice', 'cantoria.checkSetup', 'cantoria.chooseFemaleVoice', 'cantoria.chooseMaleVoice', 'cantoria.chooseNeutrinoFolder', 'cantoria.chooseUtauFolder', 'cantoria.chooseVocoderFolder', 'cantoria.chooseVoicesFolder', 'cantoria.chooseVoicevoxFolder', 'cantoria.downloadVoice', 'cantoria.findEngines', 'cantoria.forgetVoices']);
        assert.deepEqual(manifest.activationEvents, []);
        assert.equal(manifest.main, './out/extension.js');
        assert.equal(manifest.license, 'Apache-2.0');
    });
});

// "Download a Voice" (roadmap F, 2026-11-21): what the user reads before, and the program's lines after.
describe('downloading an offered voice', () => {
    const offer: VoiceOffer = { id: 'q', voice: 'diffsinger/Q', title: 'Q 1.0', languages: ['zh', 'ja'], size: 3 * 1048576, terms: ['It is free.', 'Say it is AI.'], termsUrl: 'https://t' };

    it('tells what it is, how much, where to, and every point of its terms', () => {
        assert.equal(offerDetail(offer, 'C:\\v'), 'Q 1.0 sings zh, ja. 3 MB from its authors\' own pages, into C:\\v.\n\n• It is free.\n• Say it is AI.');
        assert.equal(defaultVoicesFolder('C:\\Users\\u', join), 'C:\\Users\\u\\Cantoria\\DiffSinger');
    });

    // The owner asked (2026-11-28): with no GPU for DiffSinger, the voice that sings quickly on the CPU is recommended.
    const qixuan: VoiceOffer = { ...offer, id: 'qixuan', voice: 'diffsinger/Qixuan', engine: 'diffsinger', title: 'Qixuan', languages: ['ja', 'en', 'zh'], size: 300 * 1048576 };
    const sinsy: VoiceOffer = { ...offer, id: 'nitech', voice: 'sinsy/nitech', engine: 'sinsy', title: 'NIT', languages: ['ja'], size: 5 * 1048576 };
    const noGpu = { gpus: [], auto: 'CPU', note: 'no GPU' };

    it('recommends the voice quick on the CPU, first, where DiffSinger has no GPU', () => {
        const rows = offerRows([qixuan, sinsy], new Set(), noGpu);
        assert.deepEqual(rows.map(r => [r.label, r.recommended]), [['$(star-full) NIT', true], ['Qixuan', false]]);
        assert.equal(rows[0].description, 'ja · 5 MB · quick on any computer');
        assert.match(rows[0].detail, /^Recommended here: this computer has no GPU for DiffSinger, and it sings Japanese quickly on the CPU\. Fetched/);
        assert.equal(rows[1].description, 'ja, en, zh · 300 MB · slow here: no GPU');
    });

    it('recommends nothing for a score in a language the quick voice does not sing, nor on a GPU, nor where the machine is not known', () => {
        assert.ok(offerRows([qixuan, sinsy], new Set(), noGpu, 'en').every(r => !r.recommended));
        assert.equal(offerRows([qixuan, sinsy], new Set(), noGpu, 'ja')[0].offer, sinsy);
        const gpu = offerRows([qixuan, sinsy], new Set(['diffsinger/Qixuan']), { gpus: ['RTX'], auto: 'DirectML' });
        assert.deepEqual(gpu.map(r => [r.label, r.description]), [['Qixuan', 'ja, en, zh · 300 MB · on your GPU (RTX) · installed'], ['NIT', 'ja · 5 MB · quick on any computer']]);
        assert.deepEqual(offerRows([qixuan, sinsy], new Set(), undefined).map(r => [r.label, r.description, r.recommended]), [['Qixuan', 'ja, en, zh · 300 MB', false], ['NIT', 'ja · 5 MB', false]]);
        // A Mac: CoreML has the vocoder, the CPU the rest; nothing is pressed on it.
        const mac = offerRows([qixuan, sinsy], new Set(), { gpus: [], auto: 'CoreML' });
        assert.deepEqual(mac.map(r => [r.label, r.description, r.recommended]), [['Qixuan', 'ja, en, zh · 300 MB · on the CPU here, CoreML for its vocoder', false], ['NIT', 'ja · 5 MB · quick on any computer', false]]);
    });

    it('adds up what each file has received, and reads what was installed', () => {
        const received = new Map<string, number>();
        assert.deepEqual(fetchLine('{"progress":{"folder":"Q","received":100,"size":200}}', received), { received: 100 });
        assert.deepEqual(fetchLine('{"progress":{"folder":"Q","received":200,"size":200}}', received), { received: 200 });
        assert.deepEqual(fetchLine('{"progress":{"folder":"voc","received":50,"size":80}}', received), { received: 250 });
        assert.deepEqual(fetchLine('{"installed":"diffsinger/Q","folders":["C:\\\\v\\\\Q"]}', received), { installed: 'diffsinger/Q', folders: ['C:\\v\\Q'] });
        assert.equal(fetchLine('not json', received), undefined);
        assert.equal(fetchLine('{"other":1}', received), undefined);
    });
});

// "Find Engines on This Computer" (the owner asked, 2026-11-18): the places are the engines' own
// programs' - VOICEVOX's README and main.ts, OpenUtau's PathManager - and nothing else is looked in.
describe('finding the engines where their programs put them', () => {
    const H = 'C:\\Users\\u';
    const env = { LOCALAPPDATA: `${H}\\AppData\\Local`, APPDATA: `${H}\\AppData\\Roaming` };
    const world = (files: string[], sep: string) => {
        const set = new Set(files);
        const exists = (p: string) => set.has(p) || files.some(f => f.startsWith(p + sep));
        const listDirs = (dir: string) => [...new Set(files.filter(f => f.startsWith(dir + sep)).map(f => f.slice(dir.length + 1).split(sep)).filter(parts => parts.length > 1).map(parts => parts[0]))];
        const listFiles = (dir: string) => files.filter(f => f.startsWith(dir + sep) && !f.slice(dir.length + 1).includes(sep)).map(f => f.slice(dir.length + 1));
        return { exists, listDirs, listFiles };
    };
    const find = (files: string[], platform = 'win32', home = H, e: Record<string, string | undefined> = env) => {
        const sep = platform === 'win32' ? '\\' : '/';
        const w = world(files, sep);
        return findEngines(platform, home, e, w.listDirs, w.exists, (...p: string[]) => p.join(sep), w.listFiles);
    };

    it('finds nothing on a computer with none, and never NEUTRINO', () => {
        assert.deepEqual(find([]), {});
        assert.deepEqual(find(['C:\\NEUTRINO\\bin\\neutrino.exe', `${H}\\Documents\\OpenUtau\\Singers\\utau\\readme.txt`]), {});
    });

    it('finds VOICEVOX as its installer leaves it: the engine in the folder, or downloaded into its user data', () => {
        assert.deepEqual(find([`${env.LOCALAPPDATA}\\Programs\\VOICEVOX\\vv-engine\\run.exe`]), { voicevoxFolder: `${env.LOCALAPPDATA}\\Programs\\VOICEVOX` });
        const downloaded = `${env.APPDATA}\\voicevox\\vvpp-engines\\VOICEVOX_Engine+074f`;
        assert.deepEqual(find([`${downloaded}\\run.exe`]), { voicevoxFolder: downloaded });
        // The folder's own engine first; a folder of the downloads that holds no engine is passed over.
        assert.equal(find([`${env.LOCALAPPDATA}\\Programs\\VOICEVOX\\vv-engine\\run.exe`, `${downloaded}\\run.exe`]).voicevoxFolder, `${env.LOCALAPPDATA}\\Programs\\VOICEVOX`);
        assert.deepEqual(find([`${env.APPDATA}\\voicevox\\vvpp-engines\\half\\engine_manifest.json`]), {});
    });

    it('finds OpenUtau\'s DiffSinger voices and a vocoder among its dependencies', () => {
        const data = `${H}\\Documents\\OpenUtau`;
        assert.deepEqual(find([`${data}\\Singers\\TIGER\\dsconfig.yaml`, `${data}\\Dependencies\\nsf_hifigan\\vocoder.yaml`, `${data}\\Dependencies\\other\\readme.txt`]),
            { diffsingerVoicesFolder: `${data}\\Singers`, diffsingerVocoderFolder: `${data}\\Dependencies\\nsf_hifigan` });
        // Documents kept in OneDrive: the usual folder, or the one the environment names.
        assert.deepEqual(find([`${H}\\OneDrive\\Documents\\OpenUtau\\Singers\\TIGER\\dsconfig.yaml`]), { diffsingerVoicesFolder: `${H}\\OneDrive\\Documents\\OpenUtau\\Singers` });
        assert.deepEqual(find(['D:\\OneDrive - Work\\Documents\\OpenUtau\\Singers\\TIGER\\dsconfig.yaml'], 'win32', H, { ...env, OneDriveCommercial: 'D:\\OneDrive - Work' }),
            { diffsingerVoicesFolder: 'D:\\OneDrive - Work\\Documents\\OpenUtau\\Singers' });
        // A voice of another kind there (UTAU: no dsconfig.yaml) does not make it a DiffSinger voices folder.
        assert.deepEqual(find([`${H}\\OneDrive\\Documents\\OpenUtau\\Singers\\Kura\\character.yaml`]), {});
    });

    it('finds UTAU voicebanks in OpenUtau\'s Singers, beside its DiffSinger voices or alone', () => {
        const singers = `${H}\\Documents\\OpenUtau\\Singers`;
        assert.deepEqual(find([`${singers}\\Teto\\oto.ini`]), { utauVoicesFolder: singers });
        // An oto.ini a folder down, as a multi-pitch bank keeps it; the name matched whatever its case.
        assert.deepEqual(find([`${singers}\\Ritsu\\A3\\OTO.INI`]), { utauVoicesFolder: singers });
        assert.deepEqual(find([`${singers}\\Teto\\oto.ini`, `${singers}\\TIGER\\dsconfig.yaml`]), { diffsingerVoicesFolder: singers, utauVoicesFolder: singers });
        // A DiffSinger voice alone does not make it an UTAU voices folder.
        assert.deepEqual(find([`${singers}\\TIGER\\dsconfig.yaml`]), { diffsingerVoicesFolder: singers });
        assert.deepEqual(find(['/Users/u/Library/OpenUtau/Singers/Teto/oto.ini'], 'darwin', '/Users/u', {}), { utauVoicesFolder: '/Users/u/Library/OpenUtau/Singers' });
    });

    it('looks in each system\'s own places', () => {
        assert.deepEqual(find(['/Applications/VOICEVOX.app/Contents/Resources/vv-engine/run', '/Users/u/Library/OpenUtau/Singers/T/dsconfig.yaml'], 'darwin', '/Users/u', {}),
            { voicevoxFolder: '/Applications/VOICEVOX.app/Contents/Resources', diffsingerVoicesFolder: '/Users/u/Library/OpenUtau/Singers' });
        assert.deepEqual(find(['/home/u/.config/voicevox/vvpp-engines/e/run', '/home/u/.local/share/OpenUtau/Singers/T/dsconfig.yaml'], 'linux', '/home/u', {}),
            { voicevoxFolder: '/home/u/.config/voicevox/vvpp-engines/e', diffsingerVoicesFolder: '/home/u/.local/share/OpenUtau/Singers' });
        assert.deepEqual(find(['/data/OpenUtau/Singers/T/dsconfig.yaml'], 'linux', '/home/u', { XDG_DATA_HOME: '/data' }), { diffsingerVoicesFolder: '/data/OpenUtau/Singers' });
    });
});
