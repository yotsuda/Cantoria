// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria;

/// <summary>
/// How far a score is while it is sung: the seconds of music that have to be sung ANEW —
/// phrases kept from an earlier sing are laid in place and cost nothing, so they are not
/// counted — and how many of those seconds are done. A caller's bar that runs from 0 to
/// <see cref="ToSing"/> starts empty and is full when the score is.
/// </summary>
public readonly record struct SingProgress(double ToSing, double Sung);

/// <summary>
/// Where a singer says how far it is, for whoever asked the score of it to hear. The listener
/// follows the call through its awaits (an <see cref="AsyncLocal{T}"/>), so no singer's signature
/// carries it and a singer that wraps another (<see cref="PhrasedSinger"/>) passes it on unasked.
/// A singer that sings in phrases tells once before the first — what there is to sing — and
/// once after each phrase sung; one that does not tell says nothing, and the caller keeps its
/// own estimate.
/// </summary>
public static class SingReport
{
    private static readonly AsyncLocal<Action<SingProgress>?> Listener = new();

    /// <summary>Hears what is told from here until the answer is disposed.</summary>
    public static IDisposable Listen(Action<SingProgress> listener)
    {
        var before = Listener.Value;
        Listener.Value = listener;
        return new Scope(before);
    }

    private static readonly AsyncLocal<Action<Said>?> NoteListener = new();

    /// <summary>Hears, from here until the answer is disposed, what a singer has to SAY of the score
    /// it was given - a setting it does not take, a value it could not use (<see cref="Said"/>): for
    /// whoever wrote the score, each said once a sing.</summary>
    public static IDisposable ListenNotes(Action<Said> listener)
    {
        var before = NoteListener.Value;
        var said = new HashSet<string>(StringComparer.Ordinal);
        NoteListener.Value = thing => { lock (said) { if (!said.Add(thing.Key)) { return; } } listener(thing); };
        return new NoteScope(before);
    }

    /// <summary>Says a thing to whoever listens.</summary>
    public static void Say(Said said) => NoteListener.Value?.Invoke(said);

    /// <summary>
    /// From here until the answer is disposed, what is said of a part of the score that starts at its
    /// note <paramref name="by"/> (a phrase sung alone) speaks of the whole score's notes: each note
    /// counted on by <paramref name="by"/>.
    /// </summary>
    public static IDisposable Within(int by)
    {
        var before = NoteListener.Value;
        if (before is not null && by != 0)
        {
            NoteListener.Value = said => before(said.Shifted(by));
        }
        return new NoteScope(before);
    }

    private sealed class NoteScope(Action<Said>? before) : IDisposable
    {
        public void Dispose() => NoteListener.Value = before;
    }

    /// <summary>Tells the listener, if there is one.</summary>
    public static void Tell(double toSing, double sung) => Listener.Value?.Invoke(new SingProgress(toSing, sung));

    private sealed class Scope(Action<SingProgress>? before) : IDisposable
    {
        public void Dispose() => Listener.Value = before;
    }
}