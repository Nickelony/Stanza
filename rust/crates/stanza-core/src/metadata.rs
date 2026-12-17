//! The facts about the keys and the rules that the configurator site reads, taken from the live values of a tool.
//!
//! `stanza-rs metadata` and `stanza-lua metadata` print them as JSON, and `--write <file>` stores them in the `metadata.json` of the crate,
//! which the site reads instead of this source. A test of each crate holds the stored file equal to what the tool reports.
//! The shape follows `py/metadata.json`, apart from what Rust and Lua lack: a rule has no code, so its name is its identity.

use std::collections::BTreeMap;
use std::fmt::Write as _;

use crate::cli::Tool;
use crate::config::{AUTO, KEYS};
use crate::levels::Level;
use crate::options::{
    RECEIVER_COMPARISON, RECEIVER_ROOTS, REGION_PADDING, RETURN_GAPS, ReceiverComparison,
    RegionPadding, ReturnGaps,
};
use crate::rules::Role;

/// The format of the file, which the site checks before it reads anything else.
pub const FORMAT: u32 = 1;

enum Json {
    Null,
    Number(u32),
    Text(String),
    List(Vec<Json>),
    Object(BTreeMap<&'static str, Json>),
}

fn text(value: &str) -> Json {
    Json::Text(value.to_string())
}

fn words(values: &[&str]) -> Json {
    Json::List(values.iter().map(|value| text(value)).collect())
}

fn object<const N: usize>(entries: [(&'static str, Json); N]) -> Json {
    Json::Object(entries.into_iter().collect())
}

fn collect(tool: &Tool) -> Json {
    let mut keys: Vec<&str> = KEYS.to_vec();
    keys.extend_from_slice(tool.table.options);
    keys.sort_unstable();

    let mut options = BTreeMap::from([(
        "formatter",
        object([
            ("kind", text("word")),
            ("default", text(AUTO)),
            ("choices", words(tool.table.formatters)),
        ]),
    )]);

    if tool.table.options.contains(&RECEIVER_ROOTS) {
        options.insert(
            RECEIVER_ROOTS,
            object([("kind", text("list")), ("default", Json::List(Vec::new()))]),
        );
    }

    if tool.table.options.contains(&RECEIVER_COMPARISON) {
        options.insert(
            RECEIVER_COMPARISON,
            object([
                ("kind", text("word")),
                ("default", text(ReceiverComparison::WORDS[0])),
                ("choices", words(&ReceiverComparison::WORDS)),
            ]),
        );
    }

    if tool.table.options.contains(&REGION_PADDING) {
        options.insert(
            REGION_PADDING,
            object([
                ("kind", text("word")),
                ("default", text(RegionPadding::WORDS[0])),
                ("choices", words(&RegionPadding::WORDS)),
            ]),
        );
    }

    if tool.table.options.contains(&RETURN_GAPS) {
        options.insert(
            RETURN_GAPS,
            object([
                ("kind", text("word")),
                ("default", text(ReturnGaps::WORDS[0])),
                ("choices", words(&ReturnGaps::WORDS)),
            ]),
        );
    }

    let mut rules: Vec<_> = tool.rules.iter().collect();
    rules.sort_by_key(|rule| rule.name);

    let rules = rules
        .into_iter()
        .map(|rule| {
            object([
                ("name", text(rule.name)),
                ("level", text(rule.level.name())),
                ("opposite", Json::Null),
                (
                    "role",
                    text(match rule.role {
                        Role::Keep | Role::Gather | Role::Collapse => "keep",
                        Role::Separate | Role::Remove | Role::Rewrite => "separate",
                    }),
                ),
            ])
        })
        .collect();

    object([
        ("format", Json::Number(FORMAT)),
        ("tool", text(tool.name)),
        ("table", text(tool.table.table)),
        ("keys", words(&keys)),
        ("levels", words(&Level::ALL.map(Level::name))),
        ("default-level", text(Level::DEFAULT.name())),
        ("options", Json::Object(options)),
        ("rules", Json::List(rules)),
    ])
}

fn quote(value: &str) -> String {
    let mut quoted = String::from("\"");

    for character in value.chars() {
        match character {
            '"' => quoted.push_str("\\\""),
            '\\' => quoted.push_str("\\\\"),
            '\n' => quoted.push_str("\\n"),
            '\t' => quoted.push_str("\\t"),
            control if (control as u32) < 0x20 || (control as u32) > 0x7e => {
                let mut units = [0_u16; 2];

                for unit in control.encode_utf16(&mut units) {
                    let _ = write!(quoted, "\\u{unit:04x}");
                }
            }
            other => quoted.push(other),
        }
    }

    quoted.push('"');
    quoted
}

// Writes a value as `json.dumps(value, indent=2, sort_keys=True)` of Python does, which is what `py/metadata.json` holds.
fn render_value(value: &Json, depth: usize, out: &mut String) {
    let inner = "  ".repeat(depth + 1);
    let outer = "  ".repeat(depth);

    match value {
        Json::Null => out.push_str("null"),
        Json::Number(value) => {
            let _ = write!(out, "{value}");
        }
        Json::Text(value) => out.push_str(&quote(value)),
        Json::List(items) if items.is_empty() => out.push_str("[]"),
        Json::List(items) => {
            out.push_str("[\n");

            for (index, item) in items.iter().enumerate() {
                out.push_str(&inner);
                render_value(item, depth + 1, out);
                out.push_str(if index + 1 == items.len() {
                    "\n"
                } else {
                    ",\n"
                });
            }

            out.push_str(&outer);
            out.push(']');
        }
        Json::Object(entries) => {
            out.push_str("{\n");

            for (index, (key, item)) in entries.iter().enumerate() {
                let _ = write!(out, "{inner}{}: ", quote(key));
                render_value(item, depth + 1, out);
                out.push_str(if index + 1 == entries.len() {
                    "\n"
                } else {
                    ",\n"
                });
            }

            out.push_str(&outer);
            out.push('}');
        }
    }
}

/// The metadata of a tool as the JSON text of its `metadata.json`: sorted by key, two spaces of indent, a final newline.
#[must_use]
pub fn render(tool: &Tool) -> String {
    let mut out = String::new();

    render_value(&collect(tool), 0, &mut out);
    out.push('\n');

    out
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::config::TableSpec;
    use crate::formatter::FormatterSpec;
    use crate::levels::RuleLevel;
    use crate::rules::Rule;

    const FORMATTER: FormatterSpec = FormatterSpec {
        name: "fmt",
        arguments: |_| Vec::new(),
        validate_input: |_| Ok(()),
        in_file_directory: false,
        keeps_crlf: None,
    };

    const RULES: [Rule; 2] = [
        Rule {
            name: "zeta",
            message: "",
            role: Role::Separate,
            level: RuleLevel::Stanza,
            claim: |_| false,
        },
        Rule {
            name: "alpha",
            message: "",
            role: Role::Keep,
            level: RuleLevel::Minimal,
            claim: |_| false,
        },
    ];

    #[test]
    fn the_report_is_sorted_and_written_as_python_writes_json() {
        let tool = Tool {
            name: "stanza-x",
            version: "0.0.0",
            table: TableSpec {
                table: "x",
                formatters: &["auto", "fmt", "none"],
                options: &crate::options::ALL,
            },
            extensions: &["x"],
            rules: &RULES,
            formatter: &FORMATTER,
            check: |_, _, _| Ok(Vec::new()),
            fix: |_, _, _, _| unreachable!("the report runs no fix"),
            reset: |_| unreachable!("the report runs no reset"),
            skip: |_, _| Vec::new(),
        };

        let report = render(&tool);

        // The rules come in the order of their names, and each key of an object in the order of the keys.
        assert!(report.find("\"alpha\"") < report.find("\"zeta\""));
        assert!(report.find("\"level\": \"minimal\"") < report.find("\"name\": \"alpha\""));
        assert!(report.starts_with("{\n  \"default-level\": \"recommended\",\n  \"format\": 1,\n"));
        assert!(report.contains("\"opposite\": null,\n      \"role\": \"keep\""));
        assert!(report.contains("\"level\": \"stanza\""));
        assert!(report.ends_with("  \"tool\": \"stanza-x\"\n}\n"));
    }

    #[test]
    fn a_string_is_escaped_as_json_escapes_it() {
        assert_eq!(quote("a\"b\\c\nd"), "\"a\\\"b\\\\c\\nd\"");
        assert_eq!(quote("\u{e9}"), "\"\\u00e9\"");
    }
}
