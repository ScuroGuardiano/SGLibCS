//! WebAssembly (WASI) face of [`math_core_shim`]: compiled to `wasm32-wasip1` and hosted from
//! .NET via Wasmtime (`ScuroGuardiano.Ports.MathCore.Wasm`). Only the ABI lives here.
//!
//! # ABI
//!
//! All pointers and lengths are `u32` offsets/sizes in the module's linear memory. Strings are
//! UTF-8 and never NUL-terminated.
//!
//! | export                                   | meaning                                           |
//! |------------------------------------------|---------------------------------------------------|
//! | `mc_abi_version() -> u32`                | [`ABI_VERSION`], checked by the host              |
//! | `mc_alloc(len) -> ptr`                   | allocate `len` bytes (align 1), 0 on failure      |
//! | `mc_free(ptr, len)`                      | free a block returned by `mc_alloc`               |
//! | `mc_out() -> ptr`                        | address of the [`Out`] result descriptor          |
//! | `mc_converter_new(ptr, len) -> status`   | JSON `ConfigDto` in; handle in `Out::aux`         |
//! | `mc_converter_free(handle) -> status`    | drop a converter                                  |
//! | `mc_convert(h, ptr, len, flags) -> st`   | LaTeX in; MathML (or error JSON) in `Out`         |
//! | `mc_convert_all(h, ptr, len) -> status`  | JSON array in, JSON array out (`convert_all`)     |
//! | `mc_reset_global_state(h) -> status`     | reset equation counter, labels and `\newcommand`s |
//!
//! Every fallible call returns a `Status` and leaves its payload in an internal buffer that
//! `Out { ptr, len }` points at. That buffer stays valid until the next call into the module, so
//! the host must copy it out before calling again.
//!
//! Error payloads are JSON (see `math_core_shim::latex_error_json`); spans are reported in
//! **UTF-16 code units**, because that is what the .NET host indexes strings with.
//!
//! Panics abort (`panic = "abort"`), which surfaces in the host as a wasm trap. The default panic
//! hook writes the message to WASI stderr, which the host captures for its exception message.
//! After a trap the instance must be thrown away: the abort skipped all destructors, so internal
//! state such as `RefCell` borrow flags may be left inconsistent.

use std::alloc::{Layout, alloc, dealloc};
use std::cell::RefCell;

use math_core::LatexToMathML;
use math_core_shim::{Reply, Status, convert, convert_all, new_converter};

/// Bumped whenever the ABI described in the module docs changes incompatibly.
pub const ABI_VERSION: u32 = 1;

/// Result descriptor the host reads after each call. `#[repr(C)]`, three little-endian `u32`s.
#[repr(C)]
#[derive(Debug, Default, Clone, Copy)]
pub struct Out {
    pub ptr: u32,
    pub len: u32,
    /// Extra integer result: the new handle for `mc_converter_new`, warning bits for `mc_convert`.
    pub aux: u32,
}

// ---------------------------------------------------------------------------------------------
// Instance state and the FFI layer.
// ---------------------------------------------------------------------------------------------

#[derive(Default)]
struct State {
    converters: Vec<Option<LatexToMathML>>,
    payload: Vec<u8>,
}

thread_local! {
    // wasm32-wasip1 has no threads, so these are plain statics there. Using `thread_local!`
    // also keeps the native unit tests (which run on many threads) free of data races.
    static STATE: RefCell<State> = RefCell::new(State::default());
    static OUT: RefCell<Out> = RefCell::new(Out::default());
}

fn publish(reply: Reply) -> i32 {
    let (status, payload, aux) = reply;
    STATE.with_borrow_mut(|st| {
        st.payload = payload;
        OUT.with_borrow_mut(|out| {
            out.ptr = st.payload.as_ptr() as usize as u32;
            out.len = st.payload.len() as u32;
            out.aux = aux;
        });
    });
    status as i32
}

fn bad_handle(handle: u32) -> Reply {
    (
        Status::InvalidHandle,
        format!("unknown converter handle {handle}").into_bytes(),
        0,
    )
}

fn with_converter(handle: u32, f: impl FnOnce(&mut LatexToMathML) -> Reply) -> i32 {
    // Take the converter out of the table while it runs, so no `RefCell` borrow is held during
    // the (potentially long) conversion itself.
    let conv = STATE.with_borrow_mut(|st| {
        st.converters
            .get_mut(handle as usize)
            .and_then(Option::take)
    });
    let Some(mut conv) = conv else {
        return publish(bad_handle(handle));
    };
    let reply = f(&mut conv);
    STATE.with_borrow_mut(|st| st.converters[handle as usize] = Some(conv));
    publish(reply)
}

/// # Safety
/// `ptr..ptr+len` must be a readable region of linear memory (or `len == 0`).
unsafe fn bytes<'a>(ptr: *const u8, len: usize) -> &'a [u8] {
    if len == 0 {
        &[]
    } else {
        // SAFETY: guaranteed by the caller.
        unsafe { std::slice::from_raw_parts(ptr, len) }
    }
}

#[unsafe(no_mangle)]
pub extern "C" fn mc_abi_version() -> u32 {
    ABI_VERSION
}

/// Allocates `len` bytes; returns 0 if `len` is 0 or the allocation failed (e.g. because the
/// host's memory limit was reached), so the host can report a clean error instead of a trap.
#[unsafe(no_mangle)]
pub extern "C" fn mc_alloc(len: usize) -> *mut u8 {
    match Layout::from_size_align(len, 1) {
        // SAFETY: the layout has a non-zero size.
        Ok(layout) if len > 0 => unsafe { alloc(layout) },
        _ => std::ptr::null_mut(),
    }
}

/// # Safety
/// `ptr` must come from [`mc_alloc`] with the same `len`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mc_free(ptr: *mut u8, len: usize) {
    if !ptr.is_null() && len > 0 {
        // SAFETY: guaranteed by the caller.
        unsafe { dealloc(ptr, Layout::from_size_align_unchecked(len, 1)) }
    }
}

#[unsafe(no_mangle)]
pub extern "C" fn mc_out() -> *const Out {
    OUT.with(|o| o.as_ptr() as *const Out)
}

/// # Safety
/// See [`bytes`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mc_converter_new(ptr: *const u8, len: usize) -> i32 {
    // SAFETY: guaranteed by the caller.
    let json = unsafe { bytes(ptr, len) };
    let reply = match new_converter(json) {
        Ok(conv) => STATE.with_borrow_mut(|st| {
            let handle = match st.converters.iter().position(Option::is_none) {
                Some(free) => {
                    st.converters[free] = Some(conv);
                    free
                }
                None => {
                    st.converters.push(Some(conv));
                    st.converters.len() - 1
                }
            };
            (Status::Ok, Vec::new(), handle as u32)
        }),
        Err(reply) => reply,
    };
    publish(reply)
}

#[unsafe(no_mangle)]
pub extern "C" fn mc_converter_free(handle: u32) -> i32 {
    let found = STATE.with_borrow_mut(|st| {
        st.converters
            .get_mut(handle as usize)
            .and_then(Option::take)
            .is_some()
    });
    publish(if found {
        (Status::Ok, Vec::new(), 0)
    } else {
        bad_handle(handle)
    })
}

/// # Safety
/// See [`bytes`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mc_convert(handle: u32, ptr: *const u8, len: usize, flags: u32) -> i32 {
    // SAFETY: guaranteed by the caller.
    let latex = unsafe { bytes(ptr, len) };
    with_converter(handle, |conv| convert(conv, latex, flags))
}

/// # Safety
/// See [`bytes`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mc_convert_all(handle: u32, ptr: *const u8, len: usize) -> i32 {
    // SAFETY: guaranteed by the caller.
    let json = unsafe { bytes(ptr, len) };
    with_converter(handle, |conv| convert_all(conv, json))
}

#[unsafe(no_mangle)]
pub extern "C" fn mc_reset_global_state(handle: u32) -> i32 {
    with_converter(handle, |conv| {
        conv.reset_global_state();
        (Status::Ok, Vec::new(), 0)
    })
}

/// Test hook: panics, so the host can verify its trap handling. Never called in normal use.
#[unsafe(no_mangle)]
pub extern "C" fn __mc_test_panic() {
    panic!("math_core_wasi test panic");
}

/// Test hook: spins forever, so the host can verify its timeout. Never called in normal use.
#[unsafe(no_mangle)]
pub extern "C" fn __mc_test_spin() {
    loop {
        std::hint::black_box(());
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn ffi_roundtrip() {
        let cfg = br#"{"annotation":true}"#;
        let st = unsafe { mc_converter_new(cfg.as_ptr(), cfg.len()) };
        assert_eq!(st, 0);
        let out = unsafe { *mc_out() };
        let handle = out.aux;
        let input = b"a^2";
        let st = unsafe { mc_convert(handle, input.as_ptr(), input.len(), 0) };
        assert_eq!(st, 0);
        // `Out::ptr` is a 32-bit wasm address, so natively we read the payload from the state.
        let out = unsafe { *mc_out() };
        let s = STATE.with_borrow(|st| String::from_utf8(st.payload.clone()).unwrap());
        assert_eq!(out.len as usize, s.len());
        assert!(s.contains("application/x-tex"), "{s}");
        assert_eq!(mc_converter_free(handle), 0);
        assert_eq!(mc_converter_free(handle), Status::InvalidHandle as i32);
    }
}
