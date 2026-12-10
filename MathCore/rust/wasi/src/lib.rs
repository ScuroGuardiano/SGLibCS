// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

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
//! | `mc_clear_out()`                         | drop the payload buffer (preserving `Out::aux`)   |
//! | `mc_converter_new(ptr, len) -> status`   | JSON `ConfigDto` in; handle in `Out::aux`         |
//! | `mc_converter_free(handle) -> status`    | drop a converter                                  |
//! | `mc_convert(h, ptr, len, flags) -> st`   | LaTeX in; MathML (or error JSON) in `Out`         |
//! | `mc_convert_all(h, ptr, len) -> status`  | JSON array in, JSON array out (`convert_all`)     |
//! | `mc_reset_global_state(h) -> status`     | reset equation counter, labels and `\newcommand`s |
//!
//! Every fallible call returns a `Status` and leaves its payload in an internal buffer that
//! `Out { ptr, len }` points at. That buffer stays valid until `mc_clear_out()` or the next call
//! into the module, so the host must copy it out before clearing or calling again.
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
use math_core_shim::{Reply, Status, convert, convert_all, invalid, new_converter};

/// Bumped whenever the ABI described in the module docs changes incompatibly.
pub const ABI_VERSION: u32 = 2;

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

fn clear_payload() {
    STATE.with_borrow_mut(|st| {
        // Replace with an empty Vec so the previous heap allocation is actually freed,
        // rather than keeping capacity pinned across calls or while idle.
        st.payload = Vec::new();
        OUT.with_borrow_mut(|out| {
            out.ptr = 0;
            out.len = 0;
        });
    });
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

/// Converts a `(ptr, len)` pair from linear memory into a byte slice, rejecting `(null, len > 0)`
/// instead of passing a null pointer to [`std::slice::from_raw_parts`].
///
/// # Safety
/// When `len > 0` and `ptr` is non-null, `ptr..ptr+len` must be a readable region of linear memory.
unsafe fn bytes<'a>(ptr: *const u8, len: usize) -> Result<&'a [u8], Reply> {
    if len == 0 {
        Ok(&[])
    } else if ptr.is_null() {
        Err(invalid("null input pointer with non-zero length"))
    } else {
        // SAFETY: `ptr` is non-null and the caller guarantees `ptr..ptr+len` is readable.
        Ok(unsafe { std::slice::from_raw_parts(ptr, len) })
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
    if !ptr.is_null()
        && len > 0
        && let Ok(layout) = Layout::from_size_align(len, 1)
    {
        // SAFETY: guaranteed by the caller.
        unsafe { dealloc(ptr, layout) }
    }
}

#[unsafe(no_mangle)]
pub extern "C" fn mc_out() -> *const Out {
    OUT.with(|o| o.as_ptr() as *const Out)
}

/// Drops the stored output payload buffer and zeroes `Out::ptr`/`Out::len`, preserving `Out::aux`.
#[unsafe(no_mangle)]
pub extern "C" fn mc_clear_out() {
    clear_payload();
}

/// # Safety
/// See [`bytes`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mc_converter_new(ptr: *const u8, len: usize) -> i32 {
    clear_payload();
    // SAFETY: guaranteed by the caller.
    let json = match unsafe { bytes(ptr, len) } {
        Ok(b) => b,
        Err(reply) => return publish(reply),
    };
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
    clear_payload();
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
    clear_payload();
    // SAFETY: guaranteed by the caller.
    let latex = match unsafe { bytes(ptr, len) } {
        Ok(b) => b,
        Err(reply) => return publish(reply),
    };
    with_converter(handle, |conv| convert(conv, latex, flags))
}

/// # Safety
/// See [`bytes`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mc_convert_all(handle: u32, ptr: *const u8, len: usize) -> i32 {
    clear_payload();
    // SAFETY: guaranteed by the caller.
    let json = match unsafe { bytes(ptr, len) } {
        Ok(b) => b,
        Err(reply) => return publish(reply),
    };
    with_converter(handle, |conv| convert_all(conv, json))
}

#[unsafe(no_mangle)]
pub extern "C" fn mc_reset_global_state(handle: u32) -> i32 {
    clear_payload();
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
    use math_core_shim::{FLAG_BLOCK, FLAG_GLOBAL_STATE, WARN_UNKNOWN_COMMANDS};

    use super::*;

    fn read_payload_utf8() -> String {
        STATE.with_borrow(|st| String::from_utf8(st.payload.clone()).unwrap())
    }

    fn payload_capacity() -> usize {
        STATE.with_borrow(|st| st.payload.capacity())
    }

    fn new_default_converter(cfg: &[u8]) -> u32 {
        let st = unsafe { mc_converter_new(cfg.as_ptr(), cfg.len()) };
        assert_eq!(st, Status::Ok as i32);
        unsafe { *mc_out() }.aux
    }

    #[test]
    fn abi_version_matches_constant() {
        assert_eq!(mc_abi_version(), ABI_VERSION);
    }

    #[test]
    fn ffi_roundtrip() {
        let cfg = br#"{"annotation":true}"#;
        let handle = new_default_converter(cfg);
        let input = b"a^2";
        let st = unsafe { mc_convert(handle, input.as_ptr(), input.len(), 0) };
        assert_eq!(st, Status::Ok as i32);
        // `Out::ptr` is a 32-bit wasm address, so natively we read the payload from the state.
        let out = unsafe { *mc_out() };
        let s = read_payload_utf8();
        assert_eq!(out.len as usize, s.len());
        assert!(s.contains("application/x-tex"), "{s}");
        assert_eq!(mc_converter_free(handle), Status::Ok as i32);
        assert_eq!(mc_converter_free(handle), Status::InvalidHandle as i32);
    }

    #[test]
    fn null_pointer_with_nonzero_length_is_rejected() {
        // Null with zero length is treated as an empty slice (default config).
        let st = unsafe { mc_converter_new(std::ptr::null(), 0) };
        assert_eq!(st, Status::Ok as i32);
        let handle = unsafe { *mc_out() }.aux;

        // Null with non-zero length must return InvalidArgument instead of UB.
        let st = unsafe { mc_converter_new(std::ptr::null(), 8) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(read_payload_utf8().contains("null"));

        let st = unsafe { mc_convert(handle, std::ptr::null(), 4, 0) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(read_payload_utf8().contains("null"));

        let st = unsafe { mc_convert_all(handle, std::ptr::null(), 4) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(read_payload_utf8().contains("null"));

        // Null with zero length for conversion succeeds as empty input.
        let st = unsafe { mc_convert(handle, std::ptr::null(), 0, 0) };
        assert_eq!(st, Status::Ok as i32);
        assert_eq!(read_payload_utf8(), "<math></math>");

        assert_eq!(mc_converter_free(handle), Status::Ok as i32);
    }

    #[test]
    fn clear_out_releases_payload_and_preserves_aux() {
        let handle = new_default_converter(br#"{"ignoreUnknownCommands":true}"#);
        let input = br"\nosuchcmd";
        let st = unsafe { mc_convert(handle, input.as_ptr(), input.len(), 0) };
        assert_eq!(st, Status::Ok as i32);

        let before = unsafe { *mc_out() };
        assert!(before.len > 0);
        assert_eq!(before.aux & WARN_UNKNOWN_COMMANDS, WARN_UNKNOWN_COMMANDS);
        assert!(payload_capacity() > 0);

        mc_clear_out();

        let after = unsafe { *mc_out() };
        assert_eq!(after.ptr, 0);
        assert_eq!(after.len, 0);
        assert_eq!(after.aux, before.aux);
        assert_eq!(payload_capacity(), 0);
        assert!(read_payload_utf8().is_empty());

        assert_eq!(mc_converter_free(handle), Status::Ok as i32);
    }

    #[test]
    fn subsequent_calls_drop_previous_payload_allocation() {
        let handle = new_default_converter(b"{}");
        let big = "x".repeat(4096);
        let st = unsafe { mc_convert(handle, big.as_ptr(), big.len(), 0) };
        assert_eq!(st, Status::Ok as i32);
        assert!(payload_capacity() >= 4096);

        // Resetting global state drops the prior payload immediately rather than retaining it.
        assert_eq!(mc_reset_global_state(handle), Status::Ok as i32);
        assert_eq!(payload_capacity(), 0);
        assert_eq!(unsafe { *mc_out() }.len, 0);

        // Calling mc_convert with a tiny input also replaces the large allocation.
        let st = unsafe { mc_convert(handle, big.as_ptr(), big.len(), 0) };
        assert_eq!(st, Status::Ok as i32);
        let big_cap = payload_capacity();
        assert!(big_cap >= 4096);

        let tiny = b"x";
        let st = unsafe { mc_convert(handle, tiny.as_ptr(), tiny.len(), 0) };
        assert_eq!(st, Status::Ok as i32);
        assert!(payload_capacity() < big_cap);

        assert_eq!(mc_converter_free(handle), Status::Ok as i32);
    }

    #[test]
    fn convert_all_and_invalid_json_paths() {
        let handle = new_default_converter(b"{}");
        let batch = br#"[{"latex":"\\eqref{eq1}"},{"latex":"\\begin{equation}x\\label{eq1}\\end{equation}","block":true},{"latex":"\\frac{"}]"#;
        let st = unsafe { mc_convert_all(handle, batch.as_ptr(), batch.len()) };
        assert_eq!(st, Status::Ok as i32);
        let payload = read_payload_utf8();
        assert!(payload.contains("(1)"), "{payload}");
        assert!(payload.contains("\"error\""), "{payload}");
        assert!(payload.contains("\"message\""), "{payload}");

        let bad = b"not valid json";
        let st = unsafe { mc_convert_all(handle, bad.as_ptr(), bad.len()) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(read_payload_utf8().contains("invalid snippet list"));

        assert_eq!(mc_converter_free(handle), Status::Ok as i32);
    }

    #[test]
    fn reset_global_state_resets_equation_counter() {
        let handle = new_default_converter(b"{}");
        let eq = br"\begin{equation}x\end{equation}";
        let flags = FLAG_BLOCK | FLAG_GLOBAL_STATE;

        assert_eq!(
            unsafe { mc_convert(handle, eq.as_ptr(), eq.len(), flags) },
            Status::Ok as i32
        );
        assert!(read_payload_utf8().contains("(1)"));

        assert_eq!(
            unsafe { mc_convert(handle, eq.as_ptr(), eq.len(), flags) },
            Status::Ok as i32
        );
        assert!(read_payload_utf8().contains("(2)"));

        assert_eq!(mc_reset_global_state(handle), Status::Ok as i32);

        assert_eq!(
            unsafe { mc_convert(handle, eq.as_ptr(), eq.len(), flags) },
            Status::Ok as i32
        );
        assert!(read_payload_utf8().contains("(1)"));

        assert_eq!(mc_converter_free(handle), Status::Ok as i32);
        assert_eq!(
            mc_reset_global_state(handle),
            Status::InvalidHandle as i32
        );
    }

    #[test]
    fn invalid_config_and_macro_errors() {
        let bad_json = b"{not json}";
        let st = unsafe { mc_converter_new(bad_json.as_ptr(), bad_json.len()) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(read_payload_utf8().contains("invalid config"));

        let unknown_field = br#"{"unknownOption":true}"#;
        let st = unsafe { mc_converter_new(unknown_field.as_ptr(), unknown_field.len()) };
        assert_eq!(st, Status::InvalidArgument as i32);

        let bad_macro = br#"{"macros":[{"name":"bad","definition":"\\nosuchcmd"}]}"#;
        let st = unsafe { mc_converter_new(bad_macro.as_ptr(), bad_macro.len()) };
        assert_eq!(st, Status::MacroError as i32);
        let payload = read_payload_utf8();
        assert!(payload.contains("\"name\":\"bad\""), "{payload}");
        assert!(payload.contains("\"index\":0"), "{payload}");
    }

    #[test]
    fn alloc_and_free_handle_edge_cases() {
        assert!(mc_alloc(0).is_null());
        unsafe {
            mc_free(std::ptr::null_mut(), 0);
            mc_free(std::ptr::null_mut(), 16);
        }

        let ptr = mc_alloc(64);
        assert!(!ptr.is_null());
        unsafe {
            std::ptr::write_bytes(ptr, 0xAB, 64);
            mc_free(ptr, 64);
        }
    }
}
