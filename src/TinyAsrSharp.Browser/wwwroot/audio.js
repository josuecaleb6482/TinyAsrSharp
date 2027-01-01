// Audio for TinyASR: mono, 16 kHz, 32-bit float. The browser decodes and resamples.
const RATE = 16000;
const toBytes = samples => new Uint8Array(samples.buffer, samples.byteOffset, samples.byteLength);

export async function decode(file) {
  const audio = await new OfflineAudioContext(1, 1, RATE).decodeAudioData(file.slice().buffer);
  const mono = audio.getChannelData(0).slice();
  for (let c = 1; c < audio.numberOfChannels; c++) {
    const channel = audio.getChannelData(c);
    for (let i = 0; i < mono.length; i++) mono[i] += channel[i];
  }
  if (audio.numberOfChannels > 1) for (let i = 0; i < mono.length; i++) mono[i] /= audio.numberOfChannels;
  return toBytes(mono);
}

export async function record(callback) {
  const stream = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1, echoCancellation: true, noiseSuppression: true } });
  const context = new AudioContext({ sampleRate: RATE });
  const close = async () => { stream.getTracks().forEach(t => t.stop()); await context.close(); };
  try {
    await context.audioWorklet.addModule(new URL("./recorder.js", import.meta.url));
    const source = context.createMediaStreamSource(stream);
    const recorder = new AudioWorkletNode(context, "tinyasr-recorder", { numberOfOutputs: 0, channelCount: 1, channelCountMode: "explicit" });
    // One call at a time. What is said meanwhile waits here and goes in the next call as a bigger block, so a slow moment
    // never leaves a queue of calls behind.
    const waiting = [];
    let last = null;
    const send = async () => {
      while (waiting.length) {
        const next = waiting.splice(0, 10); // up to a second, so that the text keeps moving
        const block = new Float32Array(next.reduce((n, b) => n + b.length, 0));
        let at = 0;
        for (const b of next) { block.set(b, at); at += b.length; }
        await callback.invokeMethodAsync("Push", toBytes(block)).catch(e => console.error(e));
      }
      last = null;
    };
    const flushed = new Promise(resolve => {
      recorder.port.onmessage = ({ data }) => {
        if (data === null) return resolve();
        waiting.push(data);
        last ??= send();
      };
    });
    source.connect(recorder);
    return {
      // returns once the last block has been handled
      async stop() {
        recorder.port.postMessage("stop");
        await Promise.race([flushed, new Promise(resolve => setTimeout(resolve, 1000))]);
        source.disconnect();
        await close();
        await last;
      },
    };
  } catch (e) { await close(); throw e; }
}
