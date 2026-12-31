//! Re-exports the official TinyASR C API (`tinyasr.h` and `tinylid.h`) from a dynamic library.
//!
//! Upstream only builds an `rlib` and a `staticlib`. Linking the crate here is enough: its `#[no_mangle]` functions
//! become exports of this `cdylib`.
pub use tinyasr;
