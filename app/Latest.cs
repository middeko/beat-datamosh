// The newest middeko song, for the small window that opens with the app. Apple's public list always has the
// latest release first, so a new song shows up here by itself. The last one is kept for when there's no internet.
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace BeatDatamosh
{
  static class Latest
  {
    public const string Artist = "https://open.spotify.com/artist/6eRXVe0pLepek07oUikflN";
    const string List = "https://itunes.apple.com/lookup?id=1465134643&entity=song&limit=5&sort=recent";
    static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "beat-datamosh"); } }
    static string At(string f) { return Path.Combine(Folder, f); }
    public static string Name, Cover, Clip;
    public static bool Off { get { return File.Exists(At("no-popup.txt")); } }
    public static void Never(bool on) { try { if (on) { Directory.CreateDirectory(Folder); File.WriteAllText(At("no-popup.txt"), "Delete this file to get the middeko window back."); } else File.Delete(At("no-popup.txt")); } catch { } }
    static string Value(string song, string key) { var m = Regex.Match(song, "\"" + key + "\":\"((?:[^\"\\\\]|\\\\.)*)\""); return m.Success ? Regex.Unescape(m.Groups[1].Value.Replace("\\/", "/")) : null; }
    public static void Load()
    {
      string id = At("song.txt"), cover = At("song.jpg"), clip = At("song.m4a");
      try
      {
        Directory.CreateDirectory(Folder); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
        using (var c = new WebClient { Encoding = Encoding.UTF8 })
          foreach (string s in Regex.Split(c.DownloadString(List), "\"wrapperType\":").Where1())
          {
            string name = Value(s, "trackName"), sound = Value(s, "previewUrl"), art = Value(s, "artworkUrl100"), who = Value(s, "artistName");
            if (name == null || sound == null || art == null || who == null || who.IndexOf("middeko", StringComparison.OrdinalIgnoreCase) != 0) continue;
            if (!File.Exists(id) || File.ReadAllText(id) != name + "\n" + sound || !File.Exists(clip) || !File.Exists(cover))
            { c.DownloadFile(art.Replace("100x100bb", "400x400bb"), cover); c.DownloadFile(sound, clip); File.WriteAllText(id, name + "\n" + sound); }
            break;
          }
      }
      catch { }
      try { if (File.Exists(id) && File.Exists(cover) && File.Exists(clip)) { Name = File.ReadAllText(id).Split('\n')[0]; Cover = cover; Clip = clip; } } catch { }
    }
    static string[] Where1(this string[] a) { return Array.FindAll(a, x => x.StartsWith("\"track\"")); }
  }
}
