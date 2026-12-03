//! A thin, C-ABI shim over [`math_core`] meant to be compiled to `wasm32-wasip1` and hosted from
//! .NET (via Wasmtime). It is deliberately tiny: everything interesting happens in `math-core`.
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
//! | `mc_converter_new(ptr, len) -> status`   | JSON [`ConfigDto`] in; handle in `Out::aux`       |
//! | `mc_converter_free(handle) -> status`    | drop a converter                                  |
//! | `mc_convert(h, ptr, len, flags) -> st`   | LaTeX in; MathML (or error JSON) in `Out`         |
//! | `mc_convert_all(h, ptr, len) -> status`  | JSON array in, JSON array out (see [`convert_all`])|
//! | `mc_reset_global_state(h) -> status`     | reset equation counter, labels and `\newcommand`s |
//!
//! Every fallible call returns a [`Status`] and leaves its payload in an internal buffer that
//! `Out { ptr, len }` points at. That buffer stays valid until the next call into the module, so
//! the host must copy it out before calling again.
//!
//! Error payloads are JSON (see [`latex_error_json`]); spans are reported in **UTF-16 code
//! units**, because that is what the .NET host indexes strings with.
//!
//! Panics abort (`panic = "abort"`), which surfaces in the host as a wasm trap. The default panic
//! hook writes the message to WASI stderr, which the host captures for its exception message.
//! After a trap the instance must be thrown away: the abort skipped all destructors, so internal
//! state such as `RefCell` borrow flags may be left inconsistent.

use std::alloc::{Layout, alloc, dealloc};
use std::cell::RefCell;

use math_core::{
    CssClassNames, Indentation, LatexError, LatexToMathML, MathCoreConfig, MathDisplay,
    MaxExpansions, PrettyPrint, UnicodeSubstitution, Warnings,
};
use serde::{Deserialize, Serialize};

/// Bumped whenever the ABI described in the module docs changes incompatibly.
pub const ABI_VERSION: u32 = 1;

/// Version of the wrapped `math-core` crate (kept in sync with Cargo.toml by a unit test).
pub const MATH_CORE_VERSION: &str = "0.9.0";

/// Result codes of the exported functions.
#[repr(i32)]
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Status {
    /// Success; payload is the result (MathML for `mc_convert`, JSON for `mc_convert_all`).
    Ok = 0,
    /// The LaTeX input could not be converted; payload is the error JSON.
    LatexError = 1,
    /// A macro from the configuration could not be parsed; payload is the macro-error JSON.
    MacroError = 2,
    /// Malformed arguments (invalid UTF-8, invalid JSON, ...); payload is a UTF-8 message.
    InvalidArgument = 3,
    /// The converter handle does not exist; payload is a UTF-8 message.
    InvalidHandle = 4,
}

/// Result descriptor the host reads after each call. `#[repr(C)]`, three little-endian `u32`s.
#[repr(C)]
#[derive(Debug, Default, Clone, Copy)]
pub struct Out {
    pub ptr: u32,
    pub len: u32,
    /// Extra integer result: the new handle for `mc_converter_new`, warning bits for `mc_convert`.
    pub aux: u32,
}

/// Bit set in `mc_convert`'s `flags` to request block (display) mode.
pub const FLAG_BLOCK: u32 = 1;
/// Bit set in `mc_convert`'s `flags` to use the converter's persistent global state.
pub const FLAG_GLOBAL_STATE: u32 = 2;

/// Warning bits, as reported in `Out::aux` and in `convert_all` results.
pub const WARN_UNDEFINED_REFERENCES: u32 = 1;
pub const WARN_UNKNOWN_COMMANDS: u32 = 2;

// ---------------------------------------------------------------------------------------------
// Configuration DTO: our own, stable contract with the host (independent of math-core's serde).
// ---------------------------------------------------------------------------------------------

#[derive(Debug, Default, Deserialize, Clone, Copy, PartialEq, Eq)]
#[serde(rename_all = "camelCase")]
pub enum PrettyPrintDto {
    #[default]
    Never,
    Always,
    Auto,
}

#[derive(Debug, Default, Deserialize, Clone, Copy, PartialEq, Eq)]
#[serde(rename_all = "camelCase")]
pub enum UnicodeSubstitutionDto {
    Never,
    #[default]
    Conventional,
}

/// Converter configuration as sent by the host. Every field is optional and defaults to
/// math-core's own default.
#[derive(Debug, Deserialize)]
#[serde(rename_all = "camelCase", default, deny_unknown_fields)]
pub struct ConfigDto {
    pub pretty_print: PrettyPrintDto,
    pub xml_namespace: bool,
    pub ignore_unknown_commands: bool,
    pub annotation: bool,
    pub allow_unreliable_rendering: bool,
    pub global_group: bool,
    pub unicode_substitution: UnicodeSubstitutionDto,
    pub unknown_command_css_class: Option<String>,
    /// Indent with a tab character instead of spaces when pretty-printing.
    pub indent_with_tabs: bool,
    /// Number of spaces per indentation level (ignored with `indent_with_tabs`).
    pub indent_spaces: u32,
    pub max_expansions: Option<u32>,
    pub id_prefix: String,
    /// Custom macros as `[name, definition]` pairs, e.g. `["RR", "\\mathbb{R}"]`.
    pub macros: Vec<(String, String)>,
}

impl Default for ConfigDto {
    fn default() -> Self {
        Self {
            pretty_print: PrettyPrintDto::default(),
            xml_namespace: false,
            ignore_unknown_commands: false,
            annotation: false,
            allow_unreliable_rendering: false,
            global_group: false,
            unicode_substitution: UnicodeSubstitutionDto::default(),
            unknown_command_css_class: None,
            indent_with_tabs: false,
            indent_spaces: 4,
            max_expansions: None,
            id_prefix: String::new(),
            macros: Vec::new(),
        }
    }
}

impl ConfigDto {
    fn into_parts(self) -> (MathCoreConfig, Vec<(String, String)>) {
        let mut css_classes = CssClassNames::default();
        if let Some(class) = self.unknown_command_css_class {
            css_classes.unknown_command = class.into();
        }
        let config = MathCoreConfig {
            pretty_print: match self.pretty_print {
                PrettyPrintDto::Never => PrettyPrint::Never,
                PrettyPrintDto::Always => PrettyPrint::Always,
                PrettyPrintDto::Auto => PrettyPrint::Auto,
            },
            xml_namespace: self.xml_namespace,
            ignore_unknown_commands: self.ignore_unknown_commands,
            annotation: self.annotation,
            allow_unreliable_rendering: self.allow_unreliable_rendering,
            global_group: self.global_group,
            unicode_substitution: match self.unicode_substitution {
                UnicodeSubstitutionDto::Never => UnicodeSubstitution::Never,
                UnicodeSubstitutionDto::Conventional => UnicodeSubstitution::Conventional,
            },
            css_classes,
            indentation: if self.indent_with_tabs {
                Indentation::Tab
            } else {
                Indentation::Spaces(self.indent_spaces as usize)
            },
            max_expansions: self
                .max_expansions
                .map(MaxExpansions)
                .unwrap_or_default(),
            id_prefix: self.id_prefix,
            ..Default::default()
        };
        (config, self.macros)
    }
}

// ---------------------------------------------------------------------------------------------
// Error payloads.
// ---------------------------------------------------------------------------------------------

/// JSON shape of a LaTeX error. `start`/`end` are UTF-16 code-unit offsets into the input.
#[derive(Debug, Serialize)]
pub struct LatexErrorJson {
    pub message: String,
    pub label: &'static str,
    pub start: usize,
    pub end: usize,
    pub html: String,
}

#[derive(Debug, Serialize)]
pub struct MacroErrorJson {
    pub index: usize,
    pub name: String,
    pub definition: String,
    pub error: LatexErrorJson,
}

/// Converts a byte offset in `s` into a UTF-16 code-unit offset, clamping it to a char boundary.
pub fn utf16_offset(s: &str, byte_offset: usize) -> usize {
    let b = s.floor_char_boundary(byte_offset.min(s.len()));
    s[..b].encode_utf16().count()
}

pub fn latex_error_json(err: &LatexError, input: &str, display: MathDisplay) -> LatexErrorJson {
    LatexErrorJson {
        message: err.error_message(),
        label: err.label(),
        start: utf16_offset(input, err.0.start),
        end: utf16_offset(input, err.0.end),
        html: err.to_html(input, display, None),
    }
}

fn warning_bits(w: &Warnings) -> u32 {
    let mut bits = 0;
    if w.has_undefined_references() {
        bits |= WARN_UNDEFINED_REFERENCES;
    }
    if w.has_unknown_commands() {
        bits |= WARN_UNKNOWN_COMMANDS;
    }
    bits
}

fn to_json<T: Serialize>(value: &T) -> Vec<u8> {
    // Serializing our own plain structs into a Vec cannot fail.
    serde_json::to_vec(value).expect("serializing to a Vec never fails")
}

// ---------------------------------------------------------------------------------------------
// Pure logic (no FFI), so it can be unit-tested natively.
// ---------------------------------------------------------------------------------------------

/// Outcome of one operation: status, payload bytes and the auxiliary integer.
pub type Reply = (Status, Vec<u8>, u32);

fn invalid(msg: impl Into<String>) -> Reply {
    (Status::InvalidArgument, msg.into().into_bytes(), 0)
}

/// Builds a converter from a JSON [`ConfigDto`].
pub fn new_converter(config_json: &[u8]) -> Result<LatexToMathML, Reply> {
    let dto: ConfigDto = if config_json.is_empty() {
        ConfigDto::default()
    } else {
        serde_json::from_slice(config_json).map_err(|e| invalid(format!("invalid config: {e}")))?
    };
    let (config, macros) = dto.into_parts();
    let names: Vec<String> = macros.iter().map(|(n, _)| n.clone()).collect();
    LatexToMathML::new(config, macros).map_err(|(err, index, definition)| {
        let error = latex_error_json(&err, &definition, MathDisplay::Inline);
        let json = MacroErrorJson {
            index,
            name: names.get(index).cloned().unwrap_or_default(),
            definition,
            error,
        };
        (Status::MacroError, to_json(&json), 0)
    })
}

/// Converts a single snippet. `flags` is a combination of [`FLAG_BLOCK`] and
/// [`FLAG_GLOBAL_STATE`].
pub fn convert(conv: &mut LatexToMathML, latex: &[u8], flags: u32) -> Reply {
    let Ok(latex) = std::str::from_utf8(latex) else {
        return invalid("input is not valid UTF-8");
    };
    let display = if flags & FLAG_BLOCK != 0 {
        MathDisplay::Block
    } else {
        MathDisplay::Inline
    };
    let result = if flags & FLAG_GLOBAL_STATE != 0 {
        conv.convert_with_global_state(latex, display)
    } else {
        conv.convert_with_local_state(latex, display)
    };
    match result {
        Ok(r) => (Status::Ok, r.mathml.into_bytes(), warning_bits(&r.warnings)),
        Err(e) => (
            Status::LatexError,
            to_json(&latex_error_json(&e, latex, display)),
            0,
        ),
    }
}

#[derive(Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct SnippetDto {
    pub latex: String,
    #[serde(default)]
    pub block: bool,
}

#[derive(Debug, Serialize)]
#[serde(untagged)]
pub enum SnippetResultJson {
    Ok { mathml: String, warnings: u32 },
    Err { error: LatexErrorJson },
}

/// Converts many snippets at once, resolving forward `\ref`s between them.
///
/// Input: `[{"latex": "...", "block": true}, ...]`.
/// Output: `[{"mathml": "...", "warnings": 0} | {"error": {...}}, ...]`, in input order.
pub fn convert_all(conv: &LatexToMathML, snippets_json: &[u8]) -> Reply {
    let snippets: Vec<SnippetDto> = match serde_json::from_slice(snippets_json) {
        Ok(s) => s,
        Err(e) => return invalid(format!("invalid snippet list: {e}")),
    };
    let input: Vec<(&str, MathDisplay)> = snippets
        .iter()
        .map(|s| {
            let display = if s.block {
                MathDisplay::Block
            } else {
                MathDisplay::Inline
            };
            (s.latex.as_str(), display)
        })
        .collect();
    let results: Vec<SnippetResultJson> = conv
        .convert_all(&input)
        .into_iter()
        .zip(&input)
        .map(|(r, (latex, display))| match r {
            Ok(r) => SnippetResultJson::Ok {
                warnings: warning_bits(&r.warnings),
                mathml: r.mathml,
            },
            Err(e) => SnippetResultJson::Err {
                error: latex_error_json(&e, latex, *display),
            },
        })
        .collect();
    (Status::Ok, to_json(&results), 0)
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

    fn conv(json: &str) -> LatexToMathML {
        new_converter(json.as_bytes()).expect("valid config")
    }

    fn ok(reply: Reply) -> String {
        assert_eq!(reply.0, Status::Ok, "{}", String::from_utf8_lossy(&reply.1));
        String::from_utf8(reply.1).unwrap()
    }

    #[test]
    fn version_constant_matches_manifest() {
        let manifest = include_str!("../Cargo.toml");
        assert!(manifest.contains(&format!("math-core = \"={MATH_CORE_VERSION}\"")));
    }

    #[test]
    fn converts_inline_and_block() {
        let mut c = conv("{}");
        assert_eq!(ok(convert(&mut c, b"x", 0)), "<math><mi>x</mi></math>");
        assert!(ok(convert(&mut c, b"x", FLAG_BLOCK)).starts_with("<math display=\"block\">"));
    }

    #[test]
    fn empty_config_is_default() {
        let mut c = new_converter(b"").unwrap();
        assert_eq!(ok(convert(&mut c, b"1", 0)), "<math><mn>1</mn></math>");
    }

    #[test]
    fn rejects_unknown_config_fields() {
        let err = new_converter(br#"{"prettyPrnt":"always"}"#).unwrap_err();
        assert_eq!(err.0, Status::InvalidArgument);
    }

    #[test]
    fn config_options_are_applied() {
        let mut c = conv(
            r#"{"xmlNamespace":true,"prettyPrint":"always","indentWithTabs":true,
                "macros":[["RR","\\mathbb{R}"]]}"#,
        );
        let out = ok(convert(&mut c, br"\RR", 0));
        assert!(out.starts_with("<math xmlns=\"http://www.w3.org/1998/Math/MathML\">\n\t"));
        assert!(out.contains('ℝ'), "{out}");
    }

    #[test]
    fn latex_error_spans_are_utf16() {
        let mut c = conv("{}");
        // "ż" is 2 bytes in UTF-8 but 1 UTF-16 code unit; "𝔸" is 4 bytes / 2 code units.
        let (st, payload, _) = convert(&mut c, "\\text{ż}𝔸 \\nosuchcmd".as_bytes(), 0);
        assert_eq!(st, Status::LatexError);
        let v: serde_json::Value = serde_json::from_slice(&payload).unwrap();
        let input_utf16: Vec<u16> = "\\text{ż}𝔸 \\nosuchcmd".encode_utf16().collect();
        let start = v["start"].as_u64().unwrap() as usize;
        let end = v["end"].as_u64().unwrap() as usize;
        assert_eq!(String::from_utf16(&input_utf16[start..end]).unwrap(), "\\nosuchcmd");
    }

    #[test]
    fn macro_errors_report_index_and_name() {
        let Err((st, payload, _)) =
            new_converter(br#"{"macros":[["ok","x"],["bad","\\nosuchcmd"]]}"#)
        else {
            panic!("expected a macro error")
        };
        assert_eq!(st, Status::MacroError);
        let v: serde_json::Value = serde_json::from_slice(&payload).unwrap();
        assert_eq!(v["index"], 1);
        assert_eq!(v["name"], "bad");
    }

    #[test]
    fn global_state_counts_equations() {
        let mut c = conv("{}");
        let a = ok(convert(&mut c, br"\begin{equation}a\end{equation}", FLAG_BLOCK | FLAG_GLOBAL_STATE));
        let b = ok(convert(&mut c, br"\begin{equation}b\end{equation}", FLAG_BLOCK | FLAG_GLOBAL_STATE));
        assert!(a.contains("(1)") && b.contains("(2)"), "{a}\n{b}");
        c.reset_global_state();
        let c2 = ok(convert(&mut c, br"\begin{equation}c\end{equation}", FLAG_BLOCK | FLAG_GLOBAL_STATE));
        assert!(c2.contains("(1)"), "{c2}");
    }

    #[test]
    fn convert_all_resolves_forward_refs() {
        let c = conv("{}");
        let json = ok(convert_all(
            &c,
            br#"[{"latex":"\\eqref{later}"},{"latex":"\\begin{equation}x\\label{later}\\end{equation}","block":true},{"latex":"\\frac{"}]"#,
        ));
        let v: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert!(v[0]["mathml"].as_str().unwrap_or_else(|| panic!("{json}")).contains("(1)"), "{json}");
        assert_eq!(v[0]["warnings"], 0);
        assert!(v[2]["error"]["message"].is_string());
    }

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
