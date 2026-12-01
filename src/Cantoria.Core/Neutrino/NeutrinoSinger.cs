// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using System.Diagnostics;
using System.Text;
using Cantoria.Audio;

namespace Cantoria.Neutrino;

/// <summary>
/// Sings through the user's NEUTRINO (STUDIO NEUTRINO, Tau v3.2.x, Windows), run as separate
/// processes: <c>musicXMLtoLabel.exe</c> turns the score into labels, <c>neutrino_server.exe</c>
/// is started once and kept for this object's life (the models load on the first render, about
/// 45 s on a GPU; after that a phrase renders in well under a second), and
/// <c>neutrino_client.exe</c> hands it one render at a time. The plain package has no server:
/// there <c>neutrino.exe</c> takes the same arguments and is run once a render, loading the
/// models each time (<see cref="NeutrinoOptions.HasServer"/> has the measured price).
/// <para>
/// NEUTRINO's client finds its server through the <em>parent process</em>: the server is bound
/// to the process that started it and the client must be a direct child of that same process.
/// Both are therefore started by this process, with the NEUTRINO folder as working directory and
/// paths relative to it — the form NEUTRINO's own scripts use. The work files go under
/// <c>output\cantoria\</c> inside that folder and are removed after each render unless
/// <see cref="NeutrinoOptions.KeepFiles"/>.
/// </para>
/// Nothing of NEUTRINO is copied or redistributed; see THIRD-PARTY-NOTICES.md.
/// </summary>
public sealed class NeutrinoSinger : ISinger, ISingParameters, ISingExpressions, IDisposable
{
    /// <summary>The frames of NEUTRINO's .f0 file, in ms: float32 Hz, 0 unvoiced (MEASURED 2026-12-01, v3.2.6:
    /// 500 frames for a phrase timed at 5.0 s).</summary>
    public const double F0FrameMs = 10;

    /// <summary>
    /// The expressions NEUTRINO is made to sing: its timing and pitch are files Cantoria can rewrite between
    /// its steps (docs/expressions-2026-11-29.md §2) — a crisp consonant lengthened in .timing.lab; a kobushi in
    /// .f0, with the written vibratos and bends; a breathOut fading its sound (PitchEdit). It has no input for
    /// breath or tension, and a frame of .f0 set to 0 is still sung on the note (MEASURED 2026-12-01: its
    /// strongest band 330 Hz, the note's): no whisper.
    /// </summary>
    public IReadOnlyList<string> SungExpressions { get; } = [Expressions.BreathOut, Expressions.Crisp, Expressions.Kobushi];

    private readonly NeutrinoOptions _options;
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    // The program a render goes to, and whether a server stands behind it: what the folder held
    // when this singer was made (NeutrinoOptions.HasServer).
    private readonly bool _served;
    private readonly string _program;
    private Process? _server;
    // The seconds a second of song took when last timed (NeutrinoOptions.RenderAllowance); null
    // until a render is.
    private double? _pace;
    private bool _disposed;

    /// <exception cref="ArgumentException">The options name no usable NEUTRINO (the message lists the problems).</exception>
    public NeutrinoSinger(NeutrinoOptions options)
    {
        var problems = options.Validate();
        if (problems.Count > 0)
        {
            throw new ArgumentException(string.Join("; ", problems), nameof(options));
        }
        _options = options;
        _served = options.HasServer;
        _program = options.RenderProgram;
    }

    public string Name => $"neutrino/{_options.Voice}";

    /// <summary>
    /// The setting NEUTRINO's own program takes that a score is offered (its v3 has no knob for
    /// breath or tension; what else it can be made to do is in its timing, pitch and spectrum
    /// files): <c>-S</c>, another of its voices as a support model, one value a render.
    /// </summary>
    /// <remarks>
    /// NOT OFFERED: <c>-f</c>, which its help calls "transpose (key)". It moves what is sung by
    /// that many semitones (MEASURED 2026-11-12, v3.2.6, an A4 held two seconds: 440.4 Hz with
    /// none, 527.5 with 3, 369.2 with -3), every note alike whatever the key — which a score has
    /// little use for, and which the caller does better itself, for every engine: Lily#'s singer
    /// line moves the notes along the key (up 3) or by octaves before any voice sees them
    /// (owner's decision 2026-11-12). It was offered as "transpose" for a day.
    /// </remarks>
    public IReadOnlyList<SingParameter> Parameters =>
    [
        new("support", SingScope.Voice, "Another NEUTRINO voice as a support model (NEUTRINO's -S)", Word: true,
            Values: NeutrinoOptions.Voices(_options.Folder).Where(v => !string.Equals(v, _options.Voice, StringComparison.OrdinalIgnoreCase)).ToList()),
    ];

    /// <summary>Lines NEUTRINO's programs printed during the last render, for a log.</summary>
    public string LastLog { get; private set; } = "";

    public async Task<SungAudio> SingAsync(SungScore score, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        score.ThrowIfNotSound();
        if (NeutrinoMusicXml.NotKanaProblem(score) is { } notKana)
        {
            throw new SingerException(notKana);
        }
        score = Expressions.Resolve(score, Name);
        await _oneAtATime.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            EnsureServer();
            string workRel = Path.Combine("output", "cantoria");
            string work = Path.Combine(_options.Folder, workRel);
            Directory.CreateDirectory(work);
            string id = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Environment.ProcessId;
            string Rel(string ext) => Path.Combine(workRel, id + ext);
            string Abs(string ext) => Path.Combine(_options.Folder, Rel(ext));
            var log = new StringBuilder();
            try
            {
                File.WriteAllText(Abs(".musicxml"), NeutrinoMusicXml.Write(score), new UTF8Encoding(false));

                var label = await Run("musicXMLtoLabel.exe",
                    [Rel(".musicxml"), Rel(".full.lab"), Rel(".mono.lab"), "-x", Path.Combine("settings", "dic")],
                    TimeSpan.FromMinutes(1), ct).ConfigureAwait(false);
                log.Append(label.Output);
                if (label.ExitCode != 0 || !File.Exists(Abs(".full.lab")))
                {
                    throw new SingerException("NEUTRINO could not read the score (musicXMLtoLabel exit "
                        + $"{label.ExitCode}):\n{label.Output.Trim()}");
                }

                var args = new List<string>
                {
                    Rel(".full.lab"), Rel(".timing.lab"), Rel(".f0"), Rel(".melspec"), Rel(".wav"),
                    _options.VoiceDirArgument, "-n", _options.Threads.ToString(),
                };
                if (_options.UseGpu)
                {
                    args.Add("-m");
                }
                args.Add("-t");
                // How the score asks to be sung, of what NEUTRINO takes (Parameters).
                var taken = SingSettings.Taken(score.Sing, Parameters, Name);
                if (taken.TryGetValue("support", out var support) && support.Word is { Length: > 0 } supportVoice)
                {
                    // A model's FOLDER, as the voice's own is given (measured on v3.2.6: a bare
                    // name is looked for as a path and not found).
                    args.Add("-S");
                    args.Add($"model\\{supportVoice}\\");
                }
                var timeout = _options.Allowance(score.End, _pace);
                var watch = Stopwatch.StartNew();

                // A join of like phonemes (ん after ん), or a crisp syllable's consonant: the timing
                // alone first, corrected, and the rest from it (NeutrinoTiming).
                string full = await File.ReadAllTextAsync(Abs(".full.lab"), ct).ConfigureAwait(false);
                var crisp = PitchEdit.CrispStarts(score.Notes).Select(s => s + NeutrinoMusicXml.LeadInSeconds).ToList();
                bool repeats = NeutrinoTiming.HasRepeats(full);
                if (repeats || crisp.Count > 0)
                {
                    var timing = await Run(_program, [.. args, "--skip-f0", "--skip-melspec", "--skip-wav"], timeout, ct, render: true).ConfigureAwait(false);
                    log.Append(timing.Output);
                    if (timing.ExitCode != 0 || !File.Exists(Abs(".timing.lab")))
                    {
                        throw Failure($"NEUTRINO did not time the score ({_program} exit {timing.ExitCode}):\n{timing.Output.Trim()}", timing.Output);
                    }
                    string predicted = await File.ReadAllTextAsync(Abs(".timing.lab"), ct).ConfigureAwait(false);
                    if (repeats)
                    {
                        predicted = NeutrinoTiming.AlignRepeats(full, predicted);
                    }
                    predicted = NeutrinoTiming.Crisp(predicted, crisp);
                    await File.WriteAllTextAsync(Abs(".timing.lab"), predicted, new UTF8Encoding(false), ct).ConfigureAwait(false);
                    args.Add("--skip-timing");
                }

                // The written vibratos and bends and a kobushi are the pitch: it alone next, edited
                // (PitchEdit), and the sound from it.
                PitchEdit? edit = null;
                if (PitchEdit.Writes(score.Notes))
                {
                    var pitch = await Run(_program, [.. args, "--skip-melspec", "--skip-wav"], timeout, ct, render: true).ConfigureAwait(false);
                    log.Append(pitch.Output);
                    if (pitch.ExitCode != 0 || !File.Exists(Abs(".f0")))
                    {
                        throw Failure($"NEUTRINO did not make the pitch ({_program} exit {pitch.ExitCode}):\n{pitch.Output.Trim()}", pitch.Output);
                    }
                    var f0 = await File.ReadAllBytesAsync(Abs(".f0"), ct).ConfigureAwait(false);
                    edit = PitchEdit.Of(score.Notes, f0.Length / 4, F0FrameMs, -NeutrinoMusicXml.LeadInSeconds * 1000, unvoice: false);
                    if (edit is not null)
                    {
                        for (int i = 0; i < edit.Frames; i++)
                        {
                            float hz = BitConverter.ToSingle(f0, i * 4);
                            BitConverter.TryWriteBytes(f0.AsSpan(i * 4, 4), (float)edit.Hz(i, hz));
                        }
                        await File.WriteAllBytesAsync(Abs(".f0"), f0, ct).ConfigureAwait(false);
                    }
                    if (!args.Contains("--skip-timing"))
                    {
                        args.Add("--skip-timing");
                    }
                    args.Add("--skip-f0");
                }

                var render = await Run(_program, args, timeout, ct, render: true).ConfigureAwait(false);
                log.Append(render.Output);
                if (render.ExitCode != 0 || !File.Exists(Abs(".wav")))
                {
                    throw Failure($"NEUTRINO did not sing ({_program} exit {render.ExitCode}):\n{render.Output.Trim()}", render.Output);
                }
                if (score.End > 0)
                {
                    // Half the pace before, half this render's: one slow render (the models
                    // loading) does not stand for every one after.
                    double pace = watch.Elapsed.TotalSeconds / score.End;
                    _pace = _pace is { } before ? (before + pace) / 2 : pace;
                }

                var audio = Wav.Read(await File.ReadAllBytesAsync(Abs(".wav"), ct).ConfigureAwait(false));
                int leadIn = (int)Math.Round(NeutrinoMusicXml.LeadInSeconds * audio.SampleRate);
                var trimmed = audio.Samples.Length > leadIn ? audio.Samples[leadIn..] : [];
                edit?.ScaleSamples(trimmed, audio.SampleRate, F0FrameMs, -NeutrinoMusicXml.LeadInSeconds * 1000);
                return new SungAudio(trimmed, audio.SampleRate);
            }
            finally
            {
                LastLog = log.ToString();
                if (!_options.KeepFiles)
                {
                    foreach (var ext in new[] { ".musicxml", ".full.lab", ".mono.lab", ".timing.lab", ".f0", ".melspec", ".wav" })
                    {
                        try { File.Delete(Abs(ext)); } catch (IOException) { /* a reader still has it; next time */ }
                    }
                }
            }
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    /// <summary>Starts the server if it is not running, and waits until it answers "READY".
    /// Nothing to start for a NEUTRINO without one: each render is its own run of neutrino.exe.</summary>
    private void EnsureServer()
    {
        if (!_served || _server is { HasExited: false })
        {
            return;
        }
        _server?.Dispose();
        var psi = new ProcessStartInfo(Path.Combine(_options.BinDir, "neutrino_server.exe"))
        {
            WorkingDirectory = _options.Folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        _server = Process.Start(psi) ?? throw NotStarted("neutrino_server.exe did not start");
        // Drain, or the server blocks on a full pipe.
        _server.OutputDataReceived += (_, _) => { };
        _server.ErrorDataReceived += (_, _) => { };
        _server.BeginOutputReadLine();
        _server.BeginErrorReadLine();
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (DateTime.UtcNow < deadline)
        {
            if (_server.HasExited)
            {
                throw NotStarted($"neutrino_server.exe exited with {_server.ExitCode} before it was ready");
            }
            var status = Run("neutrino_client.exe", ["--owner-pid", Environment.ProcessId.ToString(), "status"],
                TimeSpan.FromSeconds(10), CancellationToken.None).GetAwaiter().GetResult();
            if (status.ExitCode == 0 && status.Output.Contains("READY", StringComparison.Ordinal))
            {
                return;
            }
            Thread.Sleep(250);
        }
        throw NotStarted("neutrino_server.exe did not become ready within 60 s");
    }

    /// <summary>Stops the server at once, whatever it is doing; the next render starts another (EnsureServer).</summary>
    private void StopServer()
    {
        if (_server is null)
        {
            return;
        }
        try
        {
            if (!_server.HasExited)
            {
                _server.Kill(entireProcessTree: true);
                _server.WaitForExit(5000);
            }
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Gone already.
        }
        _server.Dispose();
        _server = null;
    }

    private readonly record struct Result(int ExitCode, string Output);

    /// <summary>NEUTRINO's own words when it could not make a phrase of the score: what it prints for
    /// lyrics it cannot read, and for a phrase it cannot sing.</summary>
    private const string PhraseFailedWords = "Failed to load phrase data";

    /// <summary>A render that failed: a phrase NEUTRINO could not make, said so where its words say so.</summary>
    private static SingerException Failure(string message, string output) => output.Contains(PhraseFailedWords, StringComparison.Ordinal)
        ? new SingerException(Said.Of(SaidKind.PhraseFailed, message, null, ("engine", "neutrino")))
        : new SingerException(message);

    /// <summary>A NEUTRINO program that did not start, or did not become ready.</summary>
    private static SingerException NotStarted(string message) => new(Said.Of(SaidKind.EngineNotStarted, message, null, ("engine", "neutrino")));

    /// <summary>Runs one of NEUTRINO's programs from the NEUTRINO folder and collects what it printed.
    /// A <paramref name="render"/> stopped (asked to, or out of time) stops the server with it.</summary>
    private async Task<Result> Run(string exe, IReadOnlyList<string> args, TimeSpan timeout, CancellationToken ct, bool render = false)
    {
        var psi = new ProcessStartInfo(Path.Combine(_options.BinDir, exe))
        {
            WorkingDirectory = _options.Folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }
        using var p = Process.Start(psi) ?? throw NotStarted($"{exe} did not start");
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timer.CancelAfter(timeout);
        try
        {
            await p.WaitForExitAsync(timer.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { p.Kill(); } catch (InvalidOperationException) { /* already gone */ }
            if (render && _served)
            {
                // The client stopped, the server sings on: it has no word for stopping a render,
                // and refuses the next while it does ("BUSY: inference is running. Please retry
                // after it finishes.", MEASURED 2026-11-18, v3.2.6). It is stopped too, and the
                // next render starts another: the models load again (seconds), where the rest of
                // the phrase can take minutes on a CPU.
                StopServer();
            }
            if (ct.IsCancellationRequested)
            {
                throw;
            }
            throw new SingerException(Said.Of(SaidKind.EngineTimeout, $"{exe} did not finish within {timeout.TotalSeconds:0} s", null, ("engine", "neutrino"), ("seconds", Math.Round(timeout.TotalSeconds))));
        }
        var output = (await stdout.ConfigureAwait(false)) + (await stderr.ConfigureAwait(false));
        return new Result(p.ExitCode, output);
    }

    /// <summary>Asks the server to shut down; kills it if it does not within a few seconds.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        if (_server is { HasExited: false })
        {
            try
            {
                Run("neutrino_client.exe", ["--owner-pid", Environment.ProcessId.ToString(), "shutdown"],
                    TimeSpan.FromSeconds(10), CancellationToken.None).GetAwaiter().GetResult();
                if (!_server.WaitForExit(5000))
                {
                    _server.Kill();
                }
            }
            catch (Exception e) when (e is SingerException or InvalidOperationException)
            {
                try { _server.Kill(); } catch (InvalidOperationException) { /* gone */ }
            }
        }
        _server?.Dispose();
        _oneAtATime.Dispose();
    }
}
