// A helper thread of worker.js: the same module on the shared memory, with its own stack and thread-local storage. It
// runs its share of every parallel step. Based on web/index.html of https://github.com/dkaraush/tinyasr (Apache-2.0).
onmessage = ({ data: { module, memory, ctl, top, tls } }) => {
  const e = new WebAssembly.Instance(module, {
    env: { memory, now: () => performance.now() / 1000, parallel_for() { throw new Error("nested parallel step"); } },
  }).exports;
  e.__stack_pointer.value = top;
  e.__wasm_init_tls(tls);
  postMessage("up");
  for (let seen = 0; ;) {
    for (let k = 0; Atomics.load(ctl, 0) === seen; k++) if (k > 2000) Atomics.wait(ctl, 0, seen);
    seen = Atomics.load(ctl, 0);
    const n = ctl[1], task = ctl[4], ctx = ctl[5];
    for (let i; (i = Atomics.add(ctl, 2, 1)) < n;) e.tinyasr_web_task(task, ctx, i);
    Atomics.add(ctl, 3, 1);
    Atomics.notify(ctl, 3);
  }
};
