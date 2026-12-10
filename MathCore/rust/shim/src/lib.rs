// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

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

/// Maximum number of spaces permitted per indentation level.
pub const MAX_INDENT_SPACES: u32 = 64;

fn is_unsafe_html_attr_char(c: char) -> bool {
    matches!(c, '"' | '\'' | '<' | '>' | '&') || c.is_control()
}

fn validate_config(dto: &ConfigDto) -> Result<(), Reply> {
    if dto.indent_spaces > MAX_INDENT_SPACES {
        return Err(invalid(format!(
            "indentSpaces must be at most {MAX_INDENT_SPACES}"
        )));
    }
    if dto
        .id_prefix
        .chars()
        .any(|c| is_unsafe_html_attr_char(c) || c.is_whitespace())
    {
        return Err(invalid(
            "idPrefix must not contain HTML-special characters, whitespace, or control characters",
        ));
    }
    if let Some(ref class) = dto.unknown_command_css_class
        && class
            .chars()
            .any(|c| is_unsafe_html_attr_char(c) || (c.is_whitespace() && c != ' '))
    {
        return Err(invalid(
            "unknownCommandCssClass must not contain HTML-special characters, control characters, or non-space whitespace",
        ));
    }
    Ok(())
}

/// Parses a JSON [`ConfigDto`]; empty input means the default configuration.
pub fn parse_config(config_json: &[u8]) -> Result<ConfigDto, Reply> {
    let dto = if config_json.is_empty() {
        ConfigDto::default()
    } else {
        serde_json::from_slice(config_json).map_err(|e| invalid(format!("invalid config: {e}")))?
    };
    validate_config(&dto)?;
    Ok(dto)
}

/// Default of [`ConfigDto::max_expansions`], i.e. math-core's `MaxExpansions::default()`.
pub fn default_max_expansions() -> u32 {
    MaxExpansions::default().0
}

/// Commands with which LaTeX input can define macros (as supported by math-core, plus
/// `\edef`, `\xdef`, and `\DeclareMathOperator` defensively).
pub const MACRO_DEFINING_COMMANDS: [&[u8]; 9] = [
    br"\def",
    br"\gdef",
    br"\edef",
    br"\xdef",
    br"\let",
    br"\newcommand",
    br"\providecommand",
    br"\renewcommand",
    br"\DeclareMathOperator",
];

/// Whether `input` may define macros. Checks that a matching control word is not immediately
/// followed by another ASCII letter, so commands such as `\definecolor` or `\letter` do not
/// trigger false positives.
pub fn may_define_macros(input: &[u8]) -> bool {
    let mut i = 0;
    while i < input.len() {
        if input[i] == b'\\' {
            let rest = &input[i..];
            for cmd in MACRO_DEFINING_COMMANDS {
                if rest.starts_with(cmd)
                    && !rest.get(cmd.len()).is_some_and(u8::is_ascii_alphabetic)
                {
                    return true;
                }
            }
        }
        i += 1;
    }
    false
}

/// Escapes HTML-special characters inside `<merror class="..."><mtext>\...</mtext></merror>`
/// emitted by `math-core` 0.9.0 for `Node::UnknownCommand`. Upstream emits `cmd_name` verbatim
/// (so e.g. `\<` with `ignoreUnknownCommands` produces invalid XML `<mtext>\<</mtext>`).
///
/// Only runs when `warnings.has_unknown_commands()` is set, returns `mathml` unchanged without
/// allocating when nothing needs escaping, and is idempotent if upstream already escapes entities.
fn sanitize_unknown_command_mathml(mathml: String, warnings: &Warnings) -> String {
    if !warnings.has_unknown_commands() {
        return mathml;
    }
    sanitize_unknown_command_mathml_inner(mathml)
}

const PRESERVED_HTML_ENTITIES: [&str; 6] = ["&lt;", "&gt;", "&amp;", "&quot;", "&#39;", "&#x27;"];

fn preserved_entity_at(s: &str) -> Option<&'static str> {
    PRESERVED_HTML_ENTITIES
        .iter()
        .copied()
        .find(|entity| s.starts_with(entity))
}

fn unknown_cmd_needs_escaping(cmd: &str) -> bool {
    let bytes = cmd.as_bytes();
    let mut i = 0;
    while i < bytes.len() {
        match bytes[i] {
            b'<' | b'>' | b'"' | b'\'' => return true,
            b'&' => {
                if let Some(entity) = preserved_entity_at(&cmd[i..]) {
                    i += entity.len();
                    continue;
                }
                return true;
            }
            _ => {}
        }
        i += 1;
    }
    false
}

fn push_escaped_unknown_cmd(buf: &mut String, cmd: &str) {
    let mut i = 0;
    while i < cmd.len() {
        let rest = &cmd[i..];
        let ch = rest.chars().next().expect("i < cmd.len()");
        match ch {
            '<' => {
                buf.push_str("&lt;");
                i += 1;
            }
            '>' => {
                buf.push_str("&gt;");
                i += 1;
            }
            '"' => {
                buf.push_str("&quot;");
                i += 1;
            }
            '\'' => {
                buf.push_str("&#39;");
                i += 1;
            }
            '&' => {
                if let Some(entity) = preserved_entity_at(rest) {
                    buf.push_str(entity);
                    i += entity.len();
                } else {
                    buf.push_str("&amp;");
                    i += 1;
                }
            }
            _ => {
                buf.push(ch);
                i += ch.len_utf8();
            }
        }
    }
}

fn sanitize_unknown_command_mathml_inner(mathml: String) -> String {
    const OPEN: &str = "<merror class=\"";
    const MID: &str = "\"><mtext>\\";
    const CLOSE: &str = "</mtext></merror>";

    let mut out: Option<String> = None;
    let mut cursor = 0;
    let mut copied_up_to = 0;

    while let Some(rel_open) = mathml[cursor..].find(OPEN) {
        let open_pos = cursor + rel_open;
        let attr_start = open_pos + OPEN.len();
        let Some(rel_mid) = mathml[attr_start..].find(MID) else {
            break;
        };
        let class_attr = &mathml[attr_start..attr_start + rel_mid];
        // Ensure `MID` closed the very same `class="..."` attribute rather than spanning tags.
        if class_attr
            .bytes()
            .any(|b| matches!(b, b'"' | b'<' | b'>'))
        {
            cursor = attr_start;
            continue;
        }
        let cmd_start = attr_start + rel_mid + MID.len();
        let Some(rel_close) = mathml[cmd_start..].find(CLOSE) else {
            break;
        };
        let cmd_end = cmd_start + rel_close;
        let cmd = &mathml[cmd_start..cmd_end];

        if unknown_cmd_needs_escaping(cmd) {
            let buf = out.get_or_insert_with(|| String::with_capacity(mathml.len() + 8));
            buf.push_str(&mathml[copied_up_to..cmd_start]);
            push_escaped_unknown_cmd(buf, cmd);
            copied_up_to = cmd_end;
        }
        cursor = cmd_end + CLOSE.len();
    }

    match out {
        Some(mut buf) => {
            buf.push_str(&mathml[copied_up_to..]);
            buf
        }
        None => mathml,
    }
}

/// Builds a converter from a parsed configuration.
pub fn build_converter(dto: ConfigDto) -> Result<LatexToMathML, Reply> {
    validate_config(&dto)?;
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
        Ok(r) => {
            let warnings = warning_bits(&r.warnings);
            let mathml = sanitize_unknown_command_mathml(r.mathml, &r.warnings);
            (Status::Ok, mathml.into_bytes(), warnings)
        }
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

/// Parses a JSON array of [`SnippetDto`]s for [`convert_parsed_snippets`].
pub fn parse_snippets(snippets_json: &[u8]) -> Result<Vec<SnippetDto>, Reply> {
    serde_json::from_slice(snippets_json).map_err(|e| invalid(format!("invalid snippet list: {e}")))
}

/// Converts already-parsed snippets, resolving forward `\ref`s between them.
pub fn convert_parsed_snippets(conv: &LatexToMathML, snippets: &[SnippetDto]) -> Reply {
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
                mathml: sanitize_unknown_command_mathml(r.mathml, &r.warnings),
            },
            Err(e) => SnippetResultJson::Err {
                error: latex_error_json(&e, latex, *display),
            },
        })
        .collect();
    (Status::Ok, to_json(&results), 0)
}

/// Converts many snippets at once, resolving forward `\ref`s between them.
///
/// Input: `[{"latex": "...", "block": true}, ...]`.
/// Output: `[{"mathml": "...", "warnings": 0} | {"error": {...}}, ...]`, in input order.
pub fn convert_all(conv: &LatexToMathML, snippets_json: &[u8]) -> Reply {
    match parse_snippets(snippets_json) {
        Ok(snippets) => convert_parsed_snippets(conv, &snippets),
        Err(reply) => reply,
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
        assert!(may_define_macros(br"\newcommand*{\a}{x}\a"));
        assert!(may_define_macros(br"x \def\a{y}"));
        assert!(may_define_macros(br"\gdef\a{y}"));
        assert!(may_define_macros(br"\global\def\a{y}"));
        assert!(may_define_macros(br"\edef\a{y}"));
        assert!(may_define_macros(br"\xdef\a{y}"));
        assert!(may_define_macros(br"\let\a=\b"));
        assert!(may_define_macros(br"\renewcommand{\a}{x}"));
        assert!(may_define_macros(br"\providecommand{\a}{x}"));
        assert!(may_define_macros(br"\DeclareMathOperator*{\op}{op}"));
        assert!(may_define_macros(br"\def"));
        assert!(!may_define_macros(br"\definecolor{x}{rgb}{1,0,0}"));
        assert!(!may_define_macros(br"\default"));
        assert!(!may_define_macros(br"\letter"));
        assert!(!may_define_macros(br"\left( \frac{a}{b} \right)"));
        assert_eq!(default_max_expansions(), 1000);
    }

    #[test]
    fn validates_config_html_attributes_and_indentation() {
        // Multi-class CSS with ASCII spaces is allowed.
        assert!(parse_config(br#"{"unknownCommandCssClass":"err warn"}"#).is_ok());
        assert!(parse_config(br#"{"idPrefix":"eq-1:"}"#).is_ok());
        assert!(parse_config(br#"{"indentSpaces":64}"#).is_ok());

        for bad in [
            r#"{"unknownCommandCssClass":"a\" onclick=\"x"}"#,
            r#"{"unknownCommandCssClass":"a'b"}"#,
            r#"{"unknownCommandCssClass":"a<b"}"#,
            r#"{"unknownCommandCssClass":"a>b"}"#,
            r#"{"unknownCommandCssClass":"a&b"}"#,
            r#"{"unknownCommandCssClass":"a\nb"}"#,
            r#"{"unknownCommandCssClass":"a\tb"}"#,
            r#"{"unknownCommandCssClass":"a\u0000b"}"#,
            r#"{"idPrefix":"eq \""}"#,
            r#"{"idPrefix":"eq-a b"}"#,
            r#"{"idPrefix":"eq<1>"}"#,
            r#"{"idPrefix":"eq&1"}"#,
            r#"{"idPrefix":"eq'1"}"#,
            r#"{"idPrefix":"eq\n1"}"#,
            r#"{"indentSpaces":65}"#,
        ] {
            let err = parse_config(bad.as_bytes()).unwrap_err();
            assert_eq!(err.0, Status::InvalidArgument, "should reject {bad}");
        }
    }

    #[test]
    fn escapes_html_special_chars_in_unknown_commands() {
        let c = conv(r#"{"ignoreUnknownCommands":true,"annotation":true}"#);
        let reply = convert_local(&c, br"\< + \foo + \<", 0);
        assert_eq!(reply.0, Status::Ok);
        assert_eq!(reply.2, WARN_UNKNOWN_COMMANDS);
        let mathml = String::from_utf8(reply.1).unwrap();
        assert!(
            mathml.contains(r#"<merror class="math-core-unknown-cmd"><mtext>\&lt;</mtext></merror>"#),
            "{mathml}"
        );
        assert!(
            mathml.contains(r#"<merror class="math-core-unknown-cmd"><mtext>\foo</mtext></merror>"#),
            "{mathml}"
        );
        assert!(!mathml.contains(r"<mtext>\<</mtext>"), "{mathml}");

        // Empty unknownCommandCssClass also escapes \<.
        let empty_cls = conv(r#"{"ignoreUnknownCommands":true,"unknownCommandCssClass":""}"#);
        let empty_out = ok(convert_local(&empty_cls, br"\<", 0));
        assert_eq!(
            empty_out,
            r#"<math><merror class=""><mtext>\&lt;</mtext></merror></math>"#
        );

        // Same sanitization applies in convert_all.
        let batch = ok(convert_all(&c, br#"[{"latex":"\\<"}]"#));
        let v: serde_json::Value = serde_json::from_str(&batch).unwrap();
        let batch_mathml = v[0]["mathml"].as_str().unwrap();
        assert!(
            batch_mathml
                .contains(r#"<merror class="math-core-unknown-cmd"><mtext>\&lt;</mtext></merror>"#),
            "{batch_mathml}"
        );
    }

    #[test]
    fn sanitize_unknown_command_is_idempotent_and_handles_all_special_chars_and_preceding_merror() {
        // Already-escaped entities are preserved (idempotent if upstream ever escapes them).
        for escaped in [
            r#"<math><merror class="math-core-unknown-cmd"><mtext>\&lt;</mtext></merror></math>"#,
            r#"<math><merror class="math-core-unknown-cmd"><mtext>\&gt;</mtext></merror></math>"#,
            r#"<math><merror class="math-core-unknown-cmd"><mtext>\&amp;</mtext></merror></math>"#,
            r#"<math><merror class="math-core-unknown-cmd"><mtext>\&quot;</mtext></merror></math>"#,
            r#"<math><merror class="math-core-unknown-cmd"><mtext>\&#39;</mtext></merror></math>"#,
            r#"<math><merror class="math-core-unknown-cmd"><mtext>\&#x27;</mtext></merror></math>"#,
        ] {
            assert_eq!(
                sanitize_unknown_command_mathml_inner(escaped.to_owned()),
                escaped
            );
        }

        // Raw <, >, &, ", ' are all escaped, and running a second time is a no-op.
        let raw = r#"<math><merror class="c"><mtext>\<</mtext></merror><merror class="c"><mtext>\></mtext></merror><merror class="c"><mtext>\&</mtext></merror><merror class="c"><mtext>\"</mtext></merror><merror class="c"><mtext>\'</mtext></merror></math>"#;
        let expected = r#"<math><merror class="c"><mtext>\&lt;</mtext></merror><merror class="c"><mtext>\&gt;</mtext></merror><merror class="c"><mtext>\&amp;</mtext></merror><merror class="c"><mtext>\&quot;</mtext></merror><merror class="c"><mtext>\&#39;</mtext></merror></math>"#;
        let once = sanitize_unknown_command_mathml_inner(raw.to_owned());
        assert_eq!(once, expected);
        assert_eq!(sanitize_unknown_command_mathml_inner(once), expected);

        // A non-unknown-command <merror class="other"> preceding a real unknown command must not
        // cause cross-tag attribute scanning or corrupt the earlier element.
        let with_other = r#"<math><merror class="other"><mi>x</mi></merror><merror class="math-core-unknown-cmd"><mtext>\<</mtext></merror></math>"#;
        assert_eq!(
            sanitize_unknown_command_mathml_inner(with_other.to_owned()),
            r#"<math><merror class="other"><mi>x</mi></merror><merror class="math-core-unknown-cmd"><mtext>\&lt;</mtext></merror></math>"#
        );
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
