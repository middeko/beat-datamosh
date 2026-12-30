# beat-datamosh

Datamosh any video in time with your song. Drag a video onto the icon, type the BPM, get a new moshed file.

![Datamoshed frame](example.jpg)

**Made by [middeko](https://open.spotify.com/artist/6eRXVe0pLepek07oUikflN), melodic rage from Baltimore. If this saves you time, [stream SAMEWAY on Spotify](https://open.spotify.com/track/5wqYh09OdgJXqqejeXaqPo).**

**[See it and download it](https://middeko.github.io/beat-datamosh/)**

## What it does

- Finds every cut and removes its keyframe, so each shot smears into the next one
- Melts the last bar of every 4 bars, locked to your BPM
- Resets to a clean picture after each melt, so it hits again on the next phrase
- Keeps the audio and never touches your original file

## Get it (Windows)

**[Download Datamosh.exe](https://github.com/middeko/beat-datamosh/releases/latest/download/Datamosh.exe)**

![The app](app/screenshot.png)

1. Open it and drop a video in. If it has no sound, drop your song in too.
2. It listens for the BPM, the first beat and the drop. If it hears wrong, type the BPM or tap it.
3. Move the sliders. The preview updates by itself, and holding the picture shows the original.
4. Pick a folder and hit **Export**

If you already have FFmpeg on your PATH, it uses yours and downloads nothing. If not, it gets FFmpeg by itself the first time, about 114 MB. After that it works offline.

Want to try it first? [Mosh one in your browser](https://middeko.github.io/beat-datamosh/). Nothing gets uploaded.

A small window with my newest song opens with the app. Click **Don't open this again** and it stays off.

If Windows says it protected your PC, click **More info**, then **Run anyway**. It says that because the app isn't signed. The code is all here if you want to read it first, and `app/build.cmd` builds the same app yourself.

## Get it (Mac)

**[Download for Apple chips](https://github.com/middeko/beat-datamosh/releases/latest/download/Datamosh-Mac-Apple.zip)** or **[for Intel](https://github.com/middeko/beat-datamosh/releases/latest/download/Datamosh-Mac-Intel.zip)**

1. Unzip it, move **Datamosh** to Applications and open it
2. Your Mac will block it the first time, because the app isn't notarized by Apple. Go to **System Settings > Privacy & Security**, scroll down and click **Open Anyway**.
3. It works like the Windows one. It uses your FFmpeg if you have one, and only downloads it if you don't.

**Final Cut Pro:** export from Datamosh, then click **Send to Final Cut**. The video shows up in an event called Datamosh.

**After Effects, Premiere Pro and Resolve Studio on Mac:** [download the whole folder](https://github.com/middeko/beat-datamosh/archive/refs/heads/main.zip) and unzip it. Open Terminal, type `bash` and a space, drag `INSTALL ADD-ONS ON MAC.command` onto the window and press Return.

The Mac app is tested on macOS 15. The Mac add-ons and the Final Cut button are new and haven't been tried inside those editors yet.

## In any editor

It takes a normal video file and gives you back a normal mp4.

It melts twice as long before the drop, and the picture comes back clean the moment it hits.

| Slider | What it does |
|---|---|
| Style | How the melt moves, see below |
| Melts every | How often the picture melts, in bars |
| Melt lasts | How long each melt goes on |
| Melt movement | How many frames of motion repeat while it melts. Low stutters, high flows. |
| Cuts that smear | How many cuts bleed into the next shot |
| Block size | Fine to huge |
| Damage | How crushed the picture gets |

Every style feeds the picture a different order of movement while it melts.

| Style | |
|---|---|
| Linger | One moment repeats and can't let go |
| Drown | Sinks one way, a new way each beat |
| Stammer | Gets stuck on every movement |
| Relapse | One beat repeats, twice as fast each time |
| Undertow | What just happened, pulled backwards |
| Haunt | Moved by how this part began |
| Omen | Moved by what comes after the melt |
| Hurry | Rushes ahead of itself |
| Scatter | Remembers it all in the wrong order |
| Pulse | Slips on the beat, then recovers |
| Tide | Two beats forward, two beats back |
| Crowd | Two memories fighting for one picture |

## Other ways to use it

**No window:** [download the whole folder](https://github.com/middeko/beat-datamosh/archive/refs/heads/main.zip), unzip it, drag a video onto `DATAMOSH.cmd` and type the BPM. The first run downloads about 200 MB that it needs.

**Inside After Effects or VEGAS Pro:** see the [After Effects](#after-effects-add-on-windows) and [VEGAS](#vegas-pro-add-on) add-ons below.

**Linux or terminal:** install [Node.js](https://nodejs.org) 22 or newer and [FFmpeg](https://ffmpeg.org/download.html), then run

```
node datamosh.mjs "my video.mp4" --bpm 148
```

The new file saves next to the original as `my video datamosh 148bpm.mp4`.

| Option | What it does | Default |
|---|---|---|
| `--bpm` | Tempo of the song, 40 to 300 | required |
| `--every` | Phrase length in bars | 4 |
| `--melt` | Bars that melt at the end of each phrase | 1 |
| `--offset` | Time of the first downbeat in seconds | 0 |
| `--blocks` | `fine` or `big` glitch blocks | fine |
| `--start` | Where to start in the video, in seconds | 0 |
| `--length` | How many seconds to use | the whole video |
| `--output` | Where to save the file | next to the original |

For a heavier look, try `--every 2 --melt 1`.

## Premiere Pro add-on (Windows, new)

1. [Download the whole folder](https://github.com/middeko/beat-datamosh/archive/refs/heads/main.zip), unzip it and double-click `INSTALL FOR PREMIERE.cmd`
2. Restart Premiere and open **Window > Extensions > Datamosh to BPM**
3. Select your song on the timeline and hit **Listen**, or type the BPM
4. Select clips and hit **Datamosh the selected clips**, or set In and Out and do the whole range

The result goes on a new track on top, so nothing gets overwritten.

## DaVinci Resolve add-on (Windows, new)

It needs **Resolve Studio**, because the free version limits scripts. With the free version, use the app.

1. [Download the whole folder](https://github.com/middeko/beat-datamosh/archive/refs/heads/main.zip), unzip it and double-click `INSTALL FOR RESOLVE.cmd`
2. In Resolve, open **Workspace > Scripts > Datamosh to BPM**
3. Put the playhead over your song and hit **Listen**, or type the BPM
4. Put the playhead on a clip and datamosh it, or set In and Out and do the whole range

The Premiere and Resolve add-ons are tested outside those apps, not inside them yet. If something breaks, open an issue.

## VEGAS Pro add-on

Datamosh a clip without leaving the timeline. Works with VEGAS Pro 14 and up in theory. It was built against VEGAS Pro 23.

1. [Download the whole folder](https://github.com/middeko/beat-datamosh/archive/refs/heads/main.zip) and unzip it
2. Double-click `INSTALL FOR VEGAS.cmd`. It gets what it needs by itself.
3. In VEGAS, select one or more video clips
4. Go to **Tools > Scripting > Datamosh to BPM** and type the BPM

- Only the part of the video you used gets moshed, not the whole source file
- The melt lines up with your song on the timeline. If the song doesn't start at 0:00, type when it does.
- The result goes in as a second take, so you can switch back to the original any time

It's new. If something breaks, open an issue.

## After Effects add-on (Windows)

A panel that datamoshes your comp and puts the result back in it.

1. [Download the whole folder](https://github.com/middeko/beat-datamosh/archive/refs/heads/main.zip), unzip it and double-click `INSTALL FOR AFTER EFFECTS.cmd`
2. In After Effects, turn on **Allow Scripts to Write Files** in **Edit > Preferences > Scripting & Expressions**
3. Restart it and open **Window > Datamosh to BPM.jsx**
4. Select the layer with your song and hit **Listen**, or type the BPM

- **Datamosh the selected layers** works from the video files. The result sits above the original and follows its position, scale and keyframes.
- **Datamosh the work area** renders the comp first, so shots smear into each other across your cuts.
- Your original layers stay in the comp. Videos save in a `Datamosh` folder next to your project.

## Good to know

- Output is capped at 1080p
- It assumes 4/4
- If you don't have FFmpeg, the first run puts it, and Node.js if you use the no-window version, in `%LOCALAPPDATA%\beat-datamosh`. Nothing is installed system-wide. Delete that folder to remove them.
- Footage with lots of cuts and movement moshes hardest.
- You need rights to any footage you publish.

## More

Listen to **middeko** on [Spotify](https://open.spotify.com/artist/6eRXVe0pLepek07oUikflN). If you make something with this, use one of my songs under it and tag me on X at [@middeko](https://x.com/middeko).

Example frame: from *Dysphoria* (2026), a short film by [@viszol.00](https://www.instagram.com/viszol.00/), moshed and edited in VEGAS Pro.

MIT license. The typeface in the app is Redaction, under the SIL Open Font License.
