// The window. No designer files, everything is drawn here.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("beat-datamosh")]
[assembly: AssemblyProduct("beat-datamosh")]
[assembly: AssemblyDescription("Datamosh any video in time with your song")]
[assembly: AssemblyCompany("middeko")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace BeatDatamosh
{
  static class Look
  {
    public static readonly Color Plastic = Color.FromArgb(0xcb, 0xc9, 0xd6), Bruise = Color.FromArgb(0x2d, 0x1a, 0x3f), Lip = Color.FromArgb(0xc1, 0x08, 0x1a),
    Bone = Color.FromArgb(0xf3, 0xf1, 0xf6), Vein = Color.FromArgb(0x5f, 0x4b, 0x74), Line = Color.FromArgb(0xa3, 0x9f, 0xb3), Dusk = Color.FromArgb(0x8f, 0x8c, 0x9b);
    public static float S = 1; public static bool ByKeyboard;
    static readonly PrivateFontCollection fonts = new PrivateFontCollection(); static FontFamily body, torn;
    public static void Load()
    {
      if (Type.GetType("Mono.Runtime") != null && Path.DirectorySeparatorChar == '/') { body = new FontFamily("Redaction 10"); torn = new FontFamily("Redaction 50"); return; } // only for testing on Linux
      foreach (string n in new[] { "redaction-10.ttf", "redaction-50.ttf" })
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
        {
          var b = new byte[s.Length]; int at = 0; while (at < b.Length) at += s.Read(b, at, b.Length - at);
          IntPtr p = Marshal.AllocCoTaskMem(b.Length); Marshal.Copy(b, 0, p, b.Length); fonts.AddMemoryFont(p, b.Length); // GDI+ keeps using this memory
        }
      body = fonts.Families.FirstOrDefault(f => f.Name.Contains("10")) ?? new FontFamily("Georgia"); torn = fonts.Families.FirstOrDefault(f => f.Name.Contains("50")) ?? body;
    }
    public static Font Body(float px) { return new Font(body, px * S, FontStyle.Regular, GraphicsUnit.Pixel); }
    public static Font Torn(float px) { return new Font(torn, px * S, FontStyle.Regular, GraphicsUnit.Pixel); }
    public static int P(float v) { return (int)Math.Round(v * S); }
    public static readonly StringFormat Fit = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisPath, FormatFlags = StringFormatFlags.NoWrap };
    public static readonly StringFormat Wrap = new StringFormat(StringFormat.GenericTypographic);
    public static readonly StringFormat Mid = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    public static readonly StringFormat Right = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap };
    public static void Text(Graphics g, string t, Font f, Color c, RectangleF r, StringFormat s) { g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; using (var b = new SolidBrush(c)) g.DrawString(t, f, b, r, s); }
  }

  abstract class Drawn : Control
  {
    protected Drawn() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected void Ring(Graphics g) { if (Focused && Look.ByKeyboard) using (var p = new Pen(Look.Bruise, Look.P(2))) g.DrawRectangle(p, Look.P(1), Look.P(1), Width - Look.P(2) - 1, Height - Look.P(2) - 1); }
  }

  // One row: name on the left, value on the right, blocks filling the track underneath.
  class Slider : Drawn
  {
    readonly string[] steps; int at, first; public event Action Moved; readonly Font font = Look.Body(17);
    public Slider(string name, string[] steps, int start) { AccessibleName = Text = name; AccessibleRole = AccessibleRole.Slider; this.steps = steps; at = first = start; Height = Look.P(52); Cursor = Cursors.Hand; TabStop = true; }
    public Func<int, string> Words;
    public int At { get { return at; } set { int v = Math.Max(0, Math.Min(steps.Length - 1, value)); if (v == at) return; at = v; Invalidate(); if (Moved != null) Moved(); } }
    public void Reset() { At = first; }
    protected override void OnPaint(PaintEventArgs e)
    {
      var g = e.Graphics; g.Clear(BackColor); int x0 = Look.P(4), w = Width - Look.P(8), y = Look.P(31), n = steps.Length - 1, h = Look.P(9); Color ink = Enabled ? Look.Bruise : Look.Line;
      Look.Text(g, Text, font, ink, new RectangleF(x0, Look.P(4), w, Look.P(26)), Look.Fit); Look.Text(g, Words != null ? Words(at) : steps[at], font, Enabled ? Look.Vein : Look.Line, new RectangleF(x0, Look.P(4), w, Look.P(26)), Look.Right);
      float x = x0 + (w - Look.P(14)) * (n == 0 ? 0 : (float)at / n);
      using (var b = new SolidBrush(Look.Line)) g.FillRectangle(b, x0, y + h / 2 - Look.P(1) / 2, w, Look.P(1));
      using (var b = new SolidBrush(ink)) g.FillRectangle(b, x0, y + h / 2 - Look.P(1), x - x0, Look.P(3));
      using (var b = new SolidBrush(Enabled ? Look.Lip : Look.Line)) g.FillRectangle(b, x, y - Look.P(3), Look.P(14), Look.P(15));
      Ring(g);
    }
    void Drag(int x) { At = (int)Math.Round((x - Look.P(11)) / (double)Math.Max(1, Width - Look.P(22)) * (steps.Length - 1)); }
    protected override void OnMouseDown(MouseEventArgs e) { Look.ByKeyboard = false; Focus(); if (e.Button == MouseButtons.Left) { Capture = true; Drag(e.X); } }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Drag(e.X); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Home || k == Keys.End || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
      if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) At--; else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) At++; else if (e.KeyCode == Keys.Home) At = 0; else if (e.KeyCode == Keys.End) At = steps.Length - 1; else { base.OnKeyDown(e); return; }
      e.Handled = true;
    }
  }

  class NumberBox : Drawn
  {
    string typed; bool fresh; readonly double min, max; double value; public event Action Moved; readonly Font big, small = Look.Body(15); readonly string unit;
    public NumberBox(string name, string unit, double v, double min, double max, float px) { AccessibleName = Text = name; AccessibleRole = AccessibleRole.Text; this.unit = unit; value = v; this.min = min; this.max = max; big = Look.Body(px); TabStop = true; Cursor = Cursors.IBeam; }
    public double Value { get { return value; } set { double v = Math.Max(min, Math.Min(max, Math.Round(value, 3))); typed = null; Invalidate(); if (v == this.value) return; this.value = v; if (Moved != null) Moved(); } }
    void Take() { double v; if (typed != null && double.TryParse(typed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) Value = v; else { typed = null; Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e)
    {
      var g = e.Graphics; g.Clear(Look.Bone); string t = typed ?? value.ToString("0.###", CultureInfo.InvariantCulture); float w = g.MeasureString(t, big, 9999, Look.Fit).Width; int x = Look.P(10); float th = big.Size * 1.2f, y = (Height - th) / 2;
      if (Focused && fresh) using (var b = new SolidBrush(Look.Plastic)) g.FillRectangle(b, x - Look.P(2), y, w + Look.P(4), th);
      Look.Text(g, t, big, Enabled ? Look.Bruise : Look.Line, new RectangleF(x, y, Width - x, th + 4), Look.Fit);
      if (Focused && !fresh) using (var b = new SolidBrush(Look.Lip)) g.FillRectangle(b, x + w + Look.P(1), y + Look.P(2), Look.P(2), th - Look.P(4));
      Look.Text(g, unit, small, Look.Vein, new RectangleF(0, (Height - small.Size * 1.2f) / 2, Width - Look.P(10), Look.P(30)), Look.Right); Ring(g);
    }
    protected override void OnGotFocus(EventArgs e) { fresh = true; base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Take(); base.OnLostFocus(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Look.ByKeyboard = false; Focus(); }
    protected override void OnMouseWheel(MouseEventArgs e) { if (Focused) Value = value + Math.Sign(e.Delta); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
    protected override void OnKeyPress(KeyPressEventArgs e)
    {
      string t = fresh ? "" : typed ?? value.ToString("0.###", CultureInfo.InvariantCulture);
      if (char.IsDigit(e.KeyChar) || e.KeyChar == '.' || e.KeyChar == ',') { if (t.Length < 7) typed = t + e.KeyChar; } else if (e.KeyChar == '\b') typed = t.Length > 0 ? t.Substring(0, t.Length - 1) : ""; else return;
      fresh = false; e.Handled = true; Invalidate();
    }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { Take(); fresh = true; } else if (e.KeyCode == Keys.Up) Value = value + 1; else if (e.KeyCode == Keys.Down) Value = value - 1; else base.OnKeyDown(e); }
  }

  class Press : Drawn
  {
    readonly Font font; readonly bool loud; bool over; public double Fill = -1;
    public Press(string text, bool loud, float px) { this.loud = loud; Text = text; AccessibleRole = AccessibleRole.PushButton; font = Look.Body(px); Cursor = Cursors.Hand; TabStop = true; }
    public void Say(string t) { Text = t; AccessibleName = t; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
      var g = e.Graphics; Color back = !loud ? BackColor : !Enabled ? Look.Line : over ? Color.FromArgb(0x98, 0, 0x0f) : Look.Lip; g.Clear(back);
      if (loud && Fill >= 0) { g.Clear(Look.Vein); int c = Look.P(13), n = Math.Max(1, Width / c); using (var b = new SolidBrush(Look.Lip)) g.FillRectangle(b, 0, 0, (int)(Math.Round(Fill * n) * Width / n), Height); }
      var r = new RectangleF(0, 0, Width, Height);
      if (loud) Look.Text(g, Text, font, Color.White, r, Look.Mid);
      else { Color c = Enabled ? Look.Bruise : Look.Line; Look.Text(g, Text, font, c, r, Look.Mid); var m = g.MeasureString(Text, font, 9999, Look.Mid); float y = Height / 2f + m.Height * .42f; using (var p = new Pen(c, Look.P(1))) g.DrawLine(p, (Width - m.Width) / 2, y, (Width + m.Width) / 2, y); }
      Ring(g);
    }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); } protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { Look.ByKeyboard = false; Focus(); base.OnMouseDown(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { e.Handled = true; OnClick(EventArgs.Empty); } else base.OnKeyDown(e); }
    static readonly Bitmap ruler = new Bitmap(8, 8);
    public int Wide() { using (var g = Graphics.FromImage(ruler)) return (int)Math.Ceiling(g.MeasureString(Text, font, 9999, Look.Mid).Width) + Look.P(12); }
  }

  class Note : Drawn
  {
    readonly Font font; readonly Color color; readonly StringFormat how;
    public Note(string t, Font f, Color c, StringFormat how) { SetStyle(ControlStyles.Selectable, false); Text = t; font = f; color = c; this.how = how; TabStop = false; }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); Look.Text(e.Graphics, Text, font, color, new RectangleF(0, 0, Width, Height), how); }
  }

  // Plays the moshed frames. While it's held, it plays the footage as it was.
  class Picture : Drawn
  {
    List<byte[]> after, before; int w, h; double fps; Bitmap bmp; readonly Stopwatch clock = new Stopwatch(); readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 15 };
    int shown = -1; bool held, was; public string Busy; System.Media.SoundPlayer sound; string wav; bool loud = true; readonly Font torn = Look.Torn(34), body = Look.Body(17); public event Action Ask;
    public Picture() { tick.Tick += delegate { Step(); }; tick.Start(); BackColor = Look.Dusk; TabStop = true; AccessibleName = "Preview. Hold the space bar to see the original footage."; }
    public bool Has { get { return after != null; } }
    public bool Loud { get { return loud; } set { loud = value; Restart(); } }
    public void Show(List<byte[]> a, List<byte[]> b, int w, int h, double fps, string wav)
    {
      Hush(); after = a; before = b; this.fps = fps; this.wav = wav; shown = -1;
      if (bmp == null || this.w != w || this.h != h) { if (bmp != null) bmp.Dispose(); bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb); this.w = w; this.h = h; }
      Restart();
    }
    public void Clear() { Hush(); after = before = null; Invalidate(); }
    public void Hush() { if (sound != null) { try { sound.Stop(); sound.Dispose(); } catch { } sound = null; } clock.Stop(); }
    public void Restart()
    {
      Hush(); if (after == null) return;
      if (loud && wav != null) try { sound = new System.Media.SoundPlayer(wav); sound.Load(); sound.PlayLooping(); } catch { sound = null; }
      clock.Reset(); clock.Start();
    }
    void Step()
    {
      if (after == null || after.Count == 0) return; var set = held && before != null && before.Count > 0 ? before : after; int i = (int)(clock.Elapsed.TotalSeconds * fps) % after.Count;
      if (i == shown && was == held) return; shown = i; was = held; var f = set[Math.Min(i, set.Count - 1)];
      var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb); for (int y = 0; y < h; y++) Marshal.Copy(f, y * w * 3, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w * 3); bmp.UnlockBits(d); Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
      var g = e.Graphics; g.Clear(BackColor);
      if (after != null)
      {
        float k = Math.Min((float)Width / w, (float)Height / h); var r = new RectangleF((Width - w * k) / 2, (Height - h * k) / 2, w * k, h * k); g.InterpolationMode = InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(bmp, r);
      }
      else if (Busy == null) { Look.Text(g, "Drop a video here", torn, Look.Bone, new RectangleF(0, 0, Width, Height - Look.P(20)), Look.Mid); Look.Text(g, "or click to choose one", body, Look.Bone, new RectangleF(0, Look.P(34), Width, Height), Look.Mid); }
      if (Busy != null)
      {
        var m = g.MeasureString(Busy, body, Width - Look.P(40), Look.Wrap); var r = new RectangleF(0, Height - m.Height - Look.P(20), m.Width + Look.P(28), m.Height + Look.P(20)); if (after == null) r = new RectangleF((Width - r.Width) / 2, (Height - r.Height) / 2, r.Width, r.Height);
        using (var b = new SolidBrush(Look.Bruise)) g.FillRectangle(b, r); Look.Text(g, Busy, body, Look.Bone, new RectangleF(r.X + Look.P(14), r.Y + Look.P(10), m.Width + 4, m.Height + 4), Look.Wrap);
      }
      Ring(g);
    }
    public void Say(string s) { if (s == Busy) return; Busy = s; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { Look.ByKeyboard = false; Focus(); if (after == null) { if (Ask != null) Ask(); } else held = true; }
    protected override void OnMouseUp(MouseEventArgs e) { held = false; }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { e.Handled = true; if (after == null) { if (Ask != null) Ask(); } else held = true; } else base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { held = false; base.OnKeyUp(e); }
    protected override void OnLostFocus(EventArgs e) { held = false; base.OnLostFocus(e); }
    protected override void Dispose(bool d) { Hush(); tick.Dispose(); base.Dispose(d); }
  }

  // FFmpeg does the video reading and writing. Yours is used if it's on your PATH. If not, it's fetched once, checked, and kept in one folder.
  static class Tools
  {
    const string Url = "https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.zip", Hash = "b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd", Latest = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
    static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "beat-datamosh"); } }
    static bool Works(string f) { try { using (var p = Process.Start(new ProcessStartInfo(f, "-version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); return p.ExitCode == 0; } } catch { return false; } }
    public static string Find()
    {
      string set = Environment.GetEnvironmentVariable("FFMPEG_PATH"), own = Path.Combine(Folder, "ffmpeg.exe"); if (!string.IsNullOrEmpty(set) && File.Exists(set) && Works(set)) return set;
      return Installed.Find("ffmpeg.exe") ?? (File.Exists(own) && Works(own) ? own : null);
    }
    public static string Get(CancellationToken stop, Action<double> progress)
    {
      Directory.CreateDirectory(Folder); ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; string zip = Path.Combine(Folder, "ffmpeg-" + Process.GetCurrentProcess().Id + ".zip"), part = zip + ".exe", exe = Path.Combine(Folder, "ffmpeg.exe");
      try
      {
        try { Fetch(Url, zip, Hash, stop, progress); }
        catch (OperationCanceledException) { throw; }
        catch { string h; using (var c = new WebClient()) h = c.DownloadString(Latest + ".sha256").Trim().Split(' ')[0]; Fetch(Latest, zip, h, stop, progress); }
        using (var a = ZipFile.OpenRead(zip)) a.Entries.First(x => x.FullName.EndsWith("/bin/ffmpeg.exe")).ExtractToFile(part, true);
        if (File.Exists(exe)) File.Delete(exe); File.Move(part, exe); return exe;
      }
      catch (OperationCanceledException) { throw; }
      catch (Exception e) { throw new Exception("FFmpeg didn't download. Check your internet, then open the app again. (" + e.Message + ")"); }
      finally { foreach (string f in new[] { zip, part }) try { File.Delete(f); } catch { } }
    }
    static void Fetch(string url, string file, string hash, CancellationToken stop, Action<double> progress)
    {
      using (var r = WebRequest.Create(url).GetResponse()) using (var i = r.GetResponseStream()) using (var o = File.Create(file)) { var b = new byte[1 << 17]; long done = 0; int n; while ((n = i.Read(b, 0, b.Length)) > 0) { stop.ThrowIfCancellationRequested(); o.Write(b, 0, n); done += n; progress(r.ContentLength > 0 ? (double)done / r.ContentLength : 0); } }
      using (var s = SHA256.Create()) using (var f = File.OpenRead(file)) if (BitConverter.ToString(s.ComputeHash(f)).Replace("-", "").ToLowerInvariant() != hash.ToLowerInvariant()) throw new Exception("the download didn't match its checksum");
    }
  }

  // Opens with the app: middeko and the newest song, playing. One click turns it off for good.
  class Song : Form
  {
    readonly Image face, cover; readonly Font big = Look.Torn(46), title = Look.Torn(27), small = Look.Body(16); System.Media.SoundPlayer sound; string wav; bool quiet; readonly Press page = new Press("Open my artist page", true, 19), play = new Press("Pause", false, 16), never = new Press("Don't open this again", false, 16), close = new Press("Close", false, 16);
    public Song()
    {
      using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("middeko.png")) using (var i = Image.FromStream(s)) face = new Bitmap(i);
      using (var i = Image.FromFile(Latest.Cover)) cover = new Bitmap(i);
      Text = "middeko"; BackColor = Look.Bone; AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(Look.P(440), Look.P(338)); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; DoubleBuffered = true; KeyPreview = true;
      try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
      Controls.AddRange(new Control[] { page, play, never, close }); page.SetBounds(Look.P(24), Look.P(232), Look.P(392), Look.P(50)); int y = Look.P(294), h = Look.P(28); play.SetBounds(Look.P(18), y, play.Wide(), h); never.SetBounds((ClientSize.Width - never.Wide()) / 2, y, never.Wide(), h); close.SetBounds(ClientSize.Width - Look.P(18) - close.Wide(), y, close.Wide(), h);
      page.Click += delegate { try { Process.Start(Latest.Artist); } catch { } }; close.Click += delegate { Close(); }; never.Click += delegate { Latest.Never(true); Close(); }; play.Click += delegate { quiet = !quiet; Sound(); };
      KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); }; FormClosed += delegate { quiet = true; Sound(); face.Dispose(); cover.Dispose(); };
    }
    public void Play(string file) { wav = file; Sound(); }
    void Sound()
    {
      if (sound != null) { try { sound.Stop(); sound.Dispose(); } catch { } sound = null; } if (!IsDisposed) play.Say(quiet ? "Play" : "Pause");
      if (!quiet && wav != null) try { sound = new System.Media.SoundPlayer(wav); sound.Load(); sound.PlayLooping(); } catch { sound = null; }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
      var g = e.Graphics; g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; int s = Look.P(188), x = Look.P(24), y = Look.P(24); g.DrawImage(cover, new Rectangle(x, y, s, s));
      int fw = Look.P(150), fh = fw * face.Height / face.Width; g.DrawImage(face, new Rectangle(Look.P(248), Look.P(14), fw, fh)); float tx = Look.P(230), tw = ClientSize.Width - tx - Look.P(12);
      Look.Text(g, "middeko", big, Look.Bruise, new RectangleF(tx, Look.P(138), tw, Look.P(50)), Look.Fit); Look.Text(g, Latest.Name, title, Look.Lip, new RectangleF(tx, Look.P(184), tw, Look.P(34)), Look.Fit);
    }
  }

  class Main : Form
  {
    static readonly double[] Bars = { 1, 2, 4, 8, 16 }, Share = { 0, .125, .25, .375, .5, .75, 1 }, Sizes = { 2, 1.5, 1, .66, .5 };
    readonly Picture picture = new Picture(); readonly Panel side = new Panel();
    readonly NumberBox bpm = new NumberBox("BPM", "bpm", 148, 40, 300, 30), first = new NumberBox("First beat, in seconds", "sec", 0, 0, 3600, 20);
    readonly Press tap = new Press("Tap it", false, 17), other = new Press("Choose another video", false, 16), mute = new Press("Sound off", false, 16), reset = new Press("Reset sliders", false, 16), folder = new Press("Change folder", false, 16), go = new Press("Export", true, 23), open = new Press("Show the file", false, 16), ear = new Press("Listen", false, 17), song = new Press("Add a song", false, 16);
    readonly Slider style, every, melt, loop, smear, size, damage; Slider spot; readonly Note name, hint, firstName, where, status, why; readonly System.Windows.Forms.Timer wait = new System.Windows.Forms.Timer { Interval = 450 };
    Engine engine; VideoInfo video; string saveTo, saved; CancellationTokenSource previewStop = new CancellationTokenSource(), exportStop; readonly CancellationTokenSource closing = new CancellationTokenSource(); Moshed cache; string clipKey, wav; List<byte[]> before; readonly object gate = new object(); readonly List<double> taps = new List<double>(); readonly Stopwatch tapClock = Stopwatch.StartNew(); int spotAt; bool exporting; double drop = -1;

    public Main(string file)
    {
      Text = "beat-datamosh"; BackColor = Look.Plastic; AllowDrop = true; KeyPreview = true; AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(Look.P(1080), Look.P(716)); MinimumSize = new Size(Look.P(880), Look.P(756)); StartPosition = FormStartPosition.CenterScreen;
      try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
      style = new Slider("Style", Styles.Names, 0); why = new Note(Styles.Why[0], Look.Body(15), Look.Vein, Look.Fit);
      every = new Slider("Melts every", Bars.Select(b => b == 1 ? "1 bar" : b + " bars").ToArray(), 2);
      melt = new Slider("Melt lasts", Share.Select(x => "").ToArray(), 2) { Words = i => Beats(Share[i] * Bars[every.At] * 4) };
      loop = new Slider("Melt movement", Enumerable.Range(2, 23).Select(i => i + " frames").ToArray(), 6);
      smear = new Slider("Cuts that smear", Enumerable.Range(0, 11).Select(i => i * 10 + "%").ToArray(), 10);
      size = new Slider("Block size", new[] { "fine", "small", "medium", "big", "huge" }, 0);
      damage = new Slider("Damage", Enumerable.Range(0, 11).Select(i => i * 10 + "%").ToArray(), 0);
      name = new Note("beat-datamosh", Look.Torn(27), Look.Bruise, Look.Fit); hint = new Note("", Look.Body(16), Look.Vein, Look.Fit); firstName = new Note("First beat of the song", Look.Body(17), Look.Bruise, Look.Fit); where = new Note("", Look.Body(16), Look.Vein, Look.Fit); status = new Note("", Look.Body(16), Look.Bruise, Look.Wrap);
      Controls.Add(picture); Controls.Add(hint); Controls.Add(mute); Controls.Add(song); Controls.Add(other); Controls.Add(side);
      side.Controls.AddRange(new Control[] { name, bpm, ear, tap, firstName, first, style, why, every, melt, loop, smear, size, damage, reset, where, folder, go, status, open }); int t = 0; foreach (Control c in side.Controls) c.TabIndex = t++;
      foreach (var s in new[] { style, every, melt, loop, smear, size, damage }) s.Moved += Changed; style.Moved += delegate { why.Text = Styles.Why[style.At]; }; every.Moved += delegate { melt.Invalidate(); Spots(); }; bpm.Moved += delegate { drop = -1; Spots(); Changed(); }; first.Moved += delegate { drop = -1; Spots(); Changed(); };
      picture.Ask += Choose; other.Click += delegate { Choose(); }; mute.Click += delegate { picture.Loud = !picture.Loud; mute.Say(picture.Loud ? "Sound off" : "Sound on"); Place(); };
      tap.MouseDown += delegate { Tap(); }; tap.KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Tap(); };
      ear.Click += delegate { Hear(); }; song.Click += delegate { using (var d = new OpenFileDialog { Title = "Choose a song", Filter = "Song|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.ogg;*.aif;*.aiff;*.wma|Every file|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) Song(d.FileName); };
      reset.Click += delegate { foreach (var s in new[] { style, every, melt, loop, smear, size, damage }) s.Reset(); };
      folder.Click += delegate { string f = FolderPicker.Pick(Handle, saveTo); if (f != null) { saveTo = f; Say(null); Place(); } }; go.Click += delegate { if (exporting) exportStop.Cancel(); else Export(); };
      open.Click += delegate { try { Process.Start("explorer.exe", "/select,\"" + saved + "\""); } catch { } };
      DragEnter += delegate (object s, DragEventArgs e) { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) && !exporting ? DragDropEffects.Copy : DragDropEffects.None; };
      DragDrop += delegate (object s, DragEventArgs e) { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null && f.Length > 0 && !exporting) BeginInvoke((Action)(() => Open(f[0]))); };
      wait.Tick += delegate { wait.Stop(); Preview(); }; Resize += delegate { Place(); }; Ready(); Place();
      Shown += delegate { Start(file); if (file == null && !Latest.Off) Greet(); };
      FormClosing += delegate (object s, FormClosingEventArgs e)
      {
        if (exporting && e.CloseReason == CloseReason.UserClosing && MessageBox.Show(this, "It's still exporting. Close anyway? The unfinished file will be deleted.", "beat-datamosh", MessageBoxButtons.YesNo) == DialogResult.No) { e.Cancel = true; return; }
        closing.Cancel(); previewStop.Cancel(); if (exportStop != null) exportStop.Cancel(); picture.Hush(); Monitor.TryEnter(gate, 3000); if (cache != null) cache.Dispose(); if (hello != null) hello.Close(); try { if (wav != null) File.Delete(wav); if (tune != null) File.Delete(tune); } catch { }
      };
    }
    static string Beats(double b) { if (b == 0) return "never"; if (b % 4 == 0) return b == 4 ? "1 bar" : b / 4 + " bars"; if (b == .5) return "half a beat"; if (b > 4) return (b / 4).ToString("0.##", CultureInfo.InvariantCulture) + " bars"; return b == 1 ? "1 beat" : b.ToString("0.##", CultureInfo.InvariantCulture) + " beats"; }
    // Once the drop is known, phrases are counted from it, so the picture always comes back clean as it hits.
    double Begin { get { double p = Bars[every.At] * 240 / bpm.Value; if (drop < 0) return first.Value; double o = drop % p; return o < .06 || p - o < .06 ? 0 : o; } }
    Settings Read() { return new Settings { Style = style.At, Drop = drop, Bpm = bpm.Value, Offset = Begin, Every = Bars[every.At], Melt = Share[melt.At] * Bars[every.At], Loop = loop.At + 2, Smear = smear.At / 10.0, Scale = Sizes[size.At], Damage = 3 + (int)Math.Round(damage.At * 2.8) }; }

    // Out of view and out of the tab order.
    static void Hide(Control c) { c.SetBounds(-5000, 0, c.Width, c.Height); }
    void Place()
    {
      int W = ClientSize.Width, H = ClientSize.Height, sw = Look.P(356), pad = Look.P(24), foot = Look.P(video == null ? 0 : 100); side.SetBounds(W - sw, 0, sw, H); picture.SetBounds(0, 0, W - sw, H - foot);
      if (spot != null) spot.SetBounds(Look.P(20), H - foot + Look.P(6), W - sw - Look.P(40), Look.P(52)); int fy = H - Look.P(36), mw = mute.Wide(), ow = other.Wide(), gw = song.Wide(); mute.SetBounds(W - sw - Look.P(20) - mw, fy, mw, Look.P(28)); song.SetBounds(mute.Left - gw - Look.P(8), fy, gw, Look.P(28)); other.SetBounds(song.Left - ow - Look.P(8), fy, ow, Look.P(28)); hint.SetBounds(Look.P(24), fy + Look.P(4), Math.Max(10, other.Left - Look.P(30)), Look.P(24));
      if (video == null) foreach (Control c in new Control[] { mute, song, other, hint }) Hide(c); int x = pad, w = sw - pad * 2, y = Look.P(18);
      name.SetBounds(x, y, w, Look.P(38)); y += Look.P(48); int tw = tap.Wide(), lw = ear.Wide(); bpm.SetBounds(x, y, w - tw - lw - Look.P(12), Look.P(50)); ear.SetBounds(x + w - tw - lw - Look.P(4), y, lw, Look.P(50)); tap.SetBounds(x + w - tw, y, tw, Look.P(50)); y += Look.P(60);
      firstName.SetBounds(x, y + Look.P(8), w - Look.P(112), Look.P(26)); first.SetBounds(x + w - Look.P(104), y, Look.P(104), Look.P(36)); y += Look.P(46);
      foreach (var s in new[] { style, every, melt, loop, smear, size, damage }) { s.SetBounds(x - Look.P(4), y, w + Look.P(8), Look.P(46)); y += Look.P(47); if (s == style) { why.SetBounds(x, y, w, Look.P(20)); y += Look.P(25); } }
      int rw = reset.Wide(); reset.SetBounds(x - Look.P(6), y, rw, Look.P(28)); y += Look.P(34);
      int fw = folder.Wide(); where.Text = saveTo == null ? "" : "Saves to " + saveTo; where.SetBounds(x, y + Look.P(4), w - fw - Look.P(6), Look.P(24)); folder.SetBounds(x + w - fw + Look.P(6), y, fw, Look.P(28)); if (video == null) Hide(folder); y += Look.P(36);
      go.SetBounds(x, y, w, Look.P(54)); y += Look.P(62); int o = saved != null ? open.Wide() : 0; status.SetBounds(x, y, w - o, Math.Max(Look.P(24), H - y - Look.P(6))); if (o > 0) open.SetBounds(x + w - o + Look.P(6), y - Look.P(4), o, Look.P(28)); else Hide(open); foreach (Control c in new Control[] { mute, song, other, folder, open }) c.TabStop = c.Left > -5000;
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) { if ((k & Keys.KeyCode) == Keys.Tab) Look.ByKeyboard = true; return base.ProcessCmdKey(ref m, k); }
    void Say(string t) { status.Text = t ?? ""; }
    void Ready()
    {
      bool v = video != null && !exporting; foreach (Control c in new Control[] { bpm, ear, tap, first, style, every, melt, loop, smear, size, damage, reset, folder }) { c.Enabled = v; c.Invalidate(); } other.Enabled = song.Enabled = !exporting; go.Enabled = video != null; go.Say(exporting ? "Stop" : "Export"); go.Fill = exporting ? 0 : -1; 
    }
    void UI(Action a) { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { } }
    void Work(Action a) { var t = new Thread(() => a()) { IsBackground = true }; t.Start(); }

    // The newest song is looked up in the background, so the app never waits for it.
    Song hello; string tune;
    void Greet()
    {
      Work(delegate
          {
          Latest.Load(); if (Latest.Name == null) return; UI(() => { if (closing.IsCancellationRequested || video != null) return; hello = new Song(); hello.FormClosed += delegate { hello = null; }; hello.Show(this); hello.SetBounds(Left + (Width - hello.Width) / 2, Top + (Height - hello.Height) / 2, 0, 0, BoundsSpecified.Location); });
          Engine e; while ((e = engine) == null) { if (closing.IsCancellationRequested) return; Thread.Sleep(150); }
          try { string w = Path.Combine(Path.GetTempPath(), "datamosh-song-" + Process.GetCurrentProcess().Id + ".wav"); e.Wav(Latest.Clip, w, closing.Token); tune = w; UI(() => { if (hello != null && video == null) hello.Play(w); }); } catch { }
          });
    }
    void Start(string file)
    {
      picture.Say("Starting"); Work(delegate
          {
          try { foreach (string d in Directory.GetDirectories(Path.GetTempPath(), "datamosh-*")) if (Directory.GetLastWriteTime(d) < DateTime.Now.AddDays(-1)) Directory.Delete(d, true); } catch { } // left over if the PC shut down mid-export
          try { string f = Tools.Find() ?? Tools.Get(closing.Token, x => UI(() => picture.Say("First time only. Downloading FFmpeg, 114 MB. " + (int)(x * 100) + "%"))); UI(() => { engine = new Engine(f); picture.Say(null); if (file != null) Open(file); }); }
          catch (OperationCanceledException) { } catch (Exception e) { UI(() => picture.Say(e.Message)); }
          });
    }
    void Choose() { if (engine == null || exporting) return; using (var d = new OpenFileDialog { Title = "Choose a video", Filter = "Video|*.mp4;*.mov;*.mkv;*.avi;*.webm;*.m4v;*.wmv;*.mpg;*.mpeg;*.mts;*.m2ts;*.gif|Every file|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) Open(d.FileName); }
    void Open(string file)
    {
      if (engine == null || exporting) return; if (IsSong(file)) { if (video != null) Song(file); else picture.Say("Drop a video in first, then the song."); return; } previewStop.Cancel(); if (hello != null) hello.Close(); picture.Clear(); picture.Say("Opening " + Path.GetFileName(file)); Say(null); var e = engine;
      Work(delegate
          {
          try { var v = e.Probe(file, closing.Token); if (v.Seconds < .5) throw new Exception("That video is too short. It needs at least half a second."); UI(() => { video = v; saveTo = Path.GetDirectoryName(file); Text = Path.GetFileName(file) + " - beat-datamosh"; hint.Text = "Hold it to see it before"; spotAt = 0; drop = -1; song.Say("Add a song"); Spots(); Ready(); Place(); if (v.Audio) Hear(); else { Say("No sound in this one. Add a song and it finds the beat."); Preview(); } }); }
          catch (OperationCanceledException) { } catch (Exception x) { UI(() => { picture.Say(x.Message + (x.Message.StartsWith("FFmpeg") ? " Try a different file, or export it as an mp4 first." : "")); video = null; Ready(); Place(); System.Threading.Tasks.Task.Delay(6000).ContinueWith(t => UI(() => { if (video == null && picture.Busy != null && !picture.Busy.StartsWith("Opening")) picture.Say(null); })); }); }
          });
    }
    // One stop on the preview slider per phrase of the song.
    void Spots()
    {
      if (video == null) return; double phrase = Bars[every.At] * 240 / bpm.Value; int n = Math.Max(1, Math.Min(2000, (int)Math.Ceiling((video.Seconds - Math.Min(Begin, video.Seconds - .5)) / phrase - .05)));
      var s = new Slider("Preview from", Enumerable.Range(0, n).Select(i => { double q = Begin + i * phrase; return (int)q / 60 + ":" + ((int)q % 60).ToString("00"); }).ToArray(), Math.Min(spotAt, n - 1)) { BackColor = BackColor }; s.Moved += delegate { spotAt = s.At; Changed(); };
      if (spot != null) { Controls.Remove(spot); spot.Dispose(); } spot = s; spotAt = s.At; Controls.Add(s); s.TabIndex = 1; Place();
    }
    static bool IsSong(string f) { return new[] { ".wav", ".mp3", ".flac", ".m4a", ".aac", ".ogg", ".aif", ".aiff", ".wma" }.Contains(Path.GetExtension(f).ToLowerInvariant()); }
    void Song(string file) { if (video == null || exporting) return; video.Song = file; video.Audio = true; clipKey = null; song.Say("Change the song"); Place(); Hear(); }
    void Hear()
    {
      if (video == null || exporting) return; if (!video.Audio) { Say("There's no sound to listen to. Add a song first."); return; } var v = video; var e = engine; Say("Listening for the beat"); picture.Say("Listening for the beat");
      Work(delegate
          {
          Heard h = null; try { h = Listen.To(e.Hear(v, closing.Token)); } catch (OperationCanceledException) { return; } catch { }
          UI(() =>
              {
              if (v != video || exporting) return; if (h == null) { Say("Couldn't find a steady beat. Type the BPM or tap it."); Preview(); return; }
              double p = Bars[every.At] * 240 / h.Bpm; bpm.Value = h.Bpm; first.Value = h.First; drop = h.Drop > 0 && h.Drop < v.Seconds - 1 ? h.Drop : -1; Spots(); if (drop > 0) { spotAt = Math.Max(0, (int)Math.Round((drop - Begin) / p) - 1); Spots(); }
              wait.Stop(); Say("Heard " + h.Bpm.ToString("0.##", CultureInfo.InvariantCulture) + " bpm" + (drop > 0 ? ". The drop hits at " + (int)drop / 60 + ":" + ((int)drop % 60).ToString("00") + "." : ". No clear drop.")); Preview();
              });
          });
    }
    void Tap()
    {
      double t = tapClock.Elapsed.TotalSeconds; if (taps.Count > 0 && t - taps[taps.Count - 1] > 2) taps.Clear(); taps.Add(t); if (taps.Count > 16) taps.RemoveAt(0);
      if (taps.Count >= 4) bpm.Value = Math.Round(60 * (taps.Count - 1) / (t - taps[0])); else Say("Keep tapping on the beat");
      if (taps.Count == 4) Say(null);
    }
    void Changed() { if (video == null || exporting) return; if (saved != null) { saved = null; Say(null); Place(); } wait.Stop(); wait.Start(); }

    void Preview()
    {
      if (video == null || exporting) return; previewStop.Cancel(); var stop = previewStop = CancellationTokenSource.CreateLinkedTokenSource(closing.Token); var s = Read(); var v = video; var e = engine;
      // Show the end of the phrase, where the melt is, and the first moment after it lets go.
      double bar = 240 / s.Bpm, phrase = s.Every * bar, from = Math.Min(s.Offset, Math.Max(0, v.Seconds - .5)) + spotAt * phrase, end = from + phrase, start = from, length;
      if (end < v.Seconds - .1) { double pre = Math.Min(phrase, 6.5); start = end - pre; length = pre + Math.Min(Math.Max(1.2, bar / 2 + .2), v.Seconds - end); s.Every = pre / bar; s.Melt = Math.Min(s.Melt, s.Every); } else length = Math.Min(8, v.Seconds - from);
      if (s.Drop >= 0) s.Drop = Math.Abs(end - s.Drop) < .1 ? end - start : -1; s.Offset = 0; length = Math.Max(.5, length); int w, h; Engine.OutputSize(v, out w, out h); double k = Math.Min(1, 560.0 / Math.Max(w, h)); w = Math.Max(16, (int)(w * k / 2) * 2); h = Math.Max(16, (int)(h * k / 2) * 2); double fps = Math.Min(30, v.Fps); string clip = v.Path + "|" + start.ToString("0.000", CultureInfo.InvariantCulture) + "|" + length.ToString("0.000", CultureInfo.InvariantCulture), key = s.EncodeKey(clip);
      picture.Say("Moshing the preview");
      Work(delegate
          {
          lock (gate) try
          {
          stop.Token.ThrowIfCancellationRequested(); if (cache == null || cache.Key != key) { if (cache != null) cache.Dispose(); cache = null; cache = e.Encode(v, start, length, s, stop.Token, x => { }); cache.Key = key; }
          string mosh = e.Mosh(cache, s, v.Fps, stop.Token); List<byte[]> after; try { after = e.Frames(mosh, true, v, 0, 0, w, h, fps, stop.Token); } finally { try { File.Delete(mosh); } catch { } }
          if (clipKey != clip)
          {
          clipKey = null; before = e.Frames(null, false, v, start, length, w, h, fps, stop.Token); string old = wav; wav = null;
          if (v.Audio) { string f = Path.Combine(Path.GetTempPath(), "datamosh-" + Guid.NewGuid().ToString("N") + ".wav"); try { e.Sound(v, start, after.Count / fps, f, stop.Token); wav = f; } catch (OperationCanceledException) { throw; } catch { } }
          clipKey = clip; if (old != null) UI(() => { try { File.Delete(old); } catch { } });
          }
          stop.Token.ThrowIfCancellationRequested(); var b = before; string sound = wav; if (after.Count == 0) throw new Exception("No frames came out of that part of the video.");
          UI(() => { if (stop.IsCancellationRequested) return; picture.Say(null); picture.Show(after, b, w, h, fps, sound); });
          }
          catch (OperationCanceledException) { } catch (Exception x) { UI(() => { if (!stop.IsCancellationRequested) picture.Say(x.Message); }); }
          });
    }

    void Export()
    {
      if (video == null || exporting) return; wait.Stop(); previewStop.Cancel(); picture.Say(null); picture.Hush(); var s = Read(); var v = video; string file = Engine.FreeName(saveTo, v.Path, s.Bpm); exporting = true; exportStop = CancellationTokenSource.CreateLinkedTokenSource(closing.Token); var stop = exportStop.Token; saved = null; Say("Reading the video"); Ready(); Place(); var e = engine;
      Work(delegate
          {
          string text; bool ok = false;
          try { e.Export(v, s, file, stop, (t, x) => UI(() => { if (!exporting) return; status.Text = t + " " + (int)(x * 100) + "%"; go.Fill = x; go.Invalidate(); })); text = "Saved"; ok = true; }
          catch (OperationCanceledException) { text = "Stopped. Nothing was saved."; }
          catch (UnauthorizedAccessException) { text = "Windows won't let the app save in that folder. Pick another one."; }
          catch (Exception x) { text = x.Message; }
          UI(() => { exporting = false; Ready(); Say(text); if (ok) { saved = file; status.Text = "Saved " + Path.GetFileName(file); } Place(); if (picture.Has) picture.Restart(); else Preview(); });
          });
    }
  }

  // The normal Windows folder window. Falls back to the old tree if it isn't there.
  static class FolderPicker
  {
    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class Dialog { }
    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDialog
    {
      [PreserveSig] int Show(IntPtr owner); void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise(); void SetOptions(uint o); void GetOptions(out uint o); void SetDefaultFolder(IItem i); void SetFolder(IItem i); void GetFolder(out IItem i); void GetCurrentSelection(out IItem i); void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string n); void GetFileName(out IntPtr n); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string t); void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string t); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string t); void GetResult(out IItem i);
    }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItem { void BindToHandler(); void GetParent(); void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string path, IntPtr bind, [MarshalAs(UnmanagedType.LPStruct)] Guid id, out IItem item);
    public static string Pick(IntPtr owner, string from)
    {
      try
      {
        var d = (IDialog)new Dialog(); uint o; d.GetOptions(out o); d.SetOptions(o | 0x20 | 0x40); d.SetTitle("Choose where to save"); IItem i; try { SHCreateItemFromParsingName(from, IntPtr.Zero, typeof(IItem).GUID, out i); d.SetFolder(i); } catch { }
        if (d.Show(owner) != 0) return null; d.GetResult(out i); string p; i.GetDisplayName(0x80058000, out p); return p;
      }
      catch { using (var f = new FolderBrowserDialog { SelectedPath = from, Description = "Choose where to save" }) return f.ShowDialog() == DialogResult.OK ? f.SelectedPath : null; }
    }
  }

  static class Program
  {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread]
    static void Main(string[] args)
    {
      string job = args.Length == 0 ? Jobs.Take() : null; if (job != null) { Jobs.Run(job); return; }
      try { SetProcessDPIAware(); } catch { }
      Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(true); using (var g = Graphics.FromHwnd(IntPtr.Zero)) Look.S = Math.Max(1, g.DpiX / 96f); Look.Load();
      Application.Run(new Main(args.FirstOrDefault(File.Exists)));
    }
  }
}
