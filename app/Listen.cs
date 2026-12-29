// Finds the tempo, the beat and the drop in a song.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BeatDatamosh
{
  public class Heard { public double Bpm, First, Drop, Sure; }

  public static class Listen
  {
    public const int Rate = 11025; const int N = 512, Hop = 64;   // one step is 5.8 ms

    public static Heard To(float[] x)
    {
      int n = (x.Length - N) / Hop; if (n < 6 * Rate / Hop) return null;
      double step = (double)Hop / Rate; var flux = new double[n]; var low = new double[n]; var loud = new double[n]; var last = new double[N / 2]; var window = Enumerable.Range(0, N).Select(i => .5 - .5 * Math.Cos(2 * Math.PI * i / N)).ToArray(); var re = new double[N]; var im = new double[N];
      for (int t = 0; t < n; t++)
      {
        for (int i = 0; i < N; i++) { re[i] = x[t * Hop + i] * window[i]; im[i] = 0; }
        Fft(re, im);
        for (int k = 1; k < N / 2; k++)
        {
          double p = Math.Sqrt(re[k] * re[k] + im[k] * im[k]), m = Math.Log(1 + 10 * p), d = m - last[k]; last[k] = m; loud[t] += p * p;
          if (d > 0) { flux[t] += d; if (k <= 6) low[t] += d; }   // the first six bins are about 20 to 130 Hz, where the kick and 808 sit
        }
      }
      if (loud.Max() < 1e-6) return null;
      var on = Sharpen(flux); var kick = Sharpen(low); double om = Mean(on) + 1e-9; for (int t = 0; t < n; t++) on[t] /= om;
      double km = Mean(kick) + 1e-9; for (int t = 0; t < n; t++) { kick[t] /= km; on[t] += kick[t]; }

      // Tempo: how well the song lines up with itself one, two and four beats later.
      double best = 0, bestBpm = 0; var all = new List<double>();
      var ac = Correlate(on, (int)(4.2 * 60 / 65 / step) + 2);
      for (double b = 65; b <= 200; b += .25)
      {
        double lag = 60 / b / step, s = At(ac, lag) + .8 * At(ac, 2 * lag) + .9 * At(ac, 4 * lag) + .3 * At(ac, lag / 2), l = Math.Log(b / 135, 2); s *= Math.Exp(-l * l / (2 * .55 * .55)); all.Add(s);
        if (s > best) { best = s; bestBpm = b; }
      }
      // Fine tune over the whole song, where a small error in tempo would drift off the beat.
      double score = -1, bpm = bestBpm, phase = 0;
      foreach (double width in new[] { 1.0, .06 })
      {
        double centre = bpm, inc = width / 25; score = -1;
        for (double b = centre - width; b <= centre + width + 1e-9; b += inc) { double ph, s = Comb(on, 60 / b / step, out ph); if (s > score) { score = s; bpm = b; phase = ph; } }
      }
      if (Math.Abs(bpm - Math.Round(bpm)) < .04) bpm = Math.Round(bpm); else if (Math.Abs(bpm - Math.Round(bpm)) < .12) { double ph, s = Comb(on, 60 / Math.Round(bpm) / step, out ph); if (s > score * .97) { bpm = Math.Round(bpm); phase = ph; } }
      double beat = 60 / bpm / step;

      // Loudness per beat, then the drop: the biggest jump that stays up for 8 bars, on a bar line.
      int beats = (int)((n - phase) / beat); var e = new double[beats]; var bass = new double[beats];
      for (int i = 0; i < beats; i++) { int a = (int)(phase + i * beat), z = Math.Min(n, (int)(phase + (i + 1) * beat)); for (int t = Math.Max(0, a); t < z; t++) { e[i] += loud[t]; bass[i] += kick[t]; } }
      double top = e.OrderBy(v => v).ElementAt((int)(beats * .9)) + 1e-9, bt = bass.OrderBy(v => v).ElementAt((int)(beats * .9)) + 1e-9;
      var power = e.Select((v, i) => Math.Sqrt(Math.Min(1.5, v / top)) + .7 * Math.Min(1.5, bass[i] / bt)).ToArray();
      int levels = beats < 4 ? 0 : beats; var ahead = new double[levels]; for (int i = 0; i < levels; i++) ahead[i] = power.Skip(i).Take(Math.Min(32, beats - i)).Average();
      double most = ahead.Take(Math.Max(1, beats - 15)).Max() + 1e-9; var bar = new double[4];
      for (int i = 0; i < beats; i++) { int c = (int)(phase + i * beat); double k = 0; for (int t = Math.Max(0, c - 4); t <= Math.Min(n - 1, c + 4); t++) k = Math.Max(k, kick[t]); bar[i % 4] += k; }
      // The drop is a jump that lands near the loudest the song ever gets. An intro coming in is a jump too, but it lands lower.
      // Which beat is the one is settled together with it: kicks land hardest there, and drops land there.
      int one = Array.IndexOf(bar, bar.Max()), drop = -1; double bestAll = 0, jump = 0;
      for (int c = 0; c < 4; c++) for (int i = c; i + 16 <= beats; i += 4)
      {
        if (i < 16) continue; double j = ahead[i] - power.Skip(i - 16).Take(16).Average() + .3 * (power[i] - power[i - 1]) + .15 * (power.Skip(i).Take(4).Average() - power.Skip(i - 4).Take(4).Average());
        double v = j * Math.Pow(Math.Min(1, ahead[i] / most), 4) * (.6 + .4 * bar[c] / bar.Max()); if (v > bestAll) { bestAll = v; jump = j; drop = i; }
      }
      if (jump > .3) one = drop % 4; else drop = -1;
      double first = (phase + one * beat) * step + (N / 2.0) / Rate; while (first - 4 * beat * step > -.03) first -= 4 * beat * step; first = Math.Max(0, first);
      if (best / (Mean(all) + 1e-9) < 2.8 && bar.Min() > .85 * bar.Max()) return null;   // nothing that sounds like a beat
      return new Heard { Bpm = Math.Round(bpm, 2), First = first, Drop = drop < 0 ? -1 : (phase + drop * beat) * step + (N / 2.0) / Rate, Sure = best / (Mean(all) + 1e-9) };
    }

    static double Mean(IEnumerable<double> a) { return a.Average(); }
    static double[] Sharpen(double[] a)   // keep only what stands above the last and next tenth of a second
    {
      int w = 18; var sum = new double[a.Length + 1]; for (int i = 0; i < a.Length; i++) sum[i + 1] = sum[i] + a[i];
      return a.Select((v, i) => { int p = Math.Max(0, i - w), q = Math.Min(a.Length, i + w + 1); return Math.Max(0, v - (sum[q] - sum[p]) / (q - p)); }).ToArray();
    }
    static double[] Correlate(double[] a, int lags) { double m = Mean(a); var o = new double[lags]; for (int l = 1; l < lags; l++) { double s = 0; for (int i = l; i < a.Length; i++) s += (a[i] - m) * (a[i - l] - m); o[l] = Math.Max(0, s / (a.Length - l)); } return o; }
    static double At(double[] a, double i) { int k = (int)i; if (k + 2 >= a.Length || k < 1) return 0; return Math.Max(a[k], Math.Max(a[k + 1], k + 2 < a.Length ? a[k + 2] * .9 : 0)); }
    static double Comb(double[] a, double beat, out double phase)
    {
      var bins = new double[(int)Math.Ceiling(beat) + 1]; int n = (int)(a.Length / beat);
      for (int p = 0; p < beat; p++) { double s = 0; for (int i = 0; i < n; i++) { int k = (int)(p + i * beat); if (k < a.Length) s += Math.Min(a[k], 12); } bins[p] = s / n; }
      int m = Array.IndexOf(bins, bins.Max()); phase = m; return bins[m] + .5 * (bins[Math.Max(0, m - 1)] + bins[Math.Min(bins.Length - 1, m + 1)]);
    }
    static void Fft(double[] re, double[] im)
    {
      int n = re.Length; for (int i = 1, j = 0; i < n; i++) { int b = n >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; } }
      for (int len = 2; len <= n; len <<= 1) { double a = -2 * Math.PI / len; for (int k = 0; k < len / 2; k++) { double c = Math.Cos(a * k), s = Math.Sin(a * k); for (int i = k; i < n; i += len) { int q = i + len / 2; double r = re[q] * c - im[q] * s, m = re[q] * s + im[q] * c; re[q] = re[i] - r; im[q] = im[i] - m; re[i] += r; im[i] += m; } } }
    }
  }
}
