// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria.Tests;

/// <summary>
/// The ear of the tests: the pitch a rendered voice carries during each note (normalised
/// autocorrelation over 46 ms windows, the median), against the note written.
/// </summary>
public static class PitchCheck
{
    public sealed record NoteResult(int Index, double Written, double? Sung, double Voiced);

    public static List<NoteResult> Of(SungAudio audio, SungScore score)
    {
        var results = new List<NoteResult>();
        int rate = audio.SampleRate, window = 2048, hop = 512;
        for (int i = 0; i < score.Notes.Count; i++)
        {
            var n = score.Notes[i];
            int a = (int)((n.Start + 0.05) * rate), b = (int)((n.End - 0.02) * rate);
            var f0s = new List<double>();
            int windows = 0;
            for (int s = a; s + window <= Math.Min(b, audio.Samples.Length); s += hop)
            {
                windows++;
                double f = Pitch(audio.Samples, s, window, rate);
                if (f > 0)
                {
                    f0s.Add(f);
                }
            }
            double? sung = null;
            if (f0s.Count > 0)
            {
                f0s.Sort();
                sung = 69 + 12 * Math.Log2(f0s[f0s.Count / 2] / 440.0);
            }
            results.Add(new NoteResult(i, n.Pitch, sung, windows == 0 ? 0 : (double)f0s.Count / windows));
        }
        return results;
    }

    /// <summary>The pitch (MIDI, null where unvoiced) of each 23 ms window, a window every 5 ms, from
    /// <paramref name="from"/> to <paramref name="to"/> seconds, none above <paramref name="maxHz"/>, and only where the
    /// window repeats itself by <paramref name="minCorrelation"/> or more. Breath shaped by a voice correlates too, over
    /// a millisecond or two and up to some 0.7: a whisper is told from a tone only with both raised.</summary>
    public static List<double?> Track(SungAudio audio, double from, double to, double maxHz = 1000, double minCorrelation = 0.6)
    {
        int rate = audio.SampleRate, window = rate / 1000 * 23, hop = rate / 200;
        var track = new List<double?>();
        for (int s = (int)(from * rate); s + window <= Math.Min((int)(to * rate), audio.Samples.Length); s += hop)
        {
            double f = Pitch(audio.Samples, s, window, rate, maxHz, minCorrelation);
            track.Add(f > 0 ? 69 + 12 * Math.Log2(f / 440.0) : null);
        }
        return track;
    }

    /// <summary>The loudness (RMS, dB) from <paramref name="from"/> to <paramref name="to"/> seconds.</summary>
    public static double Db(SungAudio audio, double from, double to)
    {
        int a = Math.Max(0, (int)(from * audio.SampleRate)), b = Math.Min(audio.Samples.Length, (int)(to * audio.SampleRate));
        double e = 0;
        for (int i = a; i < b; i++)
        {
            e += audio.Samples[i] * audio.Samples[i];
        }
        return 10 * Math.Log10(e / Math.Max(1, b - a) + 1e-12);
    }

    private static double Pitch(float[] x, int start, int n, int rate, double maxHz = 1000, double minCorrelation = 0.6)
    {
        double mean = 0;
        for (int i = 0; i < n; i++)
        {
            mean += x[start + i];
        }
        mean /= n;
        double e = 0;
        for (int i = 0; i < n; i++)
        {
            double v = x[start + i] - mean;
            e += v * v;
        }
        if (Math.Sqrt(e / n) < 0.005)
        {
            return 0;
        }
        int minLag = (int)(rate / maxHz), maxLag = rate / 70;
        double best = 0;
        int bestLag = 0;
        for (int lag = minLag; lag <= maxLag && lag < n / 2; lag++)
        {
            double r = Correlation(x, start, n, lag, mean);
            if (r > best)
            {
                best = r;
                bestLag = lag;
            }
        }
        if (best < minCorrelation || bestLag == 0)
        {
            return 0;
        }
        int half = bestLag / 2;
        if (half >= minLag && Correlation(x, start, n, half, mean) > best * 0.9)
        {
            bestLag = half;   // the octave above, nearly as strong: the true period
        }
        return (double)rate / bestLag;
    }

    private static double Correlation(float[] x, int start, int n, int lag, double mean)
    {
        double c = 0, e1 = 0, e2 = 0;
        for (int i = 0; i + lag < n; i++)
        {
            double u = x[start + i] - mean, v = x[start + i + lag] - mean;
            c += u * v;
            e1 += u * u;
            e2 += v * v;
        }
        return c / Math.Sqrt(e1 * e2 + 1e-12);
    }
}
