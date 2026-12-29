// Beat-synced datamosh. Keyframes at cuts are removed so shots smear together, and the end of
// every phrase repeats a short run of motion frames so the picture melts. The source is only read.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BeatDatamosh
{
  // The FFmpeg you already have comes first. Nothing downloads when there's one on your PATH that can do the job.
  static class Installed
  {
    public static string Find(string name, params string[] more)
    {
      var paths = new[] { Environment.GetEnvironmentVariable("PATH"), Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User), Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine) };
      var tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach (string item in paths.Where(x => x != null).SelectMany(x => x.Split(Path.PathSeparator)).Concat(more))
      {
        try { string dir = Environment.ExpandEnvironmentVariables(item.Trim().Trim('"')); if (dir == "" || !Path.IsPathRooted(dir)) continue; string f = Path.Combine(dir, name); if (tried.Add(f) && File.Exists(f) && Able(f)) return f; }
        catch { }
      }
      return null;
    }
    // Some small FFmpeg builds can't write these formats, so those are passed over.
    static bool Able(string f)
    {
      using (var p = Process.Start(new ProcessStartInfo(f, "-hide_banner -encoders") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
      { string all = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return p.ExitCode == 0 && all.Contains(" mpeg4 ") && all.Contains(" libx264 ") && all.Contains(" aac "); }
    }
  }

  public class Settings
  {
    public double Bpm = 148, Offset = 0;
    public double Every = 4;      // bars per phrase
    public double Melt = 1;       // bars that melt at the end of each phrase
    public int Loop = 8;          // frames of motion that repeat while it melts
    public double Smear = 1;      // share of cuts that smear, 0 to 1
    public double Scale = 2;      // working size against output size. Bigger means smaller blocks
    public int Damage = 3;        // mpeg4 quantiser, 3 clean to 31 crushed
    public int Style = 0;         // how the melt moves, see Styles
    public double Drop = -1;      // seconds, or -1. The phrase before it melts twice as long
    public Settings Copy() { return (Settings)MemberwiseClone(); }
    public string EncodeKey(string clip) { return string.Join("|", new object[] { clip, Bpm, Offset, Every, Smear, Scale, Damage }.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)).ToArray()); }
  }

  // Twelve ways to misremember a shot. Each one feeds the picture a different order of movement while it melts.
  public static class Styles
  {
    public static readonly string[] Names = { "Linger", "Drown", "Stammer", "Relapse", "Undertow", "Haunt", "Omen", "Hurry", "Scatter", "Pulse", "Tide", "Crowd" };
    public static readonly string[] Why = { "One moment repeats and can't let go", "Sinks one way, a new way each beat", "Gets stuck on every movement", "One beat repeats, twice as fast each time", "What just happened, pulled backwards", "Moved by how this part began", "Moved by what comes after the melt", "Rushes ahead of itself", "Remembers it all in the wrong order", "Slips on the beat, then recovers", "Two beats forward, two beats back", "Two memories fighting for one picture" };
    public static Func<int, int> Move(int style, int start, int end, int reset, int count, int source, int other, int loop, double beat)
    {
      int n = end - start;
      switch (style)
      {
        case 1: return k => source + (int)((k - start) / beat) * 2 % Math.Max(2, loop);
        case 2: { int r = Math.Max(2, loop / 2); return k => start + (k - start) / r; }
        case 3: { int from = Math.Max(reset + 1, start - (int)beat); return k => { double left = 1 - (double)(k - start) / n; int stage = Math.Min(4, (int)Math.Floor(-Math.Log(left, 2) + 1e-9)); return from + (k - start) % Math.Max(1, (int)(beat / (1 << stage))); }; }
        case 4: { int span = Math.Max(1, start - reset - 1); return k => start - 1 - (k - start) % span; }
        case 5: { int span = start - reset - 1; return k => span > 3 ? reset + 1 + (k - start) % span : source + (k - start) % loop; }
        case 6: { int span = Math.Min((int)(2 * beat), count - end - 1); return k => span > 3 ? end + 1 + (k - start) % span : k; }
        case 7: { int room = Math.Max(4, Math.Min(count, end + (int)(2 * beat)) - start - 1); return k => { long i = k - start; return start + (int)((i + i * i * loop / (4L * n)) % room); }; }
        case 8: { var order = Enumerable.Range(start, n).ToArray(); var dice = new Random(n * 7919 + loop); for (int i = n - 1; i > 0; i--) { int j = Math.Max(0, i - dice.Next(Math.Min(i + 1, loop * 3))); int t = order[i]; order[i] = order[j]; order[j] = t; } return k => order[k - start]; }
        case 9: return k => { double at = (k - start) % beat; return at < beat / 2 ? source + (int)at % Math.Max(2, loop / 2) : k; };
        case 10: { int span = Math.Max(2, Math.Min((int)(2 * beat), start - reset - 1)), from = start - span; return k => { int i = (k - start) % (2 * span); return from + (i < span ? i : 2 * span - 1 - i); }; }
        case 11: return k => ((k - start) & 1) == 0 ? k : other + (k - start) / 2 % loop;
        default: return k => source + (k - start) % loop;
      }
    }
  }

  public class VideoInfo { public string Path; public double Seconds; public long Num, Den; public int Width, Height; public bool Audio; public string Song; public double Fps { get { return (double)Num / Den; } } }

  public class Moshed : IDisposable
  {
    public string Folder, Base, Key;
    public long[] At, End; public bool[] IsKey; public long Header; public double[] Diff; public List<int> Resets; public int Cuts;
    public void Dispose() { try { Directory.Delete(Folder, true); } catch { } }
  }

  public class Engine
  {
    const int W = 160, H = 120;
    public readonly string FFmpeg;
    public Engine(string ffmpeg) { FFmpeg = ffmpeg; }
    static string N(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }
    static string Quote(string s) { return "\"" + s.Replace("\"", "\\\"") + "\""; }

    string Run(string args, CancellationToken stop, Action<byte[], int> onData, Action<string> onLine)
    {
      var p = new Process();
      p.StartInfo = new ProcessStartInfo(FFmpeg, "-hide_banner -nostdin " + args)
      { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardErrorEncoding = Encoding.UTF8 };
      var err = new StringBuilder();
      p.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e)
      {
        if (e.Data == null) return;
        lock (err) { err.AppendLine(e.Data); if (err.Length > 20000) err.Remove(0, 10000); }
        if (onLine != null) onLine(e.Data);
      };
      p.Start(); p.BeginErrorReadLine();
      using (stop.Register(delegate { try { p.Kill(); } catch { } }))
      {
        var buf = new byte[1 << 16]; int n; var o = p.StandardOutput.BaseStream;
        while ((n = o.Read(buf, 0, buf.Length)) > 0) if (onData != null) onData(buf, n);
        p.WaitForExit();
      }
      int code = p.ExitCode; p.Dispose();
      stop.ThrowIfCancellationRequested();
      string text; lock (err) text = err.ToString();
      if (code != 0)
      {
        string last = text.Trim().Split('\n').LastOrDefault() ?? "";
        throw new Exception("FFmpeg stopped. " + last.Trim());
      }
      return text;
    }

    public VideoInfo Probe(string path, CancellationToken stop)
    {
      var frame = new StringBuilder();
      string text = Run("-i " + Quote(path) + " -map 0:v:0 -frames:v 1 -f framecrc -", stop, (b, n) => frame.Append(Encoding.ASCII.GetString(b, 0, n)), null);
      var tb = Regex.Match(frame.ToString(), @"#tb 0: (\d+)/(\d+)"); var dim = Regex.Match(frame.ToString(), @"#dimensions 0: (\d+)x(\d+)");
      var d = Regex.Match(text, @"Duration: (\d+):(\d+):(\d+(?:\.\d+)?)");
      if (!tb.Success || !dim.Success) throw new Exception("There's no video in that file.");
      if (!d.Success) throw new Exception("The length of that video couldn't be read. Export it as an mp4 and try again.");
      return new VideoInfo
      {
        Path = path, Den = long.Parse(tb.Groups[1].Value), Num = long.Parse(tb.Groups[2].Value), Width = int.Parse(dim.Groups[1].Value), Height = int.Parse(dim.Groups[2].Value),
        Seconds = int.Parse(d.Groups[1].Value) * 3600 + int.Parse(d.Groups[2].Value) * 60 + double.Parse(d.Groups[3].Value, CultureInfo.InvariantCulture),
        Audio = Regex.IsMatch(text.Split(new[] { "Output #0" }, StringSplitOptions.None)[0], @"Stream #0:\d+.*: Audio:")
      };
    }

    static double Median(IEnumerable<double> a) { var s = a.OrderBy(x => x).ToArray(); return s[s.Length >> 1]; }
    public static List<int> FindCuts(IList<double> d)
    {
      var cuts = new List<int>();
      for (int i = 3; i < d.Count - 2; i++)
      {
        if (d[i] <= 14) continue;
        int a = Math.Max(1, i - 12), b = Math.Min(d.Count, i + 13);
        if (d[i] > 2.5 * Median(d.Skip(a).Take(b - a)) && (cuts.Count == 0 || i - cuts[cuts.Count - 1] > 5)) cuts.Add(i);
      }
      return cuts;
    }

    // For each output frame, which coded frame to use.
    public static int[] Plan(int count, bool[] isKey, double[] diff, List<int> resets, HashSet<int> clean, double fps, double bar, double every, double melt, int loop, int style = 0, int drop = -1)
    {
      var keep = new HashSet<int>(resets); keep.UnionWith(clean);
      var o = new int[count];
      for (int k = 0; k < count; k++) o[k] = isKey[k] && !keep.Contains(k) && k + 1 < count ? k + 1 : k;
      if (melt <= 0) return o;
      var score = new double[Math.Max(0, count - loop)];
      for (int s = 0; s < score.Length; s++)
      {
        double sum = 0; bool bad = false;
        for (int j = s; j < s + loop; j++) { sum += diff[j]; bad |= isKey[j] || diff[j] > 14; }
        score[s] = bad ? -1 : sum / loop;
      }
      var strong = new List<int>();
      foreach (int s in Enumerable.Range(0, score.Length).OrderByDescending(x => score[x]))
      {
        if (score[s] < 0 || strong.Count == 10) break;
        if (strong.All(g => Math.Abs(g - s) > 120)) strong.Add(s);
      }
      if (strong.Count == 0) return o;
      for (int n = 0; n < resets.Count; n++)
      {
        int r = resets[n], end = n + 1 < resets.Count ? resets[n + 1] : count; double held = drop >= 0 && end == drop ? Math.Min(every, melt * 2) : melt;
        int start = (int)Math.Floor(r + (every - held) * bar * fps + .5); if (n == 0 && resets.Count > 1 && end - r < .95 * every * bar * fps) start = end - (int)(held * bar * fps);
        if (start >= end) continue;
        start = Math.Max(start, r + 1);
        int best = -1;
        for (int s = Math.Max(r + 1, start - 60); s < Math.Min(start + 30, score.Length); s++) if (best < 0 || score[s] > score[best]) best = s;
        int source = best >= 0 && score[best] > 5 ? best : strong[n % strong.Count];
        var move = Styles.Move(style, start, end, r, count, source, strong[(n + 1) % strong.Count], loop, bar * fps / 4);
        for (int k = start; k < end; k++) { int m = Math.Max(1, Math.Min(count - 1, move(k))); if (isKey[m]) m = m + 1 < count && !isKey[m + 1] ? m + 1 : source; o[k] = m; }
      }
      return o;
    }

    static string Source(VideoInfo v, double start, double length)
    {
      return (start > 0 ? "-ss " + N(start) + " " : "") + (length > 0 ? "-t " + N(length) + " " : "") + "-i " + Quote(v.Path) + " ";
    }
    static int Even(double x) { return Math.Max(16, (int)Math.Round(x / 2) * 2); }
    // Output is capped at 1080 on the short side.
    public static void OutputSize(VideoInfo v, out int w, out int h)
    {
      double k = Math.Min(1, 1080.0 / Math.Min(v.Width, v.Height)); w = Even(v.Width * k); h = Even(v.Height * k);
    }

    public Moshed Encode(VideoInfo v, double start, double length, Settings s, CancellationToken stop, Action<double> progress)
    {
      var m = new Moshed(); m.Folder = Path.Combine(Path.GetTempPath(), "datamosh-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(m.Folder);
      try
      {
        string src = Source(v, start, length), rate = v.Num + "/" + v.Den; double total = length > 0 ? length : v.Seconds, fps = v.Fps;
        var diff = new List<double>(); byte[] last = null, cur = new byte[W * H]; int fill = 0;
        Run("-v error " + src + "-map 0:v:0 -r " + rate + " -vf scale=" + W + ":" + H + ":flags=fast_bilinear,format=gray -f rawvideo -", stop, delegate (byte[] b, int n)
            {
            for (int i = 0; i < n;)
            {
            int c = Math.Min(W * H - fill, n - i); Buffer.BlockCopy(b, i, cur, fill, c); fill += c; i += c;
            if (fill < W * H) continue;
            long sum = 0; if (last != null) for (int k = 0; k < W * H; k++) sum += Math.Abs(cur[k] - last[k]);
            diff.Add((double)sum / (W * H)); var t = last ?? new byte[W * H]; last = cur; cur = t; fill = 0;
            if (diff.Count % 30 == 0) progress(.3 * Math.Min(1, diff.Count / fps / total));
            }
            }, null);
        if (diff.Count < 4) throw new Exception("That clip is too short to datamosh.");
        var cuts = FindCuts(diff); double bar = 240 / s.Bpm; m.Cuts = cuts.Count; m.Resets = new List<int> { 0 };
        for (int i = 0; ; i++) { int f = (int)Math.Floor((s.Offset + i * s.Every * bar) * fps + .5); if (f >= diff.Count) break; if (f > 0) m.Resets.Add(f); }
        var keys = cuts.Concat(m.Resets).Distinct().OrderBy(x => x).ToList();
        int w, h; OutputSize(v, out w, out h); int ew = Even(w * s.Scale), eh = Even(h * s.Scale);
        m.Base = Path.Combine(m.Folder, "base.m4v"); string list = string.Join(",", keys.Select(k => Math.Max(0, (k - .4) / fps).ToString("0.00000", CultureInfo.InvariantCulture)).ToArray());
        if (list.Length > 25000) throw new Exception("That video has too many cuts to do in one go. Split it into shorter parts.");
        Run("-v error -stats " + src + "-map 0:v:0 -r " + rate + " -vf scale=" + ew + ":" + eh + ":flags=bicubic,setsar=1 -c:v mpeg4 -q:v " + s.Damage + " -g 99999 -bf 0 -strict -2 -sc_threshold 1000000000 -pix_fmt yuv420p -force_key_frames " + list + " -f m4v " + Quote(m.Base),
            stop, null, Progress(x => progress(.3 + .7 * Math.Min(1, x / total))));
        Index(m); m.Diff = diff.Concat(Enumerable.Repeat(0.0, Math.Max(0, m.At.Length - diff.Count))).ToArray();
        return m;
      }
      catch { m.Dispose(); throw; }
    }

    static Action<string> Progress(Action<double> seconds)
    {
      return delegate (string line)
      {
        var t = Regex.Matches(line, @"time=(\d+):(\d+):(\d+(?:\.\d+)?)"); if (t.Count == 0) return; var g = t[t.Count - 1].Groups;
        seconds(int.Parse(g[1].Value) * 3600 + int.Parse(g[2].Value) * 60 + double.Parse(g[3].Value, CultureInfo.InvariantCulture));
      };
    }

    // Finds every coded frame without loading the whole file.
    static void Index(Moshed m)
    {
      var at = new List<long>(); var end = new List<long>(); var key = new List<bool>(); long pos = 0; uint window = 0xffffffff; int wantType = 0; bool open = false;
      using (var f = new FileStream(m.Base, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
      {
        var b = new byte[1 << 20]; int n;
        while ((n = f.Read(b, 0, b.Length)) > 0) for (int i = 0; i < n; i++, pos++)
        {
          if (wantType == 1) { key.Add(b[i] >> 6 == 0); wantType = 0; }
          window = window << 8 | b[i];
          if (window == 0x1b6) { if (open) end.Add(pos - 3); at.Add(pos - 3); open = true; wantType = 1; }
          else if (open && (window == 0x1b0 || window == 0x1b3 || window >> 8 == 1 && (window & 0xff) == 0)) { end.Add(pos - 3); open = false; }
        }
        if (open) end.Add(pos);
      }
      if (at.Count == 0) throw new Exception("No frames came out of that video.");
      m.At = at.ToArray(); m.End = end.ToArray(); m.IsKey = key.ToArray(); m.Header = at[0];
    }

    public string Mosh(Moshed m, Settings s, double fps, CancellationToken stop)
    {
      string path = Path.Combine(m.Folder, "mosh-" + Guid.NewGuid().ToString("N") + ".m4v"); int count = m.At.Length;
      var clean = new HashSet<int>(Enumerable.Range(0, count).Where(k => m.IsKey[k] && m.Resets.Any(r => r > 0 && k > r && k <= r + 3))); // a cut just after the beat would smear over the clean picture
      var cuts = Enumerable.Range(0, count).Where(k => m.IsKey[k] && !clean.Contains(k) && !m.Resets.Contains(k)).ToList();
      // Spread the cuts that stay clean evenly through the video.
      for (int i = 0; i < cuts.Count; i++) if (Math.Floor((i + 1) * s.Smear + 1e-9) <= Math.Floor(i * s.Smear + 1e-9)) clean.Add(cuts[i]);
      var order = Plan(count, m.IsKey, m.Diff, m.Resets.Where(r => r < count).ToList(), clean, fps, 240 / s.Bpm, s.Every, Math.Min(s.Melt, s.Every), s.Loop, s.Style, s.Drop < 0 ? -1 : m.Resets.Where(r => r > 0).OrderBy(r => Math.Abs(r - s.Drop * fps)).FirstOrDefault(r => Math.Abs(r - s.Drop * fps) < 3) - (m.Resets.Any(r => r > 0 && Math.Abs(r - s.Drop * fps) < 3) ? 0 : 1));
      using (var f = new FileStream(m.Base, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16)) using (var o = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20))
      {
        var b = new byte[1 << 20]; Copy(f, o, 0, m.Header, b);
        foreach (int k in order) { stop.ThrowIfCancellationRequested(); Copy(f, o, m.At[k], m.End[k], b); }
      }
      return path;
    }
    static void Copy(Stream f, Stream o, long a, long z, byte[] b)
    {
      f.Position = a; long left = z - a;
      while (left > 0) { int n = f.Read(b, 0, (int)Math.Min(left, b.Length)); if (n <= 0) throw new Exception("A temporary file was cut short. Check that the disk isn't full."); o.Write(b, 0, n); left -= n; }
    }

    // Decodes to small BGR frames for the preview window.
    public List<byte[]> Frames(string input, bool raw, VideoInfo v, double start, double length, int w, int h, double fps, CancellationToken stop)
    {
      var list = new List<byte[]>(); int size = w * h * 3, fill = 0; var cur = new byte[size];
      string src = raw ? "-f m4v -i " + Quote(input) + " " : Source(v, start, length), time = raw ? "settb=1/" + v.Num + ",setpts=N*" + v.Den + "," : "";
      Run("-v error " + src + "-map 0:v:0 -an -vf \"" + time + "fps=" + N(fps) + ",scale=" + w + ":" + h + ":flags=area,setsar=1\" -f rawvideo -pix_fmt bgr24 -", stop, delegate (byte[] b, int n)
          {
          for (int i = 0; i < n;) { int c = Math.Min(size - fill, n - i); Buffer.BlockCopy(b, i, cur, fill, c); fill += c; i += c; if (fill == size) { list.Add(cur); cur = new byte[size]; fill = 0; } }
          }, null);
      return list;
    }

    public void Wav(string song, string wav, CancellationToken stop) { Run("-v error -y -i " + Quote(song) + " -af volume=0.6 -ac 2 -ar 44100 -f wav " + Quote(wav), stop, null, null); }
    public void Sound(VideoInfo v, double start, double length, string wav, CancellationToken stop)
    {
      Run("-v error -y " + (v.Song == null ? Source(v, start, length) : Source(new VideoInfo { Path = v.Song }, start, length)) + "-map 0:a:0 -af apad -t " + N(length) + " -ac 2 -ar 44100 -c:a pcm_s16le " + Quote(wav), stop, null, null);
    }

    public float[] Hear(VideoInfo v, CancellationToken stop)
    {
      var all = new MemoryStream(); Run("-v error -t 600 -i " + Quote(v.Song ?? v.Path) + " -map 0:a:0 -ac 1 -ar " + Listen.Rate + " -f f32le -", stop, (b, n) => all.Write(b, 0, n), null);
      var x = new float[all.Length / 4]; Buffer.BlockCopy(all.GetBuffer(), 0, x, 0, x.Length * 4); return x;
    }

    public void Export(VideoInfo v, Settings s, string output, CancellationToken stop, Action<string, double> progress, double start = 0, double length = 0, bool silent = false)
    {
      string temp = Path.Combine(Path.GetDirectoryName(output), "." + Path.GetFileNameWithoutExtension(output) + " " + Guid.NewGuid().ToString("N").Substring(0, 6) + ".part");
      try
      {
        using (var m = Encode(v, start, length, s, stop, x => progress("Reading the video", x * .6)))
        {
          progress("Moshing", .62); string mosh = Mosh(m, s, v.Fps, stop); int w, h; OutputSize(v, out w, out h);
          Run("-v error -stats -y -f m4v -i " + Quote(mosh) + " " + (v.Song == null ? Source(v, start, length) : "-i " + Quote(v.Song) + " ") + "-map 0:v:0 " + (silent ? "" : "-map 1:a:0? ") + (v.Song == null ? "" : "-t " + N(m.At.Length / v.Fps) + " ") + "-vf \"settb=1/" + v.Num + ",setpts=N*" + v.Den + ",scale=" + w + ":" + h + ":flags=" + (s.Scale > 1 ? "area" : "bicubic") + ",setsar=1\" -r " + v.Num + "/" + v.Den +
              " -c:v libx264 -preset veryfast -crf 16 -g 30 -pix_fmt yuv420p -c:a aac -b:a 256k -movflags +faststart -f mp4 " + Quote(temp), stop, null, Progress(x => progress("Exporting", .65 + .35 * Math.Min(1, x / (length > 0 ? length : v.Seconds)))));
        }
        if (File.Exists(output)) throw new Exception("A file with that name showed up while exporting. Try again.");
        File.Move(temp, output);
      }
      finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
    }

    public static string FreeName(string folder, string input, double bpm)
    {
      string name = Path.GetFileNameWithoutExtension(input) + " datamosh " + N(bpm) + "bpm";
      for (int n = 1; ; n++) { string f = Path.Combine(folder, name + (n > 1 ? " " + n : "") + ".mp4"); if (!File.Exists(f)) return f; }
    }
  }
}
