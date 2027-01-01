# Third-party notices

The package TinyAsrSharp contains native libraries, and TinyAsrSharp.Browser contains WebAssembly files, built from the
projects below without changes to their code. The files `worker.js` and `helper.js` of TinyAsrSharp.Browser are based on the
demo page of TinyASR, and were changed.

## TinyASR

- Source: https://github.com/dkaraush/tinyasr, at commit `c2e03f26442ab2e4b9e14c3919a85eede2f86d84`
- License: Apache License 2.0. The [LICENSE](LICENSE) file has its text.

Versions of TinyASR before commit `ded454f` (29 December 2026), which include version 0.1.0 on crates.io, were published
under the GPL 3.0. This package does not contain them.

## Rust standard library

- Source: https://github.com/rust-lang/rust
- License: MIT or Apache License 2.0, at your choice. Used here under the Apache License 2.0.

## Models (not included)

The package does not contain models. The ones that TinyASR publishes have their own terms:

- TinyASR models (`*.tzf`, `tinylid.bin`, `tinypar.tpar`): Apache License 2.0. According to their author, they were trained
  mainly on [YODAS v3](https://huggingface.co/datasets/espnet/yodas3) (CC BY 3.0).
- Silero VAD (`silero_vad.onnx`): [MIT](https://github.com/snakers4/silero-vad/blob/master/LICENSE), Copyright (c)
  2020-present Silero Team.
