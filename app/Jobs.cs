// Lets an editor add-on use the app without its window. The add-on writes a small text file into
// %LOCALAPPDATA%\beat-datamosh\jobs and opens Datamosh.exe, which does the job and reports back in a .status file.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace BeatDatamosh
{
  static class Jobs
  {
    static string Folder { get { return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "beat-datamosh"), "jobs"); } }

    // Claims a job that was just left for us. Null means someone simply opened the app.
    public static string Take()
    {
      try
      {
        if (!Directory.Exists(Folder)) return null;
        foreach (string old in Directory.GetFiles(Folder)) if (File.GetLastWriteTime(old) < DateTime.Now.AddDays(-2)) try { File.Delete(old); } catch { }
        foreach (string f in Directory.GetFiles(Folder, "*.job").OrderBy(File.GetLastWriteTime))
        {
          if (File.GetLastWriteTime(f) < DateTime.Now.AddMinutes(-2)) continue;
          string mine = Path.ChangeExtension(f, ".run"); try { File.Move(f, mine); return mine; } catch (IOException) { }
        }
      }
      catch { }
      return null;
    }

    public static void Run(string file)
    {
      string status = Path.ChangeExtension(file, ".status"), stopFile = Path.ChangeExtension(file, ".stop"), last = null; var stop = new CancellationTokenSource(); var gate = new object();
      Action<string[]> say = delegate (string[] lines)
      {
        string text = string.Join("\n", lines); lock (gate)
        {
          if (text == last) return; last = text;
          // The add-on can be reading at the same moment, so try again for a while.
          for (int i = 0; i < 40; i++) try { File.WriteAllText(status, text + "\nend", new UTF8Encoding(false)); return; } catch (IOException) { Thread.Sleep(25); }
        }
      };
      Action<string, double> step = (t, x) => say(new[] { "working", t, Math.Round(Math.Max(0, Math.Min(1, x)), 2).ToString(CultureInfo.InvariantCulture) });
      using (new Timer(delegate { if (File.Exists(stopFile)) stop.Cancel(); }, null, 300, 300))
        try
        {
          step("Starting", 0); var o = Read(file); string input = o["input"]; if (!File.Exists(input)) throw new Exception("The video isn't where the project says it is.");
          var engine = new Engine(Tools.Find() ?? Tools.Get(stop.Token, x => step("First time only. Downloading FFmpeg", x)));
          if (o["do"] == "listen")
          {
            step("Listening for the beat", 0); Heard h = null; try { h = Listen.To(engine.Hear(new VideoInfo { Path = input }, stop.Token)); } catch (OperationCanceledException) { throw; } catch { }
            if (h == null) throw new Exception("Couldn't find a steady beat in that layer. Type the BPM.");
            say(new[] { "done", N(h.Bpm), N(h.First), N(h.Drop > 0 ? h.Drop : -1) });
          }
          else
          {
            var v = engine.Probe(input, stop.Token); string output = o["output"]; double start = D(o, "start", 0), length = D(o, "length", 0); int w, h;
            if (start >= v.Seconds) start = Math.Max(0, start - D(o, "mediastart", 0)); // some editors count from the camera's timecode
            var s = new Settings { Bpm = D(o, "bpm", 148), Offset = D(o, "offset", 0), Every = D(o, "every", 4), Melt = D(o, "melt", 1), Loop = (int)D(o, "loop", 8), Smear = D(o, "smear", 1), Scale = D(o, "scale", 2), Damage = (int)D(o, "damage", 3), Style = (int)D(o, "style", 0), Drop = D(o, "drop", -1) };
            if (!(s.Bpm >= 40 && s.Bpm <= 300)) throw new Exception("The BPM has to be between 40 and 300."); if (File.Exists(output)) throw new Exception("There's already a file with that name.");
            engine.Export(v, s, output, stop.Token, step, Math.Max(0, start - .25 / v.Fps), length, o.ContainsKey("sound") && o["sound"] == "0"); // a quarter frame early, so rounding can't skip the first frame
            Engine.OutputSize(v, out w, out h); say(new[] { "done", output, N((double)v.Width / w), N((double)v.Height / h) });
          }
        }
      catch (OperationCanceledException) { say(new[] { "failed", "Stopped. Nothing was saved." }); }
      catch (UnauthorizedAccessException) { say(new[] { "failed", "Windows won't let the app save in that folder." }); }
      catch (Exception x) { say(new[] { "failed", x.Message }); }
      foreach (string f in new[] { file, stopFile }) try { File.Delete(f); } catch { }
    }

    static string N(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }
    static double D(Dictionary<string, string> o, string k, double fallback) { double v; return o.ContainsKey(k) && double.TryParse(o[k], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback; }
    static Dictionary<string, string> Read(string file)
    {
      var o = new Dictionary<string, string>();
      foreach (string l in File.ReadAllLines(file, Encoding.UTF8)) { int i = l.IndexOf('='); if (i > 0) o[l.Substring(0, i)] = l.Substring(i + 1); }
      return o;
    }
  }
}
