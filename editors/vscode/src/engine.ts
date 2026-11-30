// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

// The engine as a process: one resident `cantoria serve`, spoken to in JSON lines, and the
// voices it rendered, kept by their key under the extension's storage so a phrase is sung once
// per machine. No vscode here: the settings and the commands are extension.ts's.

import * as cp from 'child_process';
import * as fs from 'fs';
import * as path from 'path';
import * as readline from 'readline';
import { DefaultVoices, PlanAsk, Said, ServeAnswer, SingError, SingParameter, SingProgress, SingerPlan, parametersLine, planLine, CantoriaScore, SHUTDOWN_LINE, cancelLine, parseLine, requestLine, serveArgs, voiceKey } from './core';

/** A voice the engine rendered: the WAV's path, its length, its rate; and the credit the voice's terms
 *  ask of a published work, where Cantoria has it written down. */
export interface RenderedVoice { wav: string; duration: number; sampleRate: number; notes?: string[]; said?: Said[]; credit?: string }

/** How the engine is to run: the program, NEUTRINO's folder (its environment), the DiffSinger voices and vocoder folders, the GPU, the threads, the disk its renders may take. */
export interface EngineSetup { program: string; neutrinoFolder: string; voicesFolder: string; vocoderFolder: string; sinsyFolder: string; utauFolder: string; gpu: boolean; threads: number; cacheSizeMB: number }

/**
 * The resident engine: started on the first render, spoken to on stdin, answered on stdout one
 * line a request, in order. A request is named by its key and the WAV by it too, so a repeat
 * writes the same file. An engine that dies fails what it owed and starts again on the next
 * render.
 */
export class Engine {
    private child: cp.ChildProcess | undefined;
    private readonly pending = new Map<string, { resolve: (v: RenderedVoice) => void; reject: (e: Error) => void }>();
    private readonly done = new Map<string, RenderedVoice>();
    private readonly inFlight = new Map<string, Promise<RenderedVoice>>();
    /** The request a key's render went out as: a render let go of and asked again is another request. */
    private readonly requestOf = new Map<string, string>();
    /** The questions that are not renders (the settings a voice takes, who would sing a score), by their request. */
    private readonly asking = new Map<string, { resolve: (answer: ServeAnswer) => void; reject: (e: Error) => void }>();
    /** What each voice was found to take: it does not change while the engine runs. */
    private readonly taken = new Map<string, SingParameter[]>();
    /** Who hears how far a key's render is, while it is in flight. */
    private readonly hearing = new Map<string, Set<(p: SingProgress) => void>>();
    private requests = 0;
    /** What the engine said on its first line: its voices. */
    voices: string[] = [];
    /** Where the last DiffSinger render ran (`DirectML` or `CPU`), once one has; logged when it changes. */
    provider: string | undefined;

    constructor(readonly setup: EngineSetup, readonly outDir: string, private readonly log: (line: string) => void) {}

    get running(): boolean { return this.child !== undefined; }

    private start(): cp.ChildProcess {
        fs.mkdirSync(this.outDir, { recursive: true });
        const env = { ...process.env };
        if (this.setup.neutrinoFolder) { env.CANTORIA_NEUTRINO_DIR = this.setup.neutrinoFolder; } else { delete env.CANTORIA_NEUTRINO_DIR; }
        const args = serveArgs(this.outDir, this.setup.gpu, this.setup.threads, this.setup.voicesFolder, this.setup.vocoderFolder, this.setup.cacheSizeMB, this.setup.sinsyFolder, this.setup.utauFolder);
        // The bundled program is packed on Windows, where a VSIX carries no file modes: on Linux and
        // macOS it arrives without its execute bit, so it is given one before the first start.
        if (process.platform !== 'win32' && path.isAbsolute(this.setup.program)) {
            try { fs.chmodSync(this.setup.program, 0o755); } catch { /* a read-only install: spawn says so */ }
        }
        const child = cp.spawn(this.setup.program, args, { windowsHide: true, stdio: ['pipe', 'pipe', 'pipe'], env });
        this.child = child;
        readline.createInterface({ input: child.stdout! }).on('line', line => this.answer(line));
        readline.createInterface({ input: child.stderr! }).on('line', line => this.log(line));
        child.on('error', e => this.gone(child, `the engine could not start (${this.setup.program}): ${e.message}`));
        child.on('exit', (code, signal) => this.gone(child, `the engine exited (${signal ?? code})`));
        this.log(`engine: ${this.setup.program} ${args.join(' ')}`);
        return child;
    }

    private answer(line: string): void {
        const answer = parseLine(line);
        if (!answer) { this.log(line); return; }
        if (answer.ready) {
            this.voices = answer.voices ?? [];
            this.log(`engine ready (${answer.backend ?? '?'}): ${this.voices.join(', ') || 'no voice installed'}`);
            return;
        }
        if (answer.progress) {
            const { id, toSing, sung } = answer.progress;
            for (const [key, request] of this.requestOf) {
                if (request !== id) { continue; }
                for (const hear of this.hearing.get(key) ?? []) { try { hear({ toSing, sung }); } catch { /* the listener's own */ } }
                break;
            }
            return;
        }
        const asked = answer.id ? this.asking.get(answer.id) : undefined;
        if (asked && answer.id) {
            this.asking.delete(answer.id);
            if (answer.error) { asked.reject(new Error(answer.error)); } else { asked.resolve(answer); }
            return;
        }
        const waiting = answer.id ? this.pending.get(answer.id) : undefined;
        if (!waiting || !answer.id) { return; }
        this.pending.delete(answer.id);
        for (const [key, id] of this.requestOf) { if (id === answer.id) { this.requestOf.delete(key); break; } }
        if (answer.provider && answer.provider !== this.provider) {
            this.provider = answer.provider;
            this.log(`diffsinger: the models run on ${answer.provider}`);
        }
        if (answer.error || !answer.wav) {
            const message = answer.error ?? 'the engine answered no WAV';
            waiting.reject(new SingError(answer.problem ?? { kind: 'failed', message }));
        }
        else { waiting.resolve({ wav: answer.wav, duration: answer.duration ?? 0, sampleRate: answer.sampleRate ?? 0, notes: answer.notes, ...(answer.said ? { said: answer.said } : {}), ...(answer.credit ? { credit: answer.credit } : {}) }); }
    }

    private gone(child: cp.ChildProcess, why: string): void {
        if (this.child !== child) { return; }
        this.child = undefined;
        this.log(why);
        for (const waiting of this.pending.values()) { waiting.reject(new Error(why)); }
        this.pending.clear();
        for (const asked of this.asking.values()) { asked.reject(new Error(why)); }
        this.asking.clear();
        this.taken.clear();
        this.requestOf.clear();
    }

    /** Lets go of the render of `key`: the engine stops at its next phrase, keeping the phrases it
     *  sang, and whoever waits for it hears `cancelled` now. A render not in flight: nothing. */
    cancel(key: string): void {
        const id = this.requestOf.get(key);
        const waiting = id ? this.pending.get(id) : undefined;
        if (!id || !waiting) { return; }
        this.requestOf.delete(key);
        this.pending.delete(id);
        this.inFlight.delete(key);
        waiting.reject(new Error('cancelled'));
        try { this.child?.stdin!.write(cancelLine(id)); } catch { /* gone */ }
    }

    /** The voice for `score` in `voice` (the engine's own name for it; `id` its `engine/name`, what
     *  the render is keyed by): at once when it was sung before (the file still there), else when
     *  the engine has sung it; a second ask while it is in flight joins the first. */
    sing(score: CantoriaScore, voice: string, id = voice, voicevoxUrl?: string, onProgress?: (p: SingProgress) => void): { key: string; rendered: Promise<RenderedVoice>; cached: boolean } {
        const key = voiceKey(score, id);
        const output = path.join(this.outDir, `${key}.wav`);
        const hit = this.done.get(key);
        if (hit && fs.existsSync(hit.wav)) {
            try { const now = new Date(); fs.utimesSync(hit.wav, now, now); } catch { /* the engine's trim goes by this: only a cache */ }
            return { key, rendered: Promise.resolve(hit), cached: true };
        }
        let rendered = this.inFlight.get(key);
        if (!rendered) {
            const asked: Promise<RenderedVoice> = this.request(key, score, voice, output, voicevoxUrl).then(v => { this.done.set(key, v); return v; });
            rendered = asked;
            this.inFlight.set(key, asked);
            asked.finally(() => { if (this.inFlight.get(key) === asked) { this.inFlight.delete(key); } }).catch(() => undefined);
        }
        // `onProgress` hears how far the render is until it lands (a second asker of a render in
        // flight hears it from where it is): what there is to sing anew, then each phrase sung.
        if (onProgress) {
            const heard = this.hearing.get(key) ?? new Set();
            this.hearing.set(key, heard);
            heard.add(onProgress);
            const over = () => { heard.delete(onProgress); if (heard.size === 0 && this.hearing.get(key) === heard) { this.hearing.delete(key); } };
            rendered.then(over, over);
        }
        return { key, rendered, cached: false };
    }

    private request(key: string, score: CantoriaScore, voice: string, output: string, voicevoxUrl?: string): Promise<RenderedVoice> {
        const child = this.child ?? this.start();
        const id = `${key}.${++this.requests}`;
        this.requestOf.set(key, id);
        return new Promise<RenderedVoice>((resolve, reject) => {
            this.pending.set(id, { resolve, reject });
            child.stdin!.write(requestLine(id, score, voice, output, voicevoxUrl), e => {
                if (e) { this.pending.delete(id); reject(e); }
            });
        });
    }

    /** The settings `voice` takes in a score's `sing` (the engine's own name for the voice): asked
     *  of the engine once a voice, in its turn among the renders. */
    parameters(voice: string): Promise<SingParameter[]> {
        const known = this.taken.get(voice);
        if (known) { return Promise.resolve(known); }
        const child = this.child ?? this.start();
        const id = `parameters.${++this.requests}`;
        return new Promise<SingParameter[]>((resolve, reject) => {
            this.asking.set(id, { resolve: answer => { const list = answer.parameters ?? []; this.taken.set(voice, list); resolve(list); }, reject });
            child.stdin!.write(parametersLine(id, voice), e => {
                if (e) { this.asking.delete(id); reject(e); }
            });
        });
    }

    /** Who would sing what is asked, without singing: asked of the engine each time (a voice may
     *  have been installed since), in its turn among the renders. It loads no model for it. */
    plan(asked: readonly PlanAsk[], defaults: DefaultVoices, voicevoxUrl?: string): Promise<SingerPlan> {
        const child = this.child ?? this.start();
        const id = `plan.${++this.requests}`;
        return new Promise<SingerPlan>((resolve, reject) => {
            this.asking.set(id, { resolve: answer => { if (answer.plan) { resolve(answer.plan); } else { reject(new Error('the engine answered no plan')); } }, reject });
            child.stdin!.write(planLine(id, asked, defaults, voicevoxUrl), e => {
                if (e) { this.asking.delete(id); reject(e); }
            });
        });
    }

    /** Forgets the rendered voices and deletes their files and the phrases they were laid from. */
    forget(): number {
        let removed = 0;
        this.done.clear();
        if (fs.existsSync(this.outDir)) {
            for (const name of fs.readdirSync(this.outDir)) {
                if (name.endsWith('.wav')) { try { fs.unlinkSync(path.join(this.outDir, name)); removed++; } catch { /* in use */ } }
            }
            try { fs.rmSync(path.join(this.outDir, 'phrases'), { recursive: true, force: true }); } catch { /* in use */ }
        }
        return removed;
    }

    /** Asks the engine to shut down (NEUTRINO's server with it) and lets go of it. */
    dispose(): void {
        const child = this.child;
        if (!child) { return; }
        this.gone(child, 'the engine was let go');
        try {
            child.stdin!.write(SHUTDOWN_LINE);
            child.stdin!.end();
        } catch { /* already gone */ }
        const timer = setTimeout(() => { try { child.kill(); } catch { /* gone */ } }, 3000);
        child.on('exit', () => clearTimeout(timer));
    }
}
