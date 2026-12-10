// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

//! Native (C ABI) face of [`math_core_shim`], loaded by `ScuroGuardiano.Ports.MathCore.Native`
//! through P/Invoke. Only the ABI lives here.
//!
//! # ABI
//!
//! The ABI is shaped so the .NET side can leave all marshalling to the runtime:
//!
//! * LaTeX comes in as **UTF-16** (`*const u16` + length in code units): .NET pins the `string` and
//!   passes its characters directly without a managed copy, and this library transcodes them to
//!   UTF-8 (`String::from_utf16_lossy`). An explicit length (rather than NUL termination) keeps a
//!   NUL inside the input, which math-core then rejects as usual.
//! * JSON (configuration, batches) comes in as UTF-8 bytes + length (a pinned `ReadOnlySpan<byte>`).
//! * Results go out as **NUL-terminated UTF-8** strings allocated here (`*mut *mut c_char`), which
//!   the host turns into a `string` and releases with [`mcn_string_free`]. They never contain an
//!   interior NUL: math-core rejects NUL in input, and JSON escapes it.
//!
//! | export                                                        | meaning                                       |
//! |---------------------------------------------------------------|-----------------------------------------------|
//! | `mcn_abi_version() -> u32`                                    | [`ABI_VERSION`], checked by the host          |
//! | `mcn_converter_new(cfg, len, max_stack, *handle, *message)`   | JSON `ConfigDto` in; new handle out           |
//! | `mcn_converter_free(handle)`                                  | drop a converter                              |
//! | `mcn_convert(handle, latex, len, flags, *result, *warnings)`  | UTF-16 LaTeX in; MathML (or error JSON) out   |
//! | `mcn_convert_all(handle, json, len, *result)`                 | JSON array in, JSON array out                 |
//! | `mcn_reset_global_state(handle, *message)`                    | reset equation counter, labels, macros        |
//! | `mcn_string_free(string)`                                     | release a string returned by this library     |
//!
//! Every function that can fail returns a `Status` (`i32`). Its payload (result, error JSON or
//! message) is written to the `*mut *mut c_char` out-parameter, or null when there is none.
//!
//! # Safety net
//!
//! * **Panics** never cross the FFI boundary (that would abort the whole process). Each export runs
//!   under [`std::panic::catch_unwind`] (including payload string conversion and panic-message
//!   extraction) and reports a panic as `Status::Panic` with the message.
//! * **Threads**: a converter is `Sync`. Conversions with local state and batches only read it and
//!   run in parallel; global-state operations take an exclusive lock. If a panic interrupts a
//!   global-state operation, the next one resets the global state, because it may be inconsistent.
//! * **Stack**: math-core parses recursively and uses about 1.5–2.7 KiB of stack per nesting level.
//!   A native stack overflow cannot be caught and kills the process, so the conversion runs on a
//!   separately allocated stack (via `stacker`) whenever the calling thread may not have enough
//!   left for the input at hand; see [`stack_needed`]. This mitigates deep nesting and macro
//!   expansion up to `max_stack`, but cannot eliminate stack overflow for arbitrarily crafted
//!   untrusted input (use the Wasm engine for untrusted input).

use std::cell::RefCell;
use std::ffi::{CString, c_char};
use std::panic::{self, AssertUnwindSafe};
use std::ptr;
use std::sync::{Once, PoisonError, RwLock, RwLockReadGuard, RwLockWriteGuard};

use math_core::LatexToMathML;
use math_core_shim::{
    FLAG_GLOBAL_STATE, Reply, SnippetDto, Status, build_converter, convert_global, convert_local,
    convert_parsed_snippets, default_max_expansions, invalid, may_define_macros, parse_config,
    parse_snippets,
};

/// Bumped whenever the ABI described in the module docs changes incompatibly.
pub const ABI_VERSION: u32 = 2;

struct LockedConverter {
    converter: LatexToMathML,
    /// Maximum byte length of any global-state input that may have defined a macro since creation
    /// or the last reset/poison recovery. Reset to 0 whenever `converter.reset_global_state()`
    /// runs, and protected by the same `RwLock` as `converter`.
    global_max_macro_len: usize,
}

/// A converter shared between threads. Handles given to the host are `Box<Converter>` pointers.
pub struct Converter {
    inner: RwLock<LockedConverter>,
    max_stack: usize,
    max_expansions: usize,
    /// Maximum byte length across all macro definitions configured in `MathCoreOptions.Macros`.
    config_max_macro_len: usize,
}

impl Converter {
    /// Shared access for local-state conversions. Poisoning is ignored: a local conversion never
    /// touches the global state that an interrupted writer may have left inconsistent.
    fn read(&self) -> RwLockReadGuard<'_, LockedConverter> {
        self.inner.read().unwrap_or_else(PoisonError::into_inner)
    }

    /// Exclusive access for global-state operations. If a previous one panicked, its global state
    /// may be half-updated, so it (and its tracked macro size) is reset before use.
    fn write(&self) -> RwLockWriteGuard<'_, LockedConverter> {
        match self.inner.write() {
            Ok(guard) => guard,
            Err(poisoned) => {
                let mut guard = poisoned.into_inner();
                guard.converter.reset_global_state();
                guard.global_max_macro_len = 0;
                self.inner.clear_poison();
                guard
            }
        }
    }
}

// ---------------------------------------------------------------------------------------------
// Stack.
// ---------------------------------------------------------------------------------------------

/// Stack reserved for a call regardless of input size.
pub const STACK_BASE: usize = 256 * 1024;
/// Stack reserved per byte of input. Measured worst case in release builds is ~760 B per byte
/// (nested `{}`: two bytes and ~1.5 KiB per level), which leaves a safety factor of ~2.7.
/// Unoptimized builds use ~18 times more stack per level.
pub const STACK_PER_INPUT_BYTE: usize = if cfg!(debug_assertions) {
    32 * 1024
} else {
    2 * 1024
};
/// Default upper bound for the stack of one call (virtual memory; pages are committed on use).
pub const DEFAULT_MAX_STACK: usize = 256 * 1024 * 1024;
/// Maximum allowed `max_stack` parameter (1 GiB). Matches `NativeLimits.MaxAllowedStackBytes`.
pub const MAX_STACK_LIMIT: usize = 1024 * 1024 * 1024;

/// Stack for `units` bytes of (possibly amplified) input, capped at `max_stack`.
pub fn stack_needed(units: usize, max_stack: usize) -> usize {
    STACK_BASE
        .saturating_add(units.saturating_mul(STACK_PER_INPUT_BYTE))
        .min(max_stack)
}

impl Converter {
    /// Estimates the stack a single snippet needs.
    ///
    /// Nesting depth is bounded by the input length, except when macros can be expanded: each of
    /// up to `max_expansions` expansions can insert a body up to `max(input.len(), macro_len)`
    /// bytes, where `macro_len` covers both configured macros (`MathCoreOptions.Macros`) and any
    /// macros persisted in `GlobalState` (via `\gdef`, `\global\def`, or `\newcommand` in
    /// `globalGroup` mode). An input without `\` cannot define or invoke any macro.
    ///
    /// Limitation: native stack overflow is uncatchable in-process. Inputs specifically crafted
    /// to exceed `max_stack` (for example, macros with very deep nesting per expansion or
    /// exponential argument duplication) can still overflow the stack; untrusted input should use
    /// the Wasm engine.
    fn stack_for_input(&self, input: &[u8], defines_macros: bool, prior_macro_len: usize) -> usize {
        let macro_len = self.config_max_macro_len.max(prior_macro_len);
        let amplified = defines_macros || (macro_len > 0 && input.contains(&b'\\'));
        let units = if amplified {
            input
                .len()
                .max(macro_len)
                .saturating_mul(self.max_expansions.saturating_add(1))
        } else {
            input.len()
        };
        stack_needed(units, self.max_stack)
    }

    fn stack_for_local(&self, input: &[u8]) -> usize {
        self.stack_for_input(input, may_define_macros(input), 0)
    }

    /// Estimates the stack needed for a decoded batch of snippets. Because `math_core::convert_all`
    /// shares a temporary `GlobalState` across snippets in order, macros defined in an earlier
    /// snippet can be triggered by a shorter later snippet.
    fn stack_for_batch(&self, snippets: &[SnippetDto]) -> usize {
        let mut batch_max_macro_len = 0usize;
        let mut max_need = stack_needed(0, self.max_stack);
        for snippet in snippets {
            let bytes = snippet.latex.as_bytes();
            let defines = may_define_macros(bytes);
            let need = self.stack_for_input(bytes, defines, batch_max_macro_len);
            max_need = max_need.max(need);
            if defines
                || ((batch_max_macro_len > 0 || self.config_max_macro_len > 0)
                    && bytes.contains(&b'\\'))
            {
                batch_max_macro_len = batch_max_macro_len.max(bytes.len());
            }
        }
        max_need
    }
}

/// Runs `f` with at least `need` bytes of stack: inline if the current thread has that much left,
/// otherwise on a freshly allocated stack. `need == 0` (i.e. `max_stack == 0`) disables this.
fn on_large_stack<R>(need: usize, f: impl FnOnce() -> R) -> R {
    if need == 0 {
        return f();
    }
    stacker::maybe_grow(need, need, f)
}

// ---------------------------------------------------------------------------------------------
// Panics.
// ---------------------------------------------------------------------------------------------

thread_local! {
    static LAST_PANIC: RefCell<Option<String>> = const { RefCell::new(None) };
}

static PANIC_HOOK: Once = Once::new();

fn clear_last_panic() {
    let _ = LAST_PANIC.try_with(|p| {
        if let Ok(mut slot) = p.try_borrow_mut() {
            *slot = None;
        }
    });
}

fn take_last_panic() -> Option<String> {
    LAST_PANIC
        .try_with(|p| p.try_borrow_mut().ok().and_then(|mut slot| slot.take()))
        .ok()
        .flatten()
}

/// Replaces the default panic hook (which would print to the host process's stderr) with one that
/// records message and location for the `Status::Panic` payload. The hook belongs to this
/// library's copy of `std`, so it does not affect other Rust code in the process.
fn install_panic_hook() {
    PANIC_HOOK.call_once(|| {
        panic::set_hook(Box::new(|info| {
            let message = info.payload_as_str().unwrap_or("Box<dyn Any>");
            let text = match info.location() {
                Some(l) => format!("{message} (at {}:{}:{})", l.file(), l.line(), l.column()),
                None => message.to_owned(),
            };
            let _ = LAST_PANIC.try_with(|p| {
                if let Ok(mut slot) = p.try_borrow_mut() {
                    *slot = Some(text);
                }
            });
        }));
    });
}

/// Turns a payload into a C string for the host; null for an empty payload. Interior NULs (which
/// the payloads never contain, see the module docs) would be replaced by U+FFFD.
fn into_c_string(payload: Vec<u8>) -> *mut c_char {
    if payload.is_empty() {
        return ptr::null_mut();
    }
    let string = CString::new(payload).unwrap_or_else(|e| {
        let cleaned = String::from_utf8_lossy(&e.into_vec()).replace('\0', "\u{FFFD}");
        CString::new(cleaned).expect("NULs were replaced")
    });
    string.into_raw()
}

/// Runs `f`, converts a panic into a [`Status::Panic`] reply, and hands the payload and the
/// auxiliary value to the caller. Never unwinds across the FFI boundary.
fn guarded(out: *mut *mut c_char, aux: *mut u32, f: impl FnOnce() -> Reply) -> i32 {
    install_panic_hook();
    clear_last_panic();

    let outcome = panic::catch_unwind(AssertUnwindSafe(|| {
        let (status, payload, aux_value) = f();
        let c_ptr = if out.is_null() {
            ptr::null_mut()
        } else {
            into_c_string(payload)
        };
        (status, c_ptr, aux_value)
    }));

    let (status, c_ptr, aux_value) = match outcome {
        Ok(res) => res,
        Err(payload) => {
            // Move `payload` into `catch_unwind` so both message extraction and dropping
            // `Box<dyn Any + Send>` are guarded against unwinding across `extern "C"`.
            let c_ptr = match panic::catch_unwind(AssertUnwindSafe(move || {
                let message = if out.is_null() {
                    None
                } else {
                    Some(
                        take_last_panic()
                            .or_else(|| payload.downcast_ref::<&str>().map(|s| (*s).to_owned()))
                            .or_else(|| payload.downcast_ref::<String>().cloned())
                            .unwrap_or_else(|| "unknown panic".to_owned()),
                    )
                };
                drop(payload);
                message.map_or(ptr::null_mut(), |m| into_c_string(m.into_bytes()))
            })) {
                Ok(ptr) => ptr,
                Err(err) => {
                    // Never drop an arbitrary panic payload outside `catch_unwind`.
                    std::mem::forget(err);
                    ptr::null_mut()
                }
            };
            clear_last_panic();
            (Status::Panic, c_ptr, 0)
        }
    };

    // SAFETY: the host passes valid, writable pointers or null.
    unsafe {
        if !out.is_null() {
            *out = c_ptr;
        }
        if !aux.is_null() {
            *aux = aux_value;
        }
    }
    status as i32
}

fn bad_handle() -> Reply {
    (Status::InvalidHandle, b"null converter handle".to_vec(), 0)
}

/// Converts a raw `(ptr, len)` pair into a Rust slice, rejecting `(null, len > 0)`, misaligned
/// pointers, and lengths exceeding `isize::MAX` bytes with [`Status::InvalidArgument`].
///
/// # Safety
/// If `len > 0` and `ptr` is non-null, `ptr..ptr+len` must be readable.
unsafe fn slice<'a, T>(ptr: *const T, len: usize) -> Result<&'a [T], Reply> {
    if len == 0 {
        return Ok(&[]);
    }
    if ptr.is_null() {
        return Err(invalid("null pointer with non-zero length"));
    }
    if !ptr.is_aligned() {
        return Err(invalid("misaligned pointer"));
    }
    let size = std::mem::size_of::<T>();
    if size > 0 && len > (isize::MAX as usize) / size {
        return Err(invalid("length exceeds maximum slice size"));
    }
    // SAFETY: `ptr` is non-null and aligned, `len * size_of::<T>() <= isize::MAX`,
    // and readability of `ptr..ptr+len` is guaranteed by the caller.
    Ok(unsafe { std::slice::from_raw_parts(ptr, len) })
}

// ---------------------------------------------------------------------------------------------
// Exports.
// ---------------------------------------------------------------------------------------------

#[unsafe(no_mangle)]
pub extern "C" fn mcn_abi_version() -> u32 {
    ABI_VERSION
}

/// Creates a converter from a JSON `ConfigDto`. `max_stack` bounds the stack of one call
/// (0 = run on the caller's stack only; capped at [`MAX_STACK_LIMIT`]). On failure, `message`
/// receives the error.
///
/// # Safety
/// `cfg..cfg+len` must be readable; `out_handle` and `message` must be writable or null.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mcn_converter_new(
    cfg: *const u8,
    len: usize,
    max_stack: usize,
    out_handle: *mut *mut Converter,
    message: *mut *mut c_char,
) -> i32 {
    if out_handle.is_null() {
        return guarded(message, ptr::null_mut(), || invalid("out_handle is null"));
    }
    // SAFETY: checked above.
    unsafe { *out_handle = ptr::null_mut() };
    guarded(message, ptr::null_mut(), || {
        if max_stack > MAX_STACK_LIMIT {
            return invalid(format!("max_stack must be at most {MAX_STACK_LIMIT}"));
        }
        // SAFETY: guaranteed by the caller.
        let json = match unsafe { slice(cfg, len) } {
            Ok(s) => s,
            Err(reply) => return reply,
        };
        let dto = match parse_config(json) {
            Ok(dto) => dto,
            Err(reply) => return reply,
        };
        let max_expansions = dto.max_expansions.unwrap_or_else(default_max_expansions) as usize;
        let config_max_macro_len = dto
            .macros
            .iter()
            .map(|m| m.definition.len())
            .max()
            .unwrap_or(0);
        // Configuration macros are only lexed here, which is not deeply recursive.
        match build_converter(dto) {
            Ok(converter) => {
                let boxed = Box::new(Converter {
                    inner: RwLock::new(LockedConverter {
                        converter,
                        global_max_macro_len: 0,
                    }),
                    max_stack,
                    max_expansions,
                    config_max_macro_len,
                });
                // SAFETY: checked above.
                unsafe { *out_handle = Box::into_raw(boxed) };
                (Status::Ok, Vec::new(), 0)
            }
            Err(reply) => reply,
        }
    })
}

/// # Safety
/// `handle` must come from [`mcn_converter_new`] and not be used afterwards (null is ignored).
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mcn_converter_free(handle: *mut Converter) {
    if !handle.is_null() {
        // Dropping math-core's data structures does not panic; guard anyway.
        let _ = panic::catch_unwind(AssertUnwindSafe(|| {
            // SAFETY: guaranteed by the caller.
            drop(unsafe { Box::from_raw(handle) });
        }));
        clear_last_panic();
    }
}

/// Converts one snippet given as UTF-16 (`len` code units; lone surrogates become U+FFFD).
/// `flags`: `FLAG_BLOCK` and/or `FLAG_GLOBAL_STATE`. `result` receives the MathML or the error
/// JSON, `warnings` the warning bits.
///
/// # Safety
/// `handle` must be live; `latex..latex+len` readable; `result`/`warnings` writable or null.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mcn_convert(
    handle: *const Converter,
    latex: *const u16,
    len: usize,
    flags: u32,
    result: *mut *mut c_char,
    warnings: *mut u32,
) -> i32 {
    guarded(result, warnings, || {
        // SAFETY: guaranteed by the caller.
        let Some(conv) = (unsafe { handle.as_ref() }) else {
            return bad_handle();
        };
        // SAFETY: guaranteed by the caller.
        let code_units = match unsafe { slice(latex, len) } {
            Ok(s) => s,
            Err(reply) => return reply,
        };
        let input = String::from_utf16_lossy(code_units);
        let input = input.as_bytes();
        let global = flags & FLAG_GLOBAL_STATE != 0;
        if global {
            // Acquire the exclusive lock before growing the stack so waiting writers do not
            // reserve large virtual stacks while blocked.
            let mut guard = conv.write();
            let defines = may_define_macros(input);
            let need = conv.stack_for_input(input, defines, guard.global_max_macro_len);
            if defines
                || ((guard.global_max_macro_len > 0 || conv.config_max_macro_len > 0)
                    && input.contains(&b'\\'))
            {
                guard.global_max_macro_len = guard.global_max_macro_len.max(input.len());
            }
            on_large_stack(need, || convert_global(&mut guard.converter, input, flags))
        } else {
            let need = conv.stack_for_local(input);
            let guard = conv.read();
            on_large_stack(need, || convert_local(&guard.converter, input, flags))
        }
    })
}

/// Converts a batch (see `math_core_shim::convert_all`); `result` receives the JSON array.
///
/// # Safety
/// `handle` must be live; `json..json+len` readable; `result` writable or null.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mcn_convert_all(
    handle: *const Converter,
    json: *const u8,
    len: usize,
    result: *mut *mut c_char,
) -> i32 {
    guarded(result, ptr::null_mut(), || {
        // SAFETY: guaranteed by the caller.
        let Some(conv) = (unsafe { handle.as_ref() }) else {
            return bad_handle();
        };
        // SAFETY: guaranteed by the caller.
        let input = match unsafe { slice(json, len) } {
            Ok(s) => s,
            Err(reply) => return reply,
        };
        // Decode JSON first so escapes (e.g. \u0064 for 'd') cannot bypass macro detection and
        // benign batches do not inflate stack estimates from JSON framing.
        let snippets = match parse_snippets(input) {
            Ok(s) => s,
            Err(reply) => return reply,
        };
        let need = conv.stack_for_batch(&snippets);
        let guard = conv.read();
        on_large_stack(need, || convert_parsed_snippets(&guard.converter, &snippets))
    })
}

/// # Safety
/// `handle` must be live; `message` writable or null.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mcn_reset_global_state(
    handle: *const Converter,
    message: *mut *mut c_char,
) -> i32 {
    guarded(message, ptr::null_mut(), || {
        // SAFETY: guaranteed by the caller.
        let Some(conv) = (unsafe { handle.as_ref() }) else {
            return bad_handle();
        };
        let mut guard = conv.write();
        guard.converter.reset_global_state();
        guard.global_max_macro_len = 0;
        (Status::Ok, Vec::new(), 0)
    })
}

/// Releases a string returned by this library (null is ignored).
///
/// # Safety
/// `string` must be null or come from this library, and not be used afterwards.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mcn_string_free(string: *mut c_char) {
    if !string.is_null() {
        // SAFETY: guaranteed by the caller; the pointer comes from `CString::into_raw`.
        drop(unsafe { CString::from_raw(string) });
    }
}

/// Test hook: panics while holding the converter's shared (`global == 0`) or exclusive lock, so
/// the host can verify panic handling and recovery. Never called in normal use.
///
/// # Safety
/// `handle` must be live; `message` writable or null.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn mcn_test_panic(
    handle: *const Converter,
    global: u32,
    message: *mut *mut c_char,
) -> i32 {
    guarded(message, ptr::null_mut(), || {
        // SAFETY: guaranteed by the caller.
        let Some(conv) = (unsafe { handle.as_ref() }) else {
            return bad_handle();
        };
        if global != 0 {
            let _guard = conv.write();
            panic!("math_core_native test panic (exclusive lock)");
        } else {
            let _guard = conv.read();
            panic!("math_core_native test panic (shared lock)");
        }
    })
}
#[cfg(test)]
mod tests {
    use super::*;
    use math_core_shim::FLAG_BLOCK;
    use std::ffi::CStr;

    struct Handle(*mut Converter);

    // SAFETY: a converter is Sync and the handle outlives the threads in these tests.
    unsafe impl Send for Handle {}
    unsafe impl Sync for Handle {}

    /// Takes ownership of a string returned by the library (as the .NET marshaller does).
    fn take(string: *mut c_char) -> Option<String> {
        if string.is_null() {
            return None;
        }
        let text = unsafe { CStr::from_ptr(string) }
            .to_str()
            .unwrap()
            .to_owned();
        unsafe { mcn_string_free(string) };
        Some(text)
    }

    impl Handle {
        fn new(cfg: &str, max_stack: usize) -> Self {
            let mut h = ptr::null_mut();
            let mut message = ptr::null_mut();
            let st = unsafe {
                mcn_converter_new(cfg.as_ptr(), cfg.len(), max_stack, &mut h, &mut message)
            };
            assert_eq!(st, 0, "{:?}", take(message));
            assert!(message.is_null());
            Self(h)
        }

        fn convert(&self, latex: &str, flags: u32) -> (i32, String, u32) {
            let utf16: Vec<u16> = latex.encode_utf16().collect();
            let mut result = ptr::null_mut();
            let mut warnings = 0;
            let st = unsafe {
                mcn_convert(
                    self.0,
                    utf16.as_ptr(),
                    utf16.len(),
                    flags,
                    &mut result,
                    &mut warnings,
                )
            };
            (st, take(result).unwrap_or_default(), warnings)
        }

        fn convert_all(&self, json: &str) -> (i32, String) {
            let mut result = ptr::null_mut();
            let st = unsafe { mcn_convert_all(self.0, json.as_ptr(), json.len(), &mut result) };
            (st, take(result).unwrap_or_default())
        }

        fn reset_global_state(&self) -> i32 {
            let mut message = ptr::null_mut();
            let st = unsafe { mcn_reset_global_state(self.0, &mut message) };
            let _ = take(message);
            st
        }

        fn test_panic(&self, global: bool) -> (i32, String) {
            let mut message = ptr::null_mut();
            let st = unsafe { mcn_test_panic(self.0, global as u32, &mut message) };
            (st, take(message).unwrap_or_default())
        }
    }

    impl Drop for Handle {
        fn drop(&mut self) {
            unsafe { mcn_converter_free(self.0) };
        }
    }

    const EQ: &str = r"\begin{equation}x\end{equation}";

    #[test]
    fn roundtrip() {
        let h = Handle::new(r#"{"annotation":true}"#, DEFAULT_MAX_STACK);
        let (st, mathml, warnings) = h.convert("a^2", 0);
        assert_eq!((st, warnings), (0, 0));
        assert!(mathml.contains("application/x-tex"), "{mathml}");
        let (st, err, _) = h.convert(r"\frac{", 0);
        assert_eq!(st, Status::LatexError as i32);
        assert!(err.contains("\"start\":6"), "{err}");
    }

    #[test]
    fn utf16_input_with_surrogate_pairs_lone_surrogates_and_nul() {
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        // A surrogate pair (𝔸) arrives intact; spans are UTF-16 offsets.
        let (st, err, _) = h.convert("𝔸 \\nosuchcmd", 0);
        assert_eq!(st, Status::LatexError as i32);
        assert!(err.contains("\"start\":3"), "{err}");
        // A lone surrogate becomes U+FFFD, as in the Wasm engine.
        let lone = [u16::from(b'a'), 0xD800, u16::from(b'b')];
        let mut result = ptr::null_mut();
        let st = unsafe {
            mcn_convert(
                h.0,
                lone.as_ptr(),
                lone.len(),
                0,
                &mut result,
                ptr::null_mut(),
            )
        };
        assert_eq!(
            (st, take(result).unwrap()),
            (
                0,
                "<math><mi>a</mi><mi>\u{FFFD}</mi><mi>b</mi></math>".to_owned()
            )
        );
        // A NUL is part of the input (explicit length), so math-core rejects it like everywhere else.
        let (st, err, _) = h.convert("a\0b", 0);
        assert_eq!(st, Status::LatexError as i32);
        assert!(err.contains("\\u0000"), "{err}");
    }

    #[test]
    fn macro_error_from_constructor() {
        let cfg = r#"{"macros":[{"name":"bad","definition":"\\nosuchcmd"}]}"#;
        let mut h = ptr::null_mut();
        let mut message = ptr::null_mut();
        let st = unsafe { mcn_converter_new(cfg.as_ptr(), cfg.len(), 0, &mut h, &mut message) };
        assert_eq!(st, Status::MacroError as i32);
        assert!(h.is_null());
        assert!(take(message).unwrap().contains("\"name\":\"bad\""));
    }

    #[test]
    fn null_handle_is_reported_not_crashed() {
        let mut result = ptr::null_mut();
        let x = [u16::from(b'x')];
        let st =
            unsafe { mcn_convert(ptr::null(), x.as_ptr(), 1, 0, &mut result, ptr::null_mut()) };
        assert_eq!(st, Status::InvalidHandle as i32);
        assert!(take(result).is_some());
    }

    #[test]
    fn empty_payload_is_null_and_free_accepts_null() {
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        let mut message = ptr::null_mut();
        assert_eq!(unsafe { mcn_reset_global_state(h.0, &mut message) }, 0);
        assert!(message.is_null());
        unsafe { mcn_string_free(ptr::null_mut()) };
    }

    #[test]
    fn panic_is_caught_with_message_and_location() {
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        let (st, msg) = h.test_panic(false);
        assert_eq!(st, Status::Panic as i32);
        assert!(
            msg.contains("test panic (shared lock)") && msg.contains("lib.rs"),
            "{msg}"
        );
        assert_eq!(h.convert("x", 0).0, 0);
    }

    #[test]
    fn panic_under_exclusive_lock_resets_global_state() {
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        let conv = unsafe { &*h.0 };
        assert!(
            h.convert(EQ, FLAG_BLOCK | FLAG_GLOBAL_STATE)
                .1
                .contains("(1)")
        );
        assert_eq!(
            h.convert(r"\gdef\tmp{xxxxxxxxxx}", FLAG_GLOBAL_STATE).0,
            0
        );
        assert!(conv.read().global_max_macro_len > 0);
        assert_eq!(h.test_panic(true).0, Status::Panic as i32);
        // Poisoned lock is recovered and the possibly inconsistent global state (including tracked
        // macro size) is reset.
        assert!(
            h.convert(EQ, FLAG_BLOCK | FLAG_GLOBAL_STATE)
                .1
                .contains("(1)")
        );
        assert_eq!(conv.read().global_max_macro_len, 0);
        assert!(
            h.convert(EQ, FLAG_BLOCK | FLAG_GLOBAL_STATE)
                .1
                .contains("(2)")
        );
    }

    /// Nesting depth that needs far more than the 256 KiB test thread stack (unoptimized
    /// builds use ~18 times more stack per level, so they get a shallower input).
    const DEEP: usize = if cfg!(debug_assertions) {
        1_500
    } else {
        20_000
    };

    /// Runs `f` on a thread with only 256 KiB of stack.
    fn on_small_thread<R: Send>(f: impl FnOnce() -> R + Send) -> R {
        std::thread::scope(|s| {
            std::thread::Builder::new()
                .stack_size(256 * 1024)
                .spawn_scoped(s, f)
                .unwrap()
                .join()
                .unwrap()
        })
    }

    #[test]
    fn deep_nesting_runs_on_a_grown_stack() {
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        let latex = format!("{}x{}", "{".repeat(DEEP), "}".repeat(DEEP));
        let (st, mathml, _) = on_small_thread(|| h.convert(&latex, 0));
        assert_eq!(st, 0);
        assert!(mathml.ends_with("</math>"));
    }

    #[test]
    fn recursive_macro_is_stopped_by_max_expansions_without_overflow() {
        // Each expansion nests `braces` more levels: 1000 expansions × 40 = 40k levels (release)
        // from ~100 bytes of input. The amplified stack estimate has to cover that.
        let braces = if cfg!(debug_assertions) { 4 } else { 40 };
        let latex = format!(
            r"\newcommand{{\bomb}}{{{}\bomb{}}}\bomb",
            "{".repeat(braces),
            "}".repeat(braces)
        );
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        let (st, err, _) = on_small_thread(|| h.convert(&latex, 0));
        assert_eq!(st, Status::LatexError as i32, "{err}");
    }

    #[test]
    fn gdef_and_global_def_short_trigger_survive_even_with_global_group_false() {
        let braces = if cfg!(debug_assertions) { 4 } else { 40 };
        let open = "{".repeat(braces);
        let close = "}".repeat(braces);

        // 1. \gdef with default globalGroup=false followed by short 5-byte trigger.
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        let def = format!(r"\gdef\bomb{{{open}\bomb{close}}}");
        assert_eq!(h.convert(&def, FLAG_GLOBAL_STATE).0, 0);
        let (st, err, _) = on_small_thread(|| h.convert(r"\bomb", FLAG_GLOBAL_STATE));
        assert_eq!(st, Status::LatexError as i32, "{err}");

        // 2. \global\def with default globalGroup=false followed by short trigger.
        let h2 = Handle::new("{}", DEFAULT_MAX_STACK);
        let def2 = format!(r"\global\def\bomb{{{open}\bomb{close}}}");
        assert_eq!(h2.convert(&def2, FLAG_GLOBAL_STATE).0, 0);
        let (st, err, _) = on_small_thread(|| h2.convert(r"\bomb", FLAG_GLOBAL_STATE));
        assert_eq!(st, Status::LatexError as i32, "{err}");
    }

    #[test]
    fn global_group_newcommand_short_trigger_survives() {
        let braces = if cfg!(debug_assertions) { 4 } else { 40 };
        let h = Handle::new(r#"{"globalGroup":true}"#, DEFAULT_MAX_STACK);
        let def = format!(
            r"\newcommand{{\bomb}}{{{}\bomb{}}}",
            "{".repeat(braces),
            "}".repeat(braces)
        );
        assert_eq!(h.convert(&def, FLAG_GLOBAL_STATE).0, 0);
        let (st, err, _) = on_small_thread(|| h.convert(r"\bomb", FLAG_GLOBAL_STATE));
        assert_eq!(st, Status::LatexError as i32, "{err}");
    }

    #[test]
    fn configured_recursive_macro_short_trigger_survives() {
        let braces = if cfg!(debug_assertions) { 4 } else { 40 };
        let body = format!(r"{}\\bomb{}", "{".repeat(braces), "}".repeat(braces));
        let cfg = format!(r#"{{"macros":[{{"name":"bomb","definition":"{body}"}}]}}"#);
        let h = Handle::new(&cfg, DEFAULT_MAX_STACK);
        let (st, err, _) = on_small_thread(|| h.convert(r"\bomb", 0));
        assert_eq!(st, Status::LatexError as i32, "{err}");
    }

    #[test]
    fn convert_all_decodes_json_before_stack_estimation() {
        let braces = if cfg!(debug_assertions) { 4 } else { 40 };
        let open = "{".repeat(braces);
        let close = "}".repeat(braces);
        let h = Handle::new("{}", DEFAULT_MAX_STACK);

        // JSON Unicode escape \u0064 ('d') hides \def in raw JSON bytes; decoded first, it must
        // still trigger stack amplification and fail cleanly with LatexError instead of crashing.
        let escaped_json = format!(
            r#"[{{"latex":"\\\u0064ef\\bomb{{{open}\\bomb{close}}}\\bomb"}}]"#
        );
        let (st, out) = on_small_thread(|| h.convert_all(&escaped_json));
        assert_eq!(st, 0, "{out}");
        assert!(out.contains("\"error\""), "{out}");

        // Cross-snippet \gdef followed by short trigger inside one batch.
        let batch_json = format!(
            r#"[{{"latex":"\\gdef\\bomb{{{open}\\bomb{close}}}"}},{{"latex":"\\bomb"}}]"#
        );
        let (st, out) = on_small_thread(|| h.convert_all(&batch_json));
        assert_eq!(st, 0, "{out}");
        assert!(out.contains("\"error\""), "{out}");
    }

    #[test]
    fn stack_estimate_tracks_macros_and_resets_without_definecolor_false_positive() {
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        let conv = unsafe { &*h.0 };
        let plain = conv.stack_for_local(br"\frac{a}{b}");
        assert_eq!(plain, stack_needed(11, DEFAULT_MAX_STACK));
        // \definecolor must NOT amplify.
        assert_eq!(
            conv.stack_for_local(br"\definecolor{x}{rgb}{1,0,0}"),
            stack_needed(27, DEFAULT_MAX_STACK)
        );
        assert!(conv.stack_for_local(br"\def\a{b}\a") > plain * 50);

        // Before any global macro is defined, a global call with no macro does not amplify.
        assert_eq!(conv.stack_for_input(br"\frac{a}{b}", false, 0), plain);
        // After \gdef in global state, even a short trigger amplifies by the prior macro length.
        let long_def = format!(r"\gdef\a{{{}}}", "x".repeat(80));
        assert_eq!(h.convert(&long_def, FLAG_GLOBAL_STATE).0, 0);
        let tracked = conv.read().global_max_macro_len;
        assert_eq!(tracked, long_def.len());
        assert!(
            conv.stack_for_input(br"\a", false, tracked)
                >= stack_needed(80 * 1001, DEFAULT_MAX_STACK)
        );
        // Resetting global state clears the tracked macro length.
        assert_eq!(h.reset_global_state(), 0);
        assert_eq!(conv.read().global_max_macro_len, 0);

        // Configured macros amplify calls that contain a backslash, not plain text without one.
        let cfg_h = Handle::new(
            r#"{"macros":[{"name":"RR","definition":"\\mathbb{R}"}]}"#,
            DEFAULT_MAX_STACK,
        );
        let cfg_conv = unsafe { &*cfg_h.0 };
        assert_eq!(
            cfg_conv.stack_for_local(b"x+y"),
            stack_needed(3, DEFAULT_MAX_STACK)
        );
        assert!(cfg_conv.stack_for_local(br"\RR") > plain * 50);
    }

    #[test]
    fn null_pointer_with_nonzero_length_returns_invalid_argument() {
        let mut h = ptr::null_mut();
        let mut message = ptr::null_mut();
        let st = unsafe { mcn_converter_new(ptr::null(), 10, DEFAULT_MAX_STACK, &mut h, &mut message) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(h.is_null());
        assert!(take(message).unwrap().contains("null pointer"));

        // (null, 0) is still valid for empty config / empty LaTeX.
        let st = unsafe { mcn_converter_new(ptr::null(), 0, DEFAULT_MAX_STACK, &mut h, &mut message) };
        assert_eq!(st, 0, "{:?}", take(message));
        let h = Handle(h);

        let mut result = ptr::null_mut();
        let st = unsafe { mcn_convert(h.0, ptr::null(), 100, 0, &mut result, ptr::null_mut()) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(take(result).unwrap().contains("null pointer"));

        let st = unsafe { mcn_convert(h.0, ptr::null(), 0, 0, &mut result, ptr::null_mut()) };
        assert_eq!(st, 0);
        assert_eq!(take(result).unwrap(), "<math></math>");

        let st = unsafe { mcn_convert_all(h.0, ptr::null(), 10, &mut result) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(take(result).unwrap().contains("null pointer"));
    }

    #[test]
    fn oversized_length_and_misaligned_pointer_return_invalid_argument() {
        let mut h = ptr::null_mut();
        let mut message = ptr::null_mut();
        let cfg = b"{}";
        let st = unsafe {
            mcn_converter_new(
                cfg.as_ptr(),
                usize::MAX,
                DEFAULT_MAX_STACK,
                &mut h,
                &mut message,
            )
        };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(h.is_null());
        assert!(take(message).unwrap().contains("maximum slice size"));

        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        let mut result = ptr::null_mut();
        let valid_u16 = [u16::from(b'x')];

        // Oversized UTF-16 length (exceeds isize::MAX bytes).
        for bad_len in [usize::MAX, (isize::MAX as usize / 2) + 1] {
            let st = unsafe {
                mcn_convert(
                    h.0,
                    valid_u16.as_ptr(),
                    bad_len,
                    0,
                    &mut result,
                    ptr::null_mut(),
                )
            };
            assert_eq!(st, Status::InvalidArgument as i32);
            assert!(take(result).unwrap().contains("maximum slice size"));
        }

        // Oversized JSON batch length.
        let st = unsafe { mcn_convert_all(h.0, cfg.as_ptr(), usize::MAX, &mut result) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(take(result).unwrap().contains("maximum slice size"));

        // Misaligned *const u16 pointer (offset by 1 byte from a 2-byte aligned buffer).
        let aligned = [0u16; 2];
        let unaligned = unsafe { aligned.as_ptr().cast::<u8>().add(1).cast::<u16>() };
        assert!(!unaligned.is_aligned());
        let st = unsafe { mcn_convert(h.0, unaligned, 1, 0, &mut result, ptr::null_mut()) };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(take(result).unwrap().contains("misaligned"));
    }

    #[test]
    fn excessive_max_stack_is_rejected() {
        let mut h = ptr::null_mut();
        let mut message = ptr::null_mut();
        let st = unsafe {
            mcn_converter_new(
                ptr::null(),
                0,
                MAX_STACK_LIMIT + 1,
                &mut h,
                &mut message,
            )
        };
        assert_eq!(st, Status::InvalidArgument as i32);
        assert!(h.is_null());
        assert!(take(message).unwrap().contains("max_stack"));
    }

    #[test]
    fn stack_estimate_is_capped() {
        assert_eq!(stack_needed(0, DEFAULT_MAX_STACK), STACK_BASE);
        assert_eq!(
            stack_needed(usize::MAX, DEFAULT_MAX_STACK),
            DEFAULT_MAX_STACK
        );
    }

    #[test]
    fn parallel_local_conversions_share_one_converter() {
        let h = Handle::new("{}", DEFAULT_MAX_STACK);
        std::thread::scope(|s| {
            for t in 0..8 {
                let h = &h;
                s.spawn(move || {
                    for i in 0..200 {
                        let n = t * 1000 + i;
                        let (st, m, _) = h.convert(&format!("{n}"), 0);
                        assert_eq!((st, m), (0, format!("<math><mn>{n}</mn></math>")));
                    }
                });
            }
        });
    }
}
