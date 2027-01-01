// The page's side: starts the worker that runs TinyASR and turns its messages into promises.
export async function isCached(urls) {
  if (!globalThis.caches || !await caches.has("tinyasr-models")) return false;
  const cache = await caches.open("tinyasr-models");
  for (const url of urls.filter(u => u)) if (!await cache.match(new URL(url, document.baseURI).href)) return false;
  return true;
}

export function createEngine(progress) {
  const worker = new Worker(new URL("./worker.js", import.meta.url), { type: "module" });
  const pending = new Map();
  let next = 1, failure = null;
  const fail = message => {
    failure = new Error(message);
    for (const p of pending.values()) p.reject(failure);
    pending.clear();
  };
  worker.onerror = e => { e.preventDefault(); fail("The TinyASR worker failed: " + (e.message || "its script could not be loaded")); };
  worker.onmessage = ({ data }) => {
    if (data.progress !== undefined) { progress.invokeMethodAsync("Report", data.progress).catch(() => { }); return; }
    const p = pending.get(data.id);
    pending.delete(data.id);
    if (!p) return;
    // what .NET needs to throw the right exception: a JavaScript error only carries its message there
    if (data.url) p.resolve({ error: data.error, url: data.url });
    else if (data.error !== undefined) p.reject(new Error(data.error));
    else p.resolve(data.result);
  };
  return {
    call(op, args) {
      if (failure) return Promise.reject(failure);
      return new Promise((resolve, reject) => {
        const id = next++;
        pending.set(id, { resolve, reject });
        if (op === "load") {
          const [urls, threads] = args;
          args = [Object.fromEntries(["model", "vad", "paragraph", "language"].map((k, i) => [k, urls[i] && new URL(urls[i], document.baseURI).href])), threads];
        }
        worker.postMessage({ id, op, args });
      });
    },
    // the helper threads belong to the worker and end with it
    close() { fail("The engine was disposed."); worker.terminate(); },
  };
}
