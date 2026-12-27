/* The mosher that runs in the page. The video never leaves the computer. */
const $ = (id) => document.getElementById(id);
const ARTIST = "https://open.spotify.com/artist/6eRXVe0pLepek07oUikflN";
const SONGS = "https://itunes.apple.com/lookup?id=1465134643&entity=song&limit=5&sort=recent";
const STYLES = ["Linger", "Drown", "Stammer", "Relapse", "Undertow", "Haunt", "Pulse", "Tide", "Crowd"], BARS = [1, 2, 4, 8], SHARE = [0, .125, .25, .5, .75, 1];
const box = $("mosher"), view = $("moshed"), video = $("source"), tune = $("tune"), say = (t) => { $("state").textContent = t; };
const ctx = view.getContext("2d", { alpha: false }), small = document.createElement("canvas"), pen = small.getContext("2d", { alpha: false, willReadFrequently: true });
let worker, ready = false, busy = false, waiting = null, style = 0, start = 0, fps = 30, last = 0, url = null, audio, tap, recorder = null, made = null, count = () => {};

/* my newest song. A new release shows up here by itself. */
let song = null;
const newest = fetch(SONGS).then((r) => r.json()).then((d) => d.results.find((s) => s.previewUrl && /^middeko/i.test(s.artistName || ""))).catch(() => null).then((s) => {
  if (!s) return; song = s; $("cover").src = s.artworkUrl100.replace("100x100bb", "300x300bb"); $("title").textContent = s.trackName; tune.src = s.previewUrl; tune.volume = .7;
});
export function open(track) {
  count = track || count; const w = Math.min(460, screen.availWidth), h = Math.min(760, screen.availHeight);
  const phone = matchMedia("(pointer: coarse)").matches; if (!phone) window.open(ARTIST, "middeko", `popup,width=${w},height=${h},left=${Math.max(0, screenX + outerWidth - w - 20)},top=${Math.max(0, screenY + 60)}`);
  box.showModal(); document.documentElement.style.overflow = "hidden"; play(); newest.then(play); count("BrowserMosh");
}
const play = () => { if (song && box.open && !ready) { tune.muted = false; tune.play().then(name, name); } else name(); };
const name = () => { $("hush").textContent = tune.paused ? "Play" : "Pause"; };
$("hush").onclick = () => { if (tune.paused) { video.pause(); tune.play().catch(() => {}); } else tune.pause(); }; tune.onplay = tune.onpause = name;
$("artist").href = ARTIST; $("artist").onclick = () => count("Spotify");
$("leave").onclick = () => box.close();
box.addEventListener("close", () => { document.documentElement.style.overflow = ""; tune.pause(); video.pause(); if (recorder) recorder.stop(); });

/* controls */
STYLES.forEach((s, i) => { const b = document.createElement("button"); b.type = "button"; b.textContent = s; b.setAttribute("aria-pressed", !i); b.onclick = () => { style = i; [...$("ways9").children].forEach((c, j) => c.setAttribute("aria-pressed", j === i)); tell(); }; $("ways9").append(b); });
const word = { every: (v) => BARS[v] === 1 ? "1 bar" : BARS[v] + " bars", melt: () => { const b = SHARE[$("melt").value] * BARS[$("every").value] * 4; return !b ? "never" : b < 1 ? "half a beat" : b < 4 ? b + (b === 1 ? " beat" : " beats") : b / 4 + (b === 4 ? " bar" : " bars"); }, loop: (v) => v + " frames", smear: (v) => v * 10 + "%", damage: (v) => v * 10 + "%" };
const tell = () => {
  for (const id in word) $(id + "-is").textContent = word[id](+$(id).value);
  if (worker) worker.postMessage({ set: { style: STYLES[style], bpm: Math.max(40, Math.min(300, +$("bpm").value || 148)), start, every: BARS[$("every").value], melt: SHARE[$("melt").value] * BARS[$("every").value], loop: +$("loop").value, smear: $("smear").value / 10, damage: +$("damage").value } });
};
for (const id of [...Object.keys(word), "bpm"]) $(id).addEventListener("input", tell);
$("bpm").addEventListener("change", () => { start = 0; tell(); });

/* one frame goes to the worker at a time, so the page never falls behind */
const next = video.requestVideoFrameCallback ? (f) => video.requestVideoFrameCallback(f) : (f) => requestAnimationFrame(() => f(0, { mediaTime: video.currentTime }));
const grab = (now, meta) => {
  next(grab); const t = meta.mediaTime; if (!ready || t === last) return; if (busy) { waiting = t; return; }
  if (t < last - .05 || t > last + 1) worker.postMessage({ reset: true }); else if (t > last) fps += (Math.min(60, Math.max(10, 1 / (t - last))) - fps) * .05;
  last = t; busy = true; pen.drawImage(video, 0, 0, small.width, small.height); const p = pen.getImageData(0, 0, small.width, small.height); worker.postMessage({ px: p.data.buffer, time: t, fps }, [p.data.buffer]);
};
/* a slow computer gets a smaller picture instead of a stuttering one */
let slow = 0;
const fit = (max) => { const k = Math.min(1, max / Math.max(video.videoWidth, video.videoHeight)), w = Math.max(32, Math.round(video.videoWidth * k / 2) * 2), h = Math.max(32, Math.round(video.videoHeight * k / 2) * 2); view.width = small.width = w; view.height = small.height = h; worker.postMessage({ size: [w, h] }); slow = 0; };
const show = ({ data }) => { busy = false; if (data.px.byteLength !== view.width * view.height * 4) return; slow = data.ms > 45 ? slow + 1 : Math.max(0, slow - 1); if (slow > 25 && !recorder && Math.max(view.width, view.height) > 400) return fit(Math.max(view.width, view.height) * .7); ctx.putImageData(new ImageData(new Uint8ClampedArray(data.px), view.width, view.height), 0, 0); window.moshMs = data.ms; };

async function load(file) {
  if (!file || recorder) return; if (!/^video\//.test(file.type) && !/\.(mp4|mov|webm|m4v|mkv)$/i.test(file.name)) return say("That's not a video. Try an mp4, mov or webm.");
  tune.pause(); ready = false; made = null; $("save").hidden = true; say("Opening it"); if (url) URL.revokeObjectURL(url); url = URL.createObjectURL(file); video.src = url;
  try { await new Promise((ok, no) => { video.onloadeddata = ok; video.onerror = no; }); } catch { return say("Your browser can't play that one. Export it as an mp4 and try again, or use the app. It opens anything."); }
  if (!worker) { worker = new Worker("mosh-worker.js"); worker.onmessage = show; next(grab); } fit(matchMedia("(pointer: coarse)").matches ? 640 : 960); start = 0; last = -1; tell(); ready = true; box.classList.add("on"); $("made").hidden = false; count("BrowserVideo");
  hear(file); go();
}
const go = () => { tune.pause(); wire(); video.play().then(() => { $("roll").textContent = "Pause"; }).catch(() => { $("roll").textContent = "Play"; say("Press play."); }); };
video.onpause = () => { $("roll").textContent = "Play"; }; video.onplay = () => { $("roll").textContent = "Pause"; };
$("roll").onclick = () => { if (video.paused) go(); else video.pause(); }; video.loop = true;
function wire() { if (audio) { audio.resume(); return; } audio = new AudioContext(); const from = audio.createMediaElementSource(video); tap = audio.createMediaStreamDestination(); from.connect(audio.destination); from.connect(tap); audio.resume(); }

/* listens for the tempo and the first beat, the same way the app does */
async function hear(file) {
  if (file.size > 4e8) return say("It's a big one, so type the bpm.");
  say("Listening for the beat"); const mine = url;
  try {
    const all = await new OfflineAudioContext(1, 1, 44100).decodeAudioData(await file.arrayBuffer()), rate = 11025, off = new OfflineAudioContext(1, Math.ceil(Math.min(600, all.duration) * rate), rate), s = off.createBufferSource(); s.buffer = all; s.connect(off.destination); s.start();
    const x = (await off.startRendering()).getChannelData(0), ear = new Worker("listen-worker.js"); const h = await new Promise((ok) => { ear.onmessage = (e) => ok(e.data); ear.onerror = () => ok(null); ear.postMessage(x, [x.buffer]); }); ear.terminate(); if (mine !== url) return;
    if (!h) return say("No clear beat in this one. Type the bpm."); $("bpm").value = h.bpm; start = h.first; tell(); say("Heard " + h.bpm + " bpm");
  } catch { if (mine === url) say("No sound to listen to. Type the bpm."); }
}

/* saving plays it once from the start and records it */
$("export").onclick = async () => {
  if (recorder) { recorder.stop(); return; } if (!ready) return;
  const kinds = ["video/mp4;codecs=avc1.640028,mp4a.40.2", "video/mp4;codecs=avc1.4d0028,mp4a.40.2", "video/mp4;codecs=avc1.42E01F,mp4a.40.2", "video/mp4;codecs=avc1.42E01F,opus", "video/webm;codecs=vp9,opus", "video/webm", "video/mp4"], type = window.MediaRecorder && kinds.find((t) => MediaRecorder.isTypeSupported(t)); if (!type || !view.captureStream) return say("This browser can't save video. Try Chrome, or use the app.");
  video.pause(); wire(); video.loop = false; worker.postMessage({ reset: true }); video.currentTime = 0; await new Promise((ok) => { video.onseeked = ok; setTimeout(ok, 1500); });
  const stream = new MediaStream([...view.captureStream(Math.min(60, Math.round(fps))).getVideoTracks(), ...tap.stream.getAudioTracks()]), bits = []; recorder = new MediaRecorder(stream, { mimeType: type, videoBitsPerSecond: 2e7, audioBitsPerSecond: 256000 });
  recorder.ondataavailable = (e) => { if (e.data.size) bits.push(e.data); }; video.onended = () => setTimeout(() => recorder && recorder.stop(), 150);
  const tick = setInterval(() => { say("Saving " + Math.floor(100 * video.currentTime / video.duration) + "%. Keep this tab open."); }, 250);
  recorder.onstop = () => { clearInterval(tick); recorder = null; video.onended = null; video.loop = true; $("export").textContent = "Save the video"; if (made) URL.revokeObjectURL(made); made = URL.createObjectURL(new Blob(bits, { type })); const a = $("save"); a.href = made; a.download = "datamosh" + (/mp4/.test(type) ? ".mp4" : ".webm"); a.hidden = false; a.click(); say("Saved. If nothing downloaded, click below."); count("BrowserSave"); };
  recorder.start(1000); $("export").textContent = "Stop and save"; video.play();
};
document.addEventListener("visibilitychange", () => { if (document.hidden && recorder) say("Come back to this tab or the video freezes."); });

$("pick").onchange = (e) => { load(e.target.files[0]); e.target.value = ""; };
box.addEventListener("dragover", (e) => { e.preventDefault(); }); box.addEventListener("drop", (e) => { e.preventDefault(); load(e.dataTransfer.files[0]); }); tell();
