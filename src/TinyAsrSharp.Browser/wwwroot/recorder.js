// Gathers the microphone's audio in blocks of 100 ms.
registerProcessor("tinyasr-recorder", class extends AudioWorkletProcessor {
  constructor() {
    super();
    this.block = new Float32Array(1600);
    this.length = 0;
    this.stopped = false;
    this.port.onmessage = () => {
      if (this.length) this.port.postMessage(this.block.slice(0, this.length));
      this.port.postMessage(null);
      this.stopped = true;
    };
  }
  process([input]) {
    if (this.stopped) return false;
    for (const sample of input[0] ?? []) {
      this.block[this.length++] = sample;
      if (this.length === this.block.length) { this.port.postMessage(this.block.slice()); this.length = 0; }
    }
    return true;
  }
});
