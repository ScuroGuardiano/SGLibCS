//! Host-independent glue between [`math_core`] and the .NET wrappers.
//!
//! This crate holds everything both FFI layers share: the JSON configuration contract
//! ([`ConfigDto`]), the JSON shapes of errors and batch results, the conversion of error spans to
//! UTF-16 offsets, and the status codes. It contains no FFI and no global state.
//!
//! * `math_core_wasi` (crate `wasi/`) exposes it to a Wasmtime host through wasm32 linear memory.
//! * `math_core_native` (crate `native/`) exposes it through a C ABI for P/Invoke.

use math_core::{
    CssClassNames, Indentation, LatexError, LatexToMathML, MathCoreConfig, MathDisplay,
    MaxExpansions, PrettyPrint, UnicodeSubstitution, Warnings,
};
use serde::{Deserialize, Serialize};

/// Version of the wrapped `math-core` crate (kept in sync with Cargo.toml by a unit test).
pub const MATH_CORE_VERSION: &str = "0.9.0";

/// Result codes of the exported functions of both FFI layers.
#[repr(i32)]
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Status {
    /// Success; payload is the result (MathML for a conversion, JSON for a batch).
    Ok = 0,
    /// The LaTeX input could not be converted; payload is the error JSON.
    LatexError = 1,
    /// A macro from the configuration could not be parsed; payload is the macro-error JSON.
    MacroError = 2,
    /// Malformed arguments (invalid UTF-8, invalid JSON, ...); payload is a UTF-8 message.
    InvalidArgument = 3,
    /// The converter handle does not exist; payload is a UTF-8 message.
    InvalidHandle = 4,
    /// The call panicked and the panic was caught (native layer only); payload is the message.
    Panic = 5,
}

/// Bit set in a conversion's `flags` to request block (display) mode.
pub const FLAG_BLOCK: u32 = 1;
/// Bit set in a conversion's `flags` to use the converter's persistent global state.
pub const FLAG_GLOBAL_STATE: u32 = 2;

/// Warning bits, as reported by conversions and in `convert_all` results.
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
    /// Custom macros, e.g. `{"name": "RR", "definition": "\\mathbb{R}"}`.
    pub macros: Vec<MacroDto>,
}

/// A custom macro: `\name` expands to `definition`.
#[derive(Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct MacroDto {
    pub name: String,
    pub definition: String,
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
    fn into_parts(self) -> (MathCoreConfig, Vec<MacroDto>) {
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
            max_expansions: self.max_expansions.map(MaxExpansions).unwrap_or_default(),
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

pub fn warning_bits(w: &Warnings) -> u32 {
    let mut bits = 0;
    if w.has_undefined_references() {
        bits |= WARN_UNDEFINED_REFERENCES;
    }
    if w.has_unknown_commands() {
        bits |= WARN_UNKNOWN_COMMANDS;
    }
    bits
}

pub fn to_json<T: Serialize>(value: &T) -> Vec<u8> {
    // Serializing our own plain structs into a Vec cannot fail.
    serde_json::to_vec(value).expect("serializing to a Vec never fails")
}

// ---------------------------------------------------------------------------------------------
// Conversions (no FFI, no global state).
// ---------------------------------------------------------------------------------------------

/// Outcome of one operation: status, payload bytes and the auxiliary integer.
pub type Reply = (Status, Vec<u8>, u32);

/// A reply with [`Status::InvalidArgument`] and `msg` as payload.
pub fn invalid(msg: impl Into<String>) -> Reply {
    (Status::InvalidArgument, msg.into().into_bytes(), 0)
}

/// Builds a converter from a JSON [`ConfigDto`].
pub fn new_converter(config_json: &[u8]) -> Result<LatexToMathML, Reply> {
    build_converter(parse_config(config_json)?)
}

/// Parses a JSON [`ConfigDto`]; empty input means the default configuration.
pub fn parse_config(config_json: &[u8]) -> Result<ConfigDto, Reply> {
    if config_json.is_empty() {
        Ok(ConfigDto::default())
    } else {
        serde_json::from_slice(config_json).map_err(|e| invalid(format!("invalid config: {e}")))
    }
}

/// Default of [`ConfigDto::max_expansions`], i.e. math-core's `MaxExpansions::default()`.
pub fn default_max_expansions() -> u32 {
    MaxExpansions::default().0
}

/// Commands with which LaTeX input can define macros (as supported by math-core).
pub const MACRO_DEFINING_COMMANDS: [&[u8]; 6] = [
    br"\def",
    br"\gdef",
    br"\let",
    br"\newcommand",
    br"\providecommand",
    br"\renewcommand",
];

/// Whether `input` may define macros. Conservative: also true for e.g. `\definecolor`.
pub fn may_define_macros(input: &[u8]) -> bool {
    MACRO_DEFINING_COMMANDS
        .iter()
        .any(|cmd| input.windows(cmd.len()).any(|w| w == *cmd))
}

/// Builds a converter from a parsed configuration.
pub fn build_converter(dto: ConfigDto) -> Result<LatexToMathML, Reply> {
    let (config, macros) = dto.into_parts();
    let (names, macros): (Vec<String>, Vec<(String, String)>) = macros
        .into_iter()
        .map(|m| (m.name.clone(), (m.name, m.definition)))
        .unzip();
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

fn display_of(flags: u32) -> MathDisplay {
    if flags & FLAG_BLOCK != 0 {
        MathDisplay::Block
    } else {
        MathDisplay::Inline
    }
}

fn reply_of(
    result: Result<math_core::ConvertResult, Box<LatexError>>,
    latex: &str,
    display: MathDisplay,
) -> Reply {
    match result {
        Ok(r) => (Status::Ok, r.mathml.into_bytes(), warning_bits(&r.warnings)),
        Err(e) => (
            Status::LatexError,
            to_json(&latex_error_json(&e, latex, display)),
            0,
        ),
    }
}

/// Converts a single snippet with fresh state. Needs only `&self`, so it can run concurrently.
/// `flags` may contain [`FLAG_BLOCK`]; [`FLAG_GLOBAL_STATE`] is ignored here.
pub fn convert_local(conv: &LatexToMathML, latex: &[u8], flags: u32) -> Reply {
    let Ok(latex) = std::str::from_utf8(latex) else {
        return invalid("input is not valid UTF-8");
    };
    let display = display_of(flags);
    reply_of(
        conv.convert_with_local_state(latex, display),
        latex,
        display,
    )
}

/// Converts a single snippet with the converter's persistent global state (`&mut self`).
pub fn convert_global(conv: &mut LatexToMathML, latex: &[u8], flags: u32) -> Reply {
    let Ok(latex) = std::str::from_utf8(latex) else {
        return invalid("input is not valid UTF-8");
    };
    let display = display_of(flags);
    reply_of(
        conv.convert_with_global_state(latex, display),
        latex,
        display,
    )
}

/// Converts a single snippet, dispatching on [`FLAG_GLOBAL_STATE`].
pub fn convert(conv: &mut LatexToMathML, latex: &[u8], flags: u32) -> Reply {
    if flags & FLAG_GLOBAL_STATE != 0 {
        convert_global(conv, latex, flags)
    } else {
        convert_local(conv, latex, flags)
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
        let manifest = include_str!("../../Cargo.toml"); // workspace manifest
        assert!(manifest.contains(&format!("math-core = \"={MATH_CORE_VERSION}\"")));
    }

    #[test]
    fn converter_is_send_and_sync() {
        // The native layer shares one converter between threads behind an RwLock.
        fn assert_send_sync<T: Send + Sync>() {}
        assert_send_sync::<LatexToMathML>();
    }

    #[test]
    fn converts_inline_and_block() {
        let c = conv("{}");
        assert_eq!(ok(convert_local(&c, b"x", 0)), "<math><mi>x</mi></math>");
        assert!(ok(convert_local(&c, b"x", FLAG_BLOCK)).starts_with("<math display=\"block\">"));
    }

    #[test]
    fn empty_config_is_default() {
        let c = new_converter(b"").unwrap();
        assert_eq!(ok(convert_local(&c, b"1", 0)), "<math><mn>1</mn></math>");
    }

    #[test]
    fn rejects_invalid_utf8_and_unknown_config_fields() {
        let c = conv("{}");
        assert_eq!(
            convert_local(&c, &[0xff, 0xfe], 0).0,
            Status::InvalidArgument
        );
        let err = new_converter(br#"{"prettyPrnt":"always"}"#).unwrap_err();
        assert_eq!(err.0, Status::InvalidArgument);
    }

    #[test]
    fn config_options_are_applied() {
        let c = conv(
            r#"{"xmlNamespace":true,"prettyPrint":"always","indentWithTabs":true,
                "macros":[{"name":"RR","definition":"\\mathbb{R}"}]}"#,
        );
        let out = ok(convert_local(&c, br"\RR", 0));
        assert!(out.starts_with("<math xmlns=\"http://www.w3.org/1998/Math/MathML\">\n\t"));
        assert!(out.contains('ℝ'), "{out}");
    }

    #[test]
    fn latex_error_spans_are_utf16() {
        let c = conv("{}");
        let input = "\\text{ż}𝔸 \\nosuchcmd";
        let (st, payload, _) = convert_local(&c, input.as_bytes(), 0);
        assert_eq!(st, Status::LatexError);
        let v: serde_json::Value = serde_json::from_slice(&payload).unwrap();
        let utf16: Vec<u16> = input.encode_utf16().collect();
        let start = v["start"].as_u64().unwrap() as usize;
        let end = v["end"].as_u64().unwrap() as usize;
        assert_eq!(
            String::from_utf16(&utf16[start..end]).unwrap(),
            "\\nosuchcmd"
        );
    }

    #[test]
    fn macro_errors_report_index_and_name() {
        let Err((st, payload, _)) =
            new_converter(br#"{"macros":[{"name":"ok","definition":"x"},{"name":"bad","definition":"\\nosuchcmd"}]}"#)
        else {
            panic!("expected a macro error")
        };
        assert_eq!(st, Status::MacroError);
        let v: serde_json::Value = serde_json::from_slice(&payload).unwrap();
        assert_eq!(v["index"], 1);
        assert_eq!(v["name"], "bad");
    }

    #[test]
    fn global_state_counts_equations_and_local_does_not() {
        const EQ: &[u8] = br"\begin{equation}a\end{equation}";
        let mut c = conv("{}");
        let a = ok(convert(&mut c, EQ, FLAG_BLOCK | FLAG_GLOBAL_STATE));
        let local = ok(convert(&mut c, EQ, FLAG_BLOCK));
        let b = ok(convert_global(&mut c, EQ, FLAG_BLOCK));
        assert!(
            a.contains("(1)") && local.contains("(1)") && b.contains("(2)"),
            "{a}\n{local}\n{b}"
        );
        c.reset_global_state();
        assert!(ok(convert_global(&mut c, EQ, FLAG_BLOCK)).contains("(1)"));
    }

    #[test]
    fn detects_macro_definitions() {
        assert!(may_define_macros(br"\newcommand{\a}{x}\a"));
        assert!(may_define_macros(br"x \def\a{y}"));
        assert!(!may_define_macros(br"\left( \frac{a}{b} \right)"));
        assert_eq!(default_max_expansions(), 1000);
    }

    #[test]
    fn convert_all_resolves_forward_refs() {
        let c = conv("{}");
        let json = ok(convert_all(
            &c,
            br#"[{"latex":"\\eqref{later}"},{"latex":"\\begin{equation}x\\label{later}\\end{equation}","block":true},{"latex":"\\frac{"}]"#,
        ));
        let v: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert!(
            v[0]["mathml"]
                .as_str()
                .unwrap_or_else(|| panic!("{json}"))
                .contains("(1)")
        );
        assert_eq!(v[0]["warnings"], 0);
        assert!(v[2]["error"]["message"].is_string());
    }
}
