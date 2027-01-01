// Runs the official TinyASR engine (its C API, compiled to WebAssembly) away from the page's thread. All recognition is
// in the library: this only moves bytes and JSON. Based on web/index.html of https://github.com/dkaraush/tinyasr
// (Apache-2.0).
let x, memory, model = 0, detector = 0;
let helpers = 0, ctl, runTask;
const BASE = new URL("./", import.meta.url);

const bytes = () => new Uint8Array(memory.buffer);
function str(p) {
  if (!p) return null;
  const m = bytes();
  return new TextDecoder().decode(m.slice(p, m.indexOf(0, p)));
}
// copies data into the engine's memory while f runs
function withBytes(data, f) {
  if (!data) return f(0, 0);
  const p = x.tinyasr_alloc(data.length);
  if (!p) throw new Error("Out of memory.");
  bytes().set(data, p);
  try { return f(p, data.length); } finally { x.tinyasr_dealloc(p, data.length); }
}
const withString = (s, f) => withBytes(s == null ? null : new TextEncoder().encode(s + "\0"), f);
// calls f(err, length), which returns 0 on failure and then has the reason in err
function checked(f) {
  return withBytes(new Uint8Array(512), (err, n) => {
    const p = f(err, n);
    if (!p) throw new Error(str(err) || "TinyASR failed.");
    return p;
  });
}

// ---- threads: helper workers run the same module on shared memory

function parallel_for(n, task, ctx) {
  ctl[1] = n; ctl[4] = task; ctl[5] = ctx;
  Atomics.store(ctl, 2, 0); Atomics.store(ctl, 3, 0);
  Atomics.add(ctl, 0, 1); Atomics.notify(ctl, 0);
  for (let i; (i = Atomics.add(ctl, 2, 1)) < n;) runTask(task, ctx, i);
  // every helper reports once per step, so ctx is not used after this returns
  for (let k = 0, done; (done = Atomics.load(ctl, 3)) < helpers; k++) if (k > 2000) Atomics.wait(ctl, 3, done, 1);
}

async function wasm(name) {
  const get = async file => {
    const r = await fetch(new URL(file, BASE));
    if (!r.ok) throw new Error(`Could not download ${file}: HTTP ${r.status}.`);
    return r.arrayBuffer();
  };
  // a tiny module with one relaxed SIMD instruction: valid only where the browser has them
  const relaxed = WebAssembly.validate(new Uint8Array([0, 97, 115, 109, 1, 0, 0, 0, 1, 5, 1, 96, 0, 1, 123, 3, 2, 1, 0,
    10, 15, 1, 13, 0, 65, 1, 253, 15, 65, 2, 253, 15, 253, 128, 2, 11]));
  return WebAssembly.compile(await get(name + (relaxed ? "-relaxed.wasm" : ".wasm")));
}

async function startThreaded(threads) {
  const workers = [];
  let timeout;
  try {
    const module = await wasm("tinyasr-mt");
    memory = new WebAssembly.Memory({ initial: 1024, maximum: 16384, shared: true });
    ctl = new Int32Array(new SharedArrayBuffer(64)); // step, n, next task, helpers done, task, ctx
    const ex = new WebAssembly.Instance(module, { env: { memory, now, parallel_for } }).exports;
    const STACK = 1 << 20;
    await new Promise((resolve, reject) => {
      let up = 0;
      timeout = setTimeout(() => reject(new Error("the helper threads did not start")), 10000);
      for (let k = 1; k < threads; k++) {
        const w = new Worker(new URL("./helper.js", BASE), { type: "module" });
        workers.push(w);
        w.onerror = e => { e.preventDefault(); reject(new Error(e.message || "a helper thread could not start")); };
        w.onmessage = () => { if (++up === threads - 1) resolve(); };
        w.postMessage({ module, memory, ctl, top: ex.tinyasr_alloc(STACK) + STACK, tls: ex.tinyasr_alloc(ex.__tls_size.value) });
      }
    });
    helpers = workers.length;
    runTask = ex.tinyasr_web_task;
    return ex;
  } catch (e) {
    workers.forEach(w => w.terminate());
    console.warn("TinyASR: using one thread.", e);
    return null;
  } finally {
    clearTimeout(timeout);
  }
}

const now = () => performance.now() / 1000;

// Edge's enhanced security turns off the WebAssembly compiler: everything works, but some 20 times slower, too slow for
// live audio. A page cannot change that, only notice it: this loop of 5 million steps takes a few milliseconds compiled.
const LIMIT = 25; // ms
function isInterpreted() {
  const loop = new WebAssembly.Instance(new WebAssembly.Module(new Uint8Array([0, 97, 115, 109, 1, 0, 0, 0, 1, 5, 1, 96, 0, 1, 127, 3, 2, 1, 0, 7, 5, 1, 1, 114, 0, 0, 10, 26, 1, 24, 1, 1, 127, 3, 64, 32, 0, 65, 1, 106, 34, 0, 65, 192, 150, 177, 2, 73, 13, 0, 11, 32, 0, 11]))).exports.r;
  let best = Infinity;
  for (let i = 0; i < 3 && best > LIMIT; i++) { const t = performance.now(); loop(); best = Math.min(best, performance.now() - t); }
  return best > LIMIT;
}

async function start(threads) {
  threads = threads || Math.min(4, navigator.hardwareConcurrency || 1);
  x = threads > 1 && self.crossOriginIsolated ? await startThreaded(threads) : null;
  if (!x) {
    x = new WebAssembly.Instance(await wasm("tinyasr"), { env: { now } }).exports;
    memory = x.memory;
  }
}

// ---- models

class ModelError extends Error {
  constructor(message, url) { super(message); this.url = url; }
}
function blame(url, f) {
  try { return f(); } catch (e) { throw new ModelError(e.message, typeof url === "string" ? url : url(e.message)); }
}

// Downloads a model once: the browser's cache storage keeps it, as it was sent, for the next visits.
async function download(url, report = () => { }) {
  if (!url) return null;
  // the name of the cache is also in tinyasr.js
  const cache = self.caches ? await caches.open("tinyasr-models").catch(() => null) : null;
  let response = await cache?.match(url);
  const cached = !!response;
  response ??= await fetch(url).catch(e => { throw new ModelError(String(e?.message ?? e), url); });
  if (!response.ok) throw new ModelError(`HTTP ${response.status}`, url);
  const total = +response.headers.get("content-length") || 0;
  const parts = [];
  let size = 0;
  for (const reader = response.body.getReader(); ;) {
    const { done, value } = await reader.read();
    if (done) break;
    parts.push(value);
    size += value.length;
    if (total) report(Math.min(1, size / total));
  }
  report(1);
  const blob = new Blob(parts);
  if (cache && !cached) await cache.put(url, new Response(blob)).catch(e => console.warn("TinyASR: the model was not cached.", e));
  const head = new Uint8Array(await blob.slice(0, 2).arrayBuffer());
  const gzip = head[0] === 0x1f && head[1] === 0x8b; // a server may have decompressed it already
  return new Uint8Array(await (gzip ? new Response(blob.stream().pipeThrough(new DecompressionStream("gzip"))) : new Response(blob)).arrayBuffer());
}

// ---- operations

const withPcm = (audio, f) => withBytes(audio, (p, n) => f(p, n >> 2));
function setContext(set, handle, c) {
  const [title, description, caption, score] = c;
  if (title || description || caption) withString(title, t => withString(description, d => withString(caption, k => set(handle, t, d, k, score))));
}
function drain(file) {
  const pieces = [];
  for (let p; (p = x.tinyasr_file_next(file));) pieces.push(JSON.parse(str(p)));
  return pieces;
}

const operations = {
  async load(urls, threads) {
    let last = -1;
    const report = v => { const p = Math.floor(v * 100) / 100; if (p !== last) { last = p; postMessage({ progress: p }); } };
    const interpreted = isInterpreted();
    const [, asr, vad, para, lid] = await Promise.all([
      start(threads), download(urls.model, report), download(urls.vad), download(urls.paragraph), download(urls.language)]);
    withBytes(vad, (v, vn) => {
      // the reason names the file only when it is about the VAD
      model = blame(e => /vad|onnx/i.test(e) ? urls.vad : urls.model,
        () => withBytes(asr, (a, an) => checked((err, n) => x.tinyasr_load(a, an, v, vn, err, n))));
      if (para) blame(urls.paragraph, () => withBytes(para, (p, pn) => checked((err, n) => x.tinyasr_set_para(model, p, pn, err, n))));
      if (lid) {
        detector = withBytes(lid, (p, n) => x.tinylid_load(p, n));
        if (!detector) throw new ModelError("not a valid tinylid model", urls.language);
        if (x.tinylid_set_vad(detector, v, vn) !== 0) throw new ModelError("not a Silero VAD v5 or v6 model", urls.vad);
      }
    });
    if (helpers) x.tinyasr_set_parallel_for(model, x.tinyasr_web_parallel_for(), 0, helpers + 1);
    const languages = [];
    for (let i = 0; i < x.tinyasr_lang_count(model); i++) languages.push(str(x.tinyasr_lang(model, i)));
    return { languages, chunkMs: x.tinyasr_chunk_ms(model), threads: helpers + 1, interpreted };
  },
  detect(audio, candidates) {
    return withBytes(new Uint8Array(68), p => {
      const language = p + 4; // the probability goes first
      const found = withPcm(audio, (a, n) => withString(candidates, c => x.tinylid_detect(detector, a, n, c, language, 64, p)));
      if (found < 0) throw new Error("TinyASR could not run the language detection.");
      return found ? { language: str(language), probability: new DataView(memory.buffer).getFloat32(p, true) } : null;
    });
  },
  fileNew(language, beam, ...context) {
    const f = withString(language, l => checked((err, n) => x.tinyasr_file_new(model, l, beam, err, n)));
    setContext(x.tinyasr_file_set_context, f, context);
    return f;
  },
  filePush(f, audio) { withPcm(audio, (p, n) => x.tinyasr_file_push(f, p, n)); return drain(f); },
  fileFinish(f) { x.tinyasr_file_finish(f); return drain(f); },
  fileFree(f) { x.tinyasr_file_free(f); return null; },
  sessionNew(language, beam, lowCpu, ...context) {
    const s = withString(language, l => checked((err, n) => x.tinyasr_session_new(model, l, x.tinyasr_clock(), beam, lowCpu ? 1 : 0, err, n)));
    setContext(x.tinyasr_session_set_context, s, context);
    return s;
  },
  sessionPush: (s, audio) => JSON.parse(str(withPcm(audio, (p, n) => x.tinyasr_session_push(s, p, n)))),
  sessionFinish: s => JSON.parse(str(x.tinyasr_session_finish(s))),
  sessionFree(s) { x.tinyasr_session_free(s); return null; },
};

onmessage = async ({ data: { id, op, args } }) => {
  try {
    postMessage({ id, result: await operations[op](...args) });
  } catch (e) {
    postMessage({ id, error: String(e?.message ?? e), url: e?.url });
  }
};
