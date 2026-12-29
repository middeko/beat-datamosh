#!/usr/bin/env node
// Beat-synced datamosh. Keyframes at cuts are removed so shots smear together, and the
// last bars of every phrase repeat a short run of motion frames so the picture melts.
  // The source is only read. Output is always a new file.
  import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawn, spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { parseArgs } from "node:util";

const LOOP = 8, W = 160, H = 120;

export function findFfmpeg() {
  const list = [process.env.FFMPEG_PATH, "ffmpeg",
    process.env.LOCALAPPDATA && path.join(process.env.LOCALAPPDATA, "beat-datamosh", "ffmpeg.exe"),
    path.join(process.env.ProgramFiles || "C:\\Program Files", "Shutter Encoder", "Library", "ffmpeg.exe")];
  for (const item of list) {
    if (!item) continue;
    const out = String(spawnSync(item, ["-hide_banner", "-encoders"], { windowsHide: true, maxBuffer: 1 << 24 }).stdout || "");
    if ([" mpeg4 ", " libx264 ", " aac "].every((name) => out.includes(name))) return item;
  }
  throw new Error(
    "FFmpeg was not found. Install it or set the FFMPEG_PATH environment variable:\n" +
    " --Windows: winget install --id Gyan.FFmpeg --exact\n" +
    " --mac:   brew install ffmpeg\n" +
    " --Linux:  through your distro's package manager. pacman, apt, yay, etc"
  );
}

function run(ffmpeg, args, onData) {
  return new Promise((resolve, reject) => {
    const child = spawn(ffmpeg, ["-hide_banner", "-nostdin", "-v", "error", ...args], { windowsHide: true, stdio: ["ignore", "pipe", "pipe"] });
    let errors = "";
    child.stdout.on("data", onData || (() => {}));
    child.stderr.on("data", (d) => { errors = (errors + d).slice(-2000); });
    child.on("error", reject);
    child.on("close", (code) => (code === 0 ? resolve() : reject(new Error(`FFmpeg failed: ${errors.trim() || code}`))));
  });
}

const median = (a) => [...a].sort((x, y) => x - y)[a.length >> 1];

export function findCuts(diff) {
  const cuts = [];
  for (let i = 3; i < diff.length - 2; i++) {
    if (diff[i] > 14 && diff[i] > 2.5 * median(diff.slice(Math.max(1, i - 12), i + 13)) && (!cuts.length || i - cuts.at(-1) > 5)) cuts.push(i);
  }
  return cuts;
}

// Returns, for each output frame, the index of the coded frame to use.
  export function plan({ count, isKey, diff, resets, fps, barSeconds, every, melt }) {
    // A cut just after the beat stays clean too, or it would smear over the clean picture.
      const keep = new Set(resets.flatMap((r) => (r > 0 ? [r, r + 1, r + 2, r + 3] : [r])));
    const out = Array.from({ length: count }, (_, k) => (isKey[k] && !keep.has(k) && k + 1 < count ? k + 1 : k));
    const score = new Float64Array(Math.max(0, count - LOOP));
    for (let s = 0; s < score.length; s++) {
      let sum = 0, bad = false;
      for (let j = s; j < s + LOOP; j++) { sum += diff[j]; bad ||= isKey[j] || diff[j] > 14; }
      score[s] = bad ? -1 : sum / LOOP;
    }
    const strong = [];
    for (const s of [...score.keys()].sort((a, b) => score[b] - score[a])) {
      if (score[s] < 0 || strong.length === 10) break;
      if (strong.every((g) => Math.abs(g - s) > 120)) strong.push(s);
    }
    if (!strong.length) return out;
    resets.forEach((r, n) => {
      const start = Math.round(r + (every - melt) * barSeconds * fps), end = resets[n + 1] ?? count;
      if (start >= end) return;
      let best = -1;
      for (let s = Math.max(r + 1, start - 60); s < Math.min(start + 30, score.length); s++) if (best < 0 || score[s] > score[best]) best = s;
      const source = best >= 0 && score[best] > 5 ? best : strong[n % strong.length];
      for (let k = start; k < end; k++) out[k] = source + ((k - start) % LOOP);
    });
    return out;
  }

export function splitFrames(data) {
  const vop = Buffer.from([0, 0, 1, 0xb6]), at = [];
  for (let i = data.indexOf(vop); i >= 0; i = data.indexOf(vop, i + 4)) at.push(i);
  if (!at.length) throw new Error("No video frames were encoded.");
  const headers = [[0, 0, 1, 0xb0], [0, 0, 1, 0xb3], [0, 0, 1, 0]].map((x) => Buffer.from(x));
  const frames = at.map((p, k) => {
    let frame = data.subarray(p, at[k + 1] ?? data.length);
    for (const h of headers) { const j = frame.indexOf(h, 4); if (j > 0) frame = frame.subarray(0, j); }
    return frame;
  });
  return { header: data.subarray(0, at[0]), frames, isKey: at.map((p) => data[p + 4] >> 6 === 0) };
}

export function freeName(input, bpm) {
  const { dir, name } = path.parse(input);
  for (let n = 1; ; n++) {
    const file = path.join(dir, `${name} datamosh ${bpm}bpm${n > 1 ? ` ${n}` : ""}.mp4`);
    if (!fs.existsSync(file)) return file;
  }
}

export function checkOptions({ bpm, every = 4, melt = 1, offset = 0, start = 0, length, blocks = "fine" }) {
  if (!(bpm >= 40 && bpm <= 300)) throw new Error("bpm must be between 40 and 300.");
  if (!(every >= 1 && every <= 64)) throw new Error("every must be between 1 and 64 bars.");
  if (!(melt >= 0 && melt <= every)) throw new Error("melt must be between 0 and the value of every.");
  if (!(offset >= 0)) throw new Error("offset must be 0 or more seconds.");
  if (!(start >= 0)) throw new Error("start must be 0 or more seconds.");
  if (length !== undefined && !(length >= 0.5)) throw new Error("length must be at least 0.5 seconds.");
  if (blocks !== "fine" && blocks !== "big") throw new Error("blocks must be fine or big.");
  return { bpm, every, melt, offset, start, blocks, ...(length === undefined ? {} : { length }) };
}

export async function datamosh({ input, output, log = () => {}, ...options }) {
  const { bpm, every, melt, offset, start, length, blocks } = checkOptions(options);
  input = path.resolve(input);
  if (!fs.existsSync(input)) throw new Error(`Video not found: ${input}`);
  output = output ? path.resolve(output) : freeName(input, bpm);
  if (fs.existsSync(output)) throw new Error(`Output already exists: ${output}`);
  const ffmpeg = findFfmpeg();
  const source = [...(start ? ["-ss", String(start)] : []), ...(length ? ["-t", String(length)] : []), "-i", input];
  const temp = fs.mkdtempSync(path.join(os.tmpdir(), "datamosh-"));
  try {
    let info = "";
    await run(ffmpeg, [...source, "-map", "0:v:0", "-frames:v", "1", "-f", "framecrc", "-"], (d) => { info += d; });
    const tb = /#tb 0: (\d+)\/(\d+)/.exec(info);
    if (!tb) throw new Error("The frame rate could not be read.");
    const [den, num] = [Number(tb[1]), Number(tb[2])], rate = `${num}/${den}`, fps = num / den;

    log("1/4 Finding cuts");
    const diff = [], size = W * H;
    let last = null, frame = Buffer.alloc(size), fill = 0;
    await run(ffmpeg, [...source, "-map", "0:v:0", "-r", rate, "-vf", `scale=${W}:${H}:flags=fast_bilinear,format=gray`, "-f", "rawvideo", "-"], (d) => {
      for (let i = 0; i < d.length;) {
        const n = Math.min(size - fill, d.length - i);
        d.copy(frame, fill, i, i + n); fill += n; i += n;
        if (fill < size) continue;
        let sum = 0;
        if (last) for (let k = 0; k < size; k++) sum += Math.abs(frame[k] - last[k]);
        diff.push(sum / size);
        [last, frame, fill] = [frame, last || Buffer.alloc(size), 0];
      }
    });
    const cuts = findCuts(diff), barSeconds = 240 / bpm, resets = [0];
    for (let i = 0, f; (f = Math.round((offset + i * every * barSeconds) * fps)) < diff.length; i++) if (f > 0) resets.push(f);
    const keys = [...new Set([...cuts, ...resets])].sort((a, b) => a - b);

    log(`2/4 Encoding (${cuts.length} cuts, ${resets.length} phrases)`);
    const base = path.join(temp, "base.m4v"), moshed = path.join(temp, "moshed.m4v");
    // Output is capped at 1080 on the short side. Fine blocks are made by moshing at twice that size.
      const fit = (cap, k) => `scale='if(gte(iw,ih),-2,trunc(min(${cap},iw)/2)*${2 * k})':'if(gte(iw,ih),trunc(min(${cap},ih)/2)*${2 * k},-2)':flags=bicubic`;
    const scale = fit(1080, blocks === "fine" ? 2 : 1), shrink = blocks === "fine" ? ",scale='trunc(iw/4)*2':'trunc(ih/4)*2':flags=area" : "";
    await run(ffmpeg, [...source, "-map", "0:v:0", "-r", rate, "-vf", scale, "-c:v", "mpeg4", "-q:v", "3", "-g", "99999", "-bf", "0",
      "-strict", "-2", "-sc_threshold", "1000000000", "-pix_fmt", "yuv420p",
      "-force_key_frames", keys.map((k) => Math.max(0, (k - 0.4) / fps).toFixed(5)).join(","), "-f", "m4v", base]);

    log("3/4 Moshing");
    const { header, frames, isKey } = splitFrames(fs.readFileSync(base));
    while (diff.length < frames.length) diff.push(0);
    const order = plan({ count: frames.length, isKey, diff, resets: resets.filter((r) => r < frames.length), fps, barSeconds, every, melt });
    const file = fs.openSync(moshed, "w");
    fs.writeSync(file, header);
    for (const k of order) fs.writeSync(file, frames[k]);
    fs.closeSync(file);

    log("4/4 Exporting");
    const done = path.join(temp, "out.mp4");
    await run(ffmpeg, ["-f", "m4v", "-i", moshed, ...source, "-map", "0:v:0", "-map", "1:a:0?", "-vf", `settb=1/${num},setpts=N*${den}${shrink}`, "-r", rate,
      "-c:v", "libx264", "-preset", "veryfast", "-crf", "16", "-g", "30", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", done]);
    fs.copyFileSync(done, output, fs.constants.COPYFILE_EXCL);
    return { output, frames: order.length, cuts: cuts.length, phrases: resets.length };
  } finally {
    fs.rmSync(temp, { recursive: true, force: true });
  }
}

// Background jobs, for calling this from another Node program: state lives in a small JSON file per job.
  const jobFile = (id) => path.join(os.tmpdir(), `beat-datamosh-${id}.json`);
export function startJob({ input, output, ...options }) {
  const o = checkOptions(options);
  if (!path.isAbsolute(input) || !fs.existsSync(input)) throw new Error("source_path must be the full path of an existing video.");
  const target = output || freeName(input, o.bpm);
  if (fs.existsSync(target)) throw new Error(`Output already exists: ${target}`);
  const id = `${Date.now()}`;
  fs.writeFileSync(jobFile(id), JSON.stringify({ status: "running", step: "starting", output: target }));
  spawn(process.execPath, [fileURLToPath(import.meta.url), input, "--output", target, "--job", id,
    ...Object.entries(o).flatMap(([k, v]) => [`--${k}`, String(v)])], { detached: true, stdio: "ignore", windowsHide: true }).unref();
  return { job_id: id, status: "running", output: target };
}
export function readJob(id) {
  if (!/^\d+$/.test(id || "") || !fs.existsSync(jobFile(id))) throw new Error("Unknown datamosh job_id.");
  return { job_id: id, ...JSON.parse(fs.readFileSync(jobFile(id), "utf8")) };
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const USAGE = "Usage: node datamosh.mjs VIDEO --bpm 148 [--every 4] [--melt 1] [--offset 0] [--start 0] [--length SECONDS] [--blocks fine|big] [--output FILE]";
  const s = { type: "string" };

  const jobArg = process.argv.find((a) => a.startsWith('--job='));
  const jobIdx = process.argv.indexOf('--job');
  const jobId = jobArg ? jobArg.slice(6) : jobIdx !== -1 ? process.argv[jobIdx + 1] : undefined;
  const save = (state) => {
    if (jobId) fs.writeFileSync(jobFile(jobId), JSON.stringify(state));
  };

  let v, positionals;
  try {
    ({ values: v, positionals } = parseArgs({
      allowPositionals: true, 
      options: {
        bpm: s, 
        every: s, 
        melt: s, 
        offset: s,
        start: s, 
        length: s,
        blocks: s, 
        output: s, 
        job: s, 
        help: {
          type: "boolean",
          short: "h",
        },
      } 
    }));

  } catch (err) {
    let msg = err.message;
    //just bag flag? washed on regex i think
    const badFlag = err.message.match(/'([^']+)'/)?.[1];
    if (err.code === "ERR_PARSE_ARGS_UNKNOWN_OPTION") {
      msg = badFlag ? `Unknown flag: ${badFlag}` : "Unknown flag provided.";
    } else if (err.code === "ERR_PARSE_ARGS_INVALID_OPTION_VALUE") {
      if (err.message.includes("does not take")) {
        msg = badFlag ? `Flag ${badFlag} does not accept a value.` : "Unexpected flag value.";
      } else {
        msg = badFlag ? `Flag ${badFlag} requires a value.` : "Missing flag value.";
      }
    }
    save({ status: 'failed', error: msg }); 
    console.error(`STOPPED: ${msg}\n${USAGE}`);
    process.exit(1);
  }
  // const save = (state) => { if (v.job) fs.writeFileSync(jobFile(v.job), JSON.stringify(state)); };
  
  const failUsage = (msg) => {
    throw new Error(msg ? `${msg}\n${USAGE}` : USAGE);
  };

  const valNum = (x, flagName) => {
    if (x === undefined) return undefined;
    if (String(x).trim() === "") {
     failUsage(`Usage Error: ${flagName} requires a numeric value.`);
    }
    const num = Number(x);
    if (!Number.isFinite(num)) {
      failUsage(`Usage Error: Invalid number for ${flagName}: "${x}"`);
    }
    return num;
  };


  if (v.help) {
    console.log(USAGE);
    process.exit(0);
  }
  try {
    // only 2 are required so more useful to throw on those 
    if (!positionals[0]) failUsage("Missing required VIDEO argument.");
    if (v.bpm === undefined) failUsage("Missing required bpm flag.");
    if (v.blocks !== undefined && !['fine', 'big'].includes(v.blocks)) {
      failUsage(`Usage Error: blocks must be 'fine' or 'big' (got '${v.blocks}').`);
    }
    const result = await datamosh({
      input: positionals[0],
      output: v.output, 
      bpm:    valNum(v.bpm, "bpm"),
      every:  valNum(v.every, "every"),
      melt:   valNum(v.melt, "melt"), 
      offset: valNum(v.offset, "offset"), 
      start:  valNum(v.start, "start"), 
      length: valNum(v.length, "length"), 
      blocks: v.blocks,
      log: (step) => {
        console.log(step);
        save({ status: "running", step, output: v.output });
        }
    });
    save({ status: "complete", ...result });
    console.log(`DONE: ${result.output}`);
  } catch (error) {
    save({ status: "failed", error: error.message });
    console.error(`STOPPED: ${error.message}`);
    process.exitCode = 1;
  }
}
