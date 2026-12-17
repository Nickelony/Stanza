//! Reads a Rust syntax tree into the units of its bodies, once, whatever number of rules are enabled.
//! `stanza-core` reads the gaps between the units.
//!
//! Only braced bodies and the items of a file become containers. A macro body is a token tree, which holds
//! none of the node kinds below, so every rule leaves it alone without asking.

use std::collections::BTreeSet;
use std::hash::{DefaultHasher, Hash, Hasher};

use ra_ap_syntax::{AstNode, SyntaxKind, SyntaxNode, SyntaxToken, WalkEvent, ast};
use stanza_core::Options;
use stanza_core::model::{ContainerKind, Facts, Model, Unit, UnitKind};
use stanza_core::read::{
    add_attached_siblings, add_comment_only_edges, add_edges, add_file_footer, add_file_top,
    add_siblings, plain_header, set_run_lengths,
};
use stanza_core::source::Source;

use crate::facts::{is_assignment, read_facts};
use crate::regions::{Marker, read_markers};
use crate::source::{is_comment, is_doc_comment};

/// Reads every container of a file that holds at least two units, with the gaps between its units.
/// A braced body also gets a header container and a footer container, for the lines beside its braces.
#[must_use]
pub fn read_model(source: &Source, root: &SyntaxNode) -> Model {
    read_model_and_markers(source, root).0
}

/// Reads the model as `read_model` does, and the region markers the rules act on.
///
/// A pair of markers is a region only when both markers are units of a body. A marker between the fields or arms
/// of a list, or between the doc comments or attributes of a node and the node, is no unit, so neither it nor its partner pairs,
/// and no rule pads, removes or renames them.
#[must_use]
pub fn read_model_and_markers(source: &Source, root: &SyntaxNode) -> (Model, Vec<Marker>) {
    read_model_and_markers_with(source, root, &Options::default())
}

/// Reads the model and the markers as `read_model_and_markers` does, with the options of a run,
/// which say which receivers the facts of a statement name.
#[must_use]
pub fn read_model_and_markers_with(
    source: &Source,
    root: &SyntaxNode,
    options: &Options,
) -> (Model, Vec<Marker>) {
    let mut markers = read_markers(source);
    let model = read_with_markers(source, root, &markers, options);

    let units: BTreeSet<usize> = model
        .units
        .iter()
        .filter(|unit| matches!(unit.kind, UnitKind::RegionOpen | UnitKind::RegionClose))
        .map(|unit| unit.first_line)
        .collect();

    let mut unpaired = false;

    for marker in &mut markers {
        if let Some(partner) = marker.partner
            && !(units.contains(&marker.line) && units.contains(&partner))
        {
            marker.partner = None;
            unpaired = true;
        }
    }

    if unpaired {
        (read_with_markers(source, root, &markers, options), markers)
    } else {
        (model, markers)
    }
}

fn read_with_markers(
    source: &Source,
    root: &SyntaxNode,
    markers: &[Marker],
    options: &Options,
) -> Model {
    let mut model = Model {
        lines: source.classes().to_vec(),
        region_padding: options.region_padding,
        return_gaps: options.return_gaps,
        ..Model::default()
    };

    let mut events = root.preorder();

    while let Some(event) = events.next() {
        let WalkEvent::Enter(node) = event else {
            continue;
        };

        // A formatter-off region keeps every gap inside it, as the Python rules do for `# fmt: off`.
        // Macro arguments can supply names to the enclosing statement, but the token tree has no gaps.
        if has_rustfmt_skip(&node) || is_macro_body(&node) {
            let range = node.text_range();
            let end = usize::from(range.end()).saturating_sub(1);

            model
                .left_alone
                .push(source.line_of(usize::from(range.start()))..source.line_of(end) + 1);
            events.skip_subtree();
            continue;
        }

        match node.kind() {
            SyntaxKind::SOURCE_FILE => {
                add_body(
                    &mut model,
                    source,
                    markers,
                    &node,
                    ContainerKind::Module,
                    options,
                );
                add_file_header(&mut model, source, markers, root);
            }
            SyntaxKind::ITEM_LIST | SyntaxKind::ASSOC_ITEM_LIST | SyntaxKind::EXTERN_ITEM_LIST => {
                add_body(
                    &mut model,
                    source,
                    markers,
                    &node,
                    ContainerKind::Items,
                    options,
                );
            }
            SyntaxKind::STMT_LIST => {
                let kind = ContainerKind::Block;

                add_body(&mut model, source, markers, &node, kind, options);
            }
            SyntaxKind::ARG_LIST => add_list(&mut model, source, &node, ContainerKind::Arguments),
            SyntaxKind::PARAM_LIST => {
                add_list(&mut model, source, &node, ContainerKind::Parameters)
            }
            SyntaxKind::RECORD_EXPR_FIELD_LIST => {
                add_list(&mut model, source, &node, ContainerKind::Fields);
            }
            SyntaxKind::MATCH_ARM_LIST => add_list(&mut model, source, &node, ContainerKind::Arms),
            SyntaxKind::RECORD_FIELD_LIST | SyntaxKind::TUPLE_FIELD_LIST => {
                add_list(&mut model, source, &node, ContainerKind::FieldDeclarations);
            }
            SyntaxKind::VARIANT_LIST => {
                add_list(&mut model, source, &node, ContainerKind::Variants)
            }
            // A repeat array, `[value; count]`, holds no list.
            SyntaxKind::ARRAY_EXPR if !has_token(&node, SyntaxKind::SEMICOLON) => {
                add_list(&mut model, source, &node, ContainerKind::Elements);
            }
            _ => {}
        }

        add_attached(&mut model, source, &node);
    }

    model
}

// The header of a file is its inner doc comments and inner attributes, and, above a first `use`, `extern crate` or `mod`,
// the first run of plain comments below them. A run that holds a paired region marker is no part of it.
fn add_file_header(model: &mut Model, source: &Source, markers: &[Marker], root: &SyntaxNode) {
    let Some(first) = read_units(source, root).first().copied() else {
        return;
    };

    let mut end = root
        .children()
        .take_while(is_inner)
        .filter_map(|child| read_span(source, &child, UnitKind::Other))
        .last()
        .map(|unit| source.comment_span(unit.last_line).end - 1);

    let opens_with_import = first.kind == UnitKind::Import
        || root
            .children()
            .find(|child| !is_inner(child))
            .is_some_and(|child| child.kind() == SyntaxKind::MODULE);

    if opens_with_import {
        let start = end.map_or(0, |line| line + 1);
        let run = plain_header(source, start..first.first_line, |text| {
            !is_doc_comment(text)
        });
        let holds_marker = markers
            .iter()
            .any(|marker| marker.partner.is_some() && run.contains(&marker.line));

        if !holds_marker && !run.is_empty() {
            end = Some(run.end - 1);
        }
    }

    // The doc comments and attributes of the first unit, which the attached container of the unit judges.
    let attached = root
        .children()
        .filter(|child| !matches!(child.kind(), SyntaxKind::ATTR | SyntaxKind::DOC_COMMENT))
        .find(|child| read_unit(source, child).is_some())
        .and_then(|child| attached_span(source, &child));

    // With no header, the text above the first unit gets the gap only the collapsing rule reads.
    // The gap ends at a paired region marker above the unit, or at its doc comments and attributes.
    let Some(end) = end else {
        let end_line = markers
            .iter()
            .filter(|marker| marker.partner.is_some())
            .map(|marker| marker.line)
            .chain(attached.map(|(start, _)| start))
            .fold(first.first_line, usize::min);

        add_file_top(model, source, end_line);

        return;
    };

    let header = Unit {
        kind: UnitKind::Other,
        first_line: 0,
        last_line: end,
        run_length: 1,
        key: 0,
    };

    add_attached_siblings(
        model,
        source,
        vec![header, first],
        ContainerKind::FileHeader,
        attached.as_slice(),
    );
}

// The token tree of a `macro_rules!`, a `macro` or a macro call. The token tree of an attribute is no macro body.
fn is_macro_body(node: &SyntaxNode) -> bool {
    node.kind() == SyntaxKind::TOKEN_TREE
        && node.parent().is_some_and(|parent| {
            matches!(
                parent.kind(),
                SyntaxKind::MACRO_CALL | SyntaxKind::MACRO_RULES | SyntaxKind::MACRO_DEF
            )
        })
}

// A node is off when an outer attribute of an item, or an inner attribute of a body, tells rustfmt to skip it.
pub(crate) fn has_rustfmt_skip(node: &SyntaxNode) -> bool {
    node.children()
        .filter(|child| child.kind() == SyntaxKind::ATTR)
        .any(|attribute| {
            // Whitespace and comments do not matter, and a literal stays one token, so a bracket or a comma
            // inside a string cannot move the depth below.
            let tokens: Vec<String> = attribute
                .descendants_with_tokens()
                .filter_map(|element| element.into_token())
                .filter(|token| token.kind() != SyntaxKind::WHITESPACE && !is_comment(token.kind()))
                .map(|token| token.text().trim_start_matches("r#").to_string())
                .collect();

            is_skip_attribute(&tokens)
        })
}

// Decides "skip" as rustfmt does. The tokens are those of the whole attribute, `#`, `!` and brackets included.
fn is_skip_attribute(tokens: &[String]) -> bool {
    let body = match tokens {
        [hash, bang, open, body @ .., close]
            if hash == "#" && bang == "!" && open == "[" && close == "]" =>
        {
            body
        }
        [hash, open, body @ .., close] if hash == "#" && open == "[" && close == "]" => body,
        _ => return false,
    };

    is_skip_meta(body)
}

// A meta item is `rustfmt::skip`, `rustfmt_skip`, or a `cfg_attr` of exactly a predicate and one meta item that is.
fn is_skip_meta(tokens: &[String]) -> bool {
    let joined = tokens.concat();

    if joined == "rustfmt::skip" || joined == "rustfmt_skip" {
        return true;
    }

    let [name, open, arguments @ .., close] = tokens else {
        return false;
    };

    if name != "cfg_attr" || open != "(" || close != ")" {
        return false;
    }

    let mut pieces = split_top_level(arguments);

    // One trailing comma is allowed.
    if pieces.len() == 3 && pieces[2].is_empty() {
        pieces.pop();
    }

    pieces.len() == 2 && is_skip_meta(pieces[1])
}

// Splits at the commas that stand outside every pair of brackets.
fn split_top_level(tokens: &[String]) -> Vec<&[String]> {
    let mut depth = 0_usize;
    let mut start = 0;
    let mut pieces = Vec::new();

    for (index, token) in tokens.iter().enumerate() {
        match token.as_str() {
            "(" | "[" | "{" => depth += 1,
            ")" | "]" | "}" => depth = depth.saturating_sub(1),
            "," if depth == 0 => {
                pieces.push(&tokens[start..index]);
                start = index + 1;
            }
            _ => {}
        }
    }

    pieces.push(&tokens[start..]);
    pieces
}

// The units of a body are its child nodes, apart from attributes such as `#![allow(...)]` and inner doc comments.
fn read_units(source: &Source, node: &SyntaxNode) -> Vec<Unit> {
    read_units_and_nodes(source, node).0
}

// The units of a body as `read_units` reads them, with the node of each.
fn read_units_and_nodes(source: &Source, node: &SyntaxNode) -> (Vec<Unit>, Vec<SyntaxNode>) {
    let (mut units, nodes): (Vec<Unit>, Vec<SyntaxNode>) = node
        .children()
        .filter(|child| !matches!(child.kind(), SyntaxKind::ATTR | SyntaxKind::DOC_COMMENT))
        .filter_map(|child| Some((read_unit(source, &child)?, child)))
        .unzip();

    // The expression that ends a block, with no semicolon, is its value when something uses that value.
    // A `return` there stays a jump, and a loop or an `if` with no `else` gives no value, so it stays a statement,
    // as does the last expression of a block whose value nothing uses, such as the body of a function with no return type.
    let tail = node.kind() == SyntaxKind::STMT_LIST
        && node.children().last().is_some_and(|last| {
            !matches!(
                last.kind(),
                SyntaxKind::EXPR_STMT
                    | SyntaxKind::LET_STMT
                    | SyntaxKind::FOR_EXPR
                    | SyntaxKind::WHILE_EXPR
                    | SyntaxKind::LOOP_EXPR
            ) && !(last.kind() == SyntaxKind::IF_EXPR && !has_token(&last, SyntaxKind::ELSE_KW))
                && ast::Expr::can_cast(last.kind())
        })
        && node.parent().is_some_and(|block| is_value_used(&block));

    if let Some(last) = units.last_mut().filter(|_| tail)
        && last.kind == UnitKind::Other
    {
        last.kind = UnitKind::Tail;
        last.key = 0;
    }

    set_run_lengths(&mut units);

    (units, nodes)
}

// Tells whether something uses the value of an expression: a function with a return type other than `()`,
// a closure, a `let`, a `const` or `static`, an argument, an operand, or a block, `if` or `match` whose own value is used.
// The body of a function with no return type, a loop body and an expression statement use no value.
fn is_value_used(expression: &SyntaxNode) -> bool {
    let Some(parent) = expression.parent() else {
        return false;
    };

    match parent.kind() {
        SyntaxKind::FN => parent
            .children()
            .find(|child| child.kind() == SyntaxKind::RET_TYPE)
            .is_some_and(|return_type| !is_unit_type(&return_type)),
        SyntaxKind::EXPR_STMT
        | SyntaxKind::LOOP_EXPR
        | SyntaxKind::WHILE_EXPR
        | SyntaxKind::FOR_EXPR
        | SyntaxKind::LET_ELSE => false,
        // The last expression of a block gives the block its value; any other is a statement.
        SyntaxKind::STMT_LIST => {
            parent.children().last().as_ref() == Some(expression)
                && parent.parent().is_some_and(|block| is_value_used(&block))
        }
        // The branches of an `if` give the value of the `if`, and its condition is used.
        SyntaxKind::IF_EXPR => {
            first_expression(&parent).as_ref() == Some(expression) || is_value_used(&parent)
        }
        // The body of an arm gives the value of the `match`.
        SyntaxKind::MATCH_ARM => parent
            .ancestors()
            .find(|node| node.kind() == SyntaxKind::MATCH_EXPR)
            .is_none_or(|matched| is_value_used(&matched)),
        _ => true,
    }
}

// `()` written out, which a function returns as if it named no return type.
fn is_unit_type(return_type: &SyntaxNode) -> bool {
    return_type
        .children()
        .any(|child| child.kind() == SyntaxKind::TUPLE_TYPE && child.children().next().is_none())
}

fn read_unit(source: &Source, node: &SyntaxNode) -> Option<Unit> {
    // rust-analyzer attaches the comments above an item to the item, doc comments included, so the span starts past them.
    let first = skip_trivia(node.first_token()?, Direction::Forward)?;
    let last = skip_trivia(node.last_token()?, Direction::Backward)?;

    let (kind, key) = classify(node);

    let end = usize::from(last.text_range().end());

    Some(Unit {
        kind,
        first_line: source.line_of(usize::from(first.text_range().start())),
        last_line: source.line_of(end.saturating_sub(1)),
        run_length: 1,
        key,
    })
}

// The kind of a statement or item, and the key that tells two of one kind apart.
fn classify(node: &SyntaxNode) -> (UnitKind, u64) {
    match node.kind() {
        SyntaxKind::LET_STMT => classify_let(node),
        SyntaxKind::USE | SyntaxKind::EXTERN_CRATE => (UnitKind::Import, import_group(node)),
        SyntaxKind::EXPR_STMT => node
            .children()
            .find(|child| child.kind() != SyntaxKind::ATTR)
            .map_or((UnitKind::Other, 0), |expression| {
                classify_statement(&expression)
            }),
        SyntaxKind::RETURN_EXPR | SyntaxKind::BREAK_EXPR | SyntaxKind::CONTINUE_EXPR => jump(node),
        SyntaxKind::IF_EXPR if is_guard(node) => (UnitKind::Guard, 0),
        // An item takes its syntax kind and its visibility as its key, so the items of one kind form a group.
        SyntaxKind::FN => (UnitKind::Function, item_key(node)),
        _ => (UnitKind::Other, item_key(node)),
    }
}

/// The bits of an item key that hold its syntax kind; the bits above hold its visibility.
pub const ITEM_KIND_BITS: u64 = 0xFFFF;

fn item_key(node: &SyntaxNode) -> u64 {
    let visibility = node
        .children()
        .find(|child| child.kind() == SyntaxKind::VISIBILITY)
        .map_or(0, |visibility| match compact(&visibility).as_str() {
            "pub" => 1,
            "pub(crate)" => 2,
            "pub(super)" => 3,
            "pub(self)" => 0,
            _ => 4,
        });

    u64::from(node.kind() as u16) | (visibility << 16)
}

// The origin of an import: 1 for `std`, `core` and `alloc`, 3 for `crate`, `self` and `super`, and 2 for every other crate.
fn import_group(node: &SyntaxNode) -> u64 {
    let first = node
        .descendants()
        .find(|child| child.kind() == SyntaxKind::NAME_REF)
        .map(|name| name.text().to_string())
        .unwrap_or_default();

    match first.as_str() {
        "std" | "core" | "alloc" => 1,
        "crate" | "self" | "super" => 3,
        _ => 2,
    }
}

fn classify_let(node: &SyntaxNode) -> (UnitKind, u64) {
    if node
        .children()
        .any(|child| child.kind() == SyntaxKind::LET_ELSE)
    {
        return (UnitKind::Guard, 0);
    }

    // An attribute such as `#[allow(unused_mut)]` comes first and says nothing of the statement.
    let mut children = node
        .children()
        .filter(|child| child.kind() != SyntaxKind::ATTR);
    let pattern = children.next();

    match pattern.as_ref().map(SyntaxNode::kind) {
        // `let _ = call();` discards the value of a call, so it is a call, as `_ = Read();` is in C#.
        Some(SyntaxKind::WILDCARD_PAT) => {
            let call = children
                .find(|child| ast::Expr::can_cast(child.kind()))
                .map(|value| classify_statement(&value))
                .filter(|(kind, _)| matches!(kind, UnitKind::Call | UnitKind::Assertion));

            call.unwrap_or((UnitKind::Declaration, 0))
        }
        Some(SyntaxKind::IDENT_PAT)
            if has_token(pattern.as_ref().expect("the pattern"), SyntaxKind::MUT_KW) =>
        {
            (UnitKind::MutableDeclaration, 0)
        }
        _ => (UnitKind::Declaration, 0),
    }
}

// The kind of the expression of a statement. A `?` and parentheses say nothing of what the statement does,
// so `x.await?;` awaits and `f(a)?;` calls `f`.
fn classify_statement(expression: &SyntaxNode) -> (UnitKind, u64) {
    let expression = &unwrap(expression.clone());

    match expression.kind() {
        SyntaxKind::CALL_EXPR => match first_expression(expression) {
            Some(callee) => (UnitKind::Call, key_of(&chain(&callee))),
            None => (UnitKind::Other, 0),
        },
        SyntaxKind::METHOD_CALL_EXPR => match first_expression(expression) {
            Some(receiver) => (
                UnitKind::Call,
                key_of(&format!("{}.{}", chain(&receiver), method_name(expression))),
            ),
            None => (UnitKind::Other, 0),
        },
        SyntaxKind::MACRO_EXPR => {
            let path = expression
                .descendants()
                .find(|child| child.kind() == SyntaxKind::PATH)
                .map(|node| compact(&node))
                .unwrap_or_default();
            let name = path.rsplit("::").next().unwrap_or_default();

            if name.starts_with("assert") || name.starts_with("debug_assert") {
                (UnitKind::Assertion, 0)
            } else {
                (UnitKind::Call, key_of(&format!("{path}!")))
            }
        }
        SyntaxKind::AWAIT_EXPR => (UnitKind::Await, 0),
        _ if is_assignment(expression) => (UnitKind::Assignment, 0),
        SyntaxKind::RETURN_EXPR | SyntaxKind::BREAK_EXPR | SyntaxKind::CONTINUE_EXPR => {
            jump(expression)
        }
        SyntaxKind::IF_EXPR if is_guard(expression) => (UnitKind::Guard, 0),
        _ => (UnitKind::Other, 0),
    }
}

// Peels the `?` and the parentheses off an expression.
pub(crate) fn unwrap(mut expression: SyntaxNode) -> SyntaxNode {
    while matches!(
        expression.kind(),
        SyntaxKind::TRY_EXPR | SyntaxKind::PAREN_EXPR
    ) {
        match first_expression(&expression) {
            Some(inner) => expression = inner,
            None => break,
        }
    }

    expression
}

// The first child of a node that is no attribute: the operand of a `?`, the callee of a call, the receiver of a method.
pub(crate) fn first_expression(node: &SyntaxNode) -> Option<SyntaxNode> {
    node.children()
        .find(|child| child.kind() != SyntaxKind::ATTR)
}

pub(crate) fn method_name(expression: &SyntaxNode) -> String {
    expression
        .children()
        .find(|child| child.kind() == SyntaxKind::NAME_REF)
        .map(|node| compact(&node))
        .unwrap_or_default()
}

// The path of a callee or a receiver without the arguments of its calls or indexes, so `map.entry(a)` and `map.entry(b)`
// read `map.entry()` both, `v[0]` and `v[1]` read `v[]`, and `a().b` and `a.b` stay two paths.
fn chain(expression: &SyntaxNode) -> String {
    let inner = || {
        first_expression(expression)
            .map(|inner| chain(&inner))
            .unwrap_or_default()
    };

    match expression.kind() {
        SyntaxKind::CALL_EXPR => format!("{}()", inner()),
        SyntaxKind::METHOD_CALL_EXPR => format!("{}.{}()", inner(), method_name(expression)),
        SyntaxKind::FIELD_EXPR => {
            let field = expression
                .children()
                .find(|child| child.kind() == SyntaxKind::NAME_REF)
                .map(|node| compact(&node))
                .unwrap_or_default();

            format!("{}.{field}", inner())
        }
        SyntaxKind::INDEX_EXPR => format!("{}[]", inner()),
        SyntaxKind::TRY_EXPR => format!("{}?", inner()),
        SyntaxKind::AWAIT_EXPR => format!("{}.await", inner()),
        SyntaxKind::PAREN_EXPR => inner(),
        _ => compact_without_generics(expression),
    }
}

// The text of a node as `compact` reads it, with the generic arguments left out,
// so `Foo::<u8>::new` and `Foo::<u16>::new` read alike, as C# reads a generic name by its identifier.
fn compact_without_generics(node: &SyntaxNode) -> String {
    node.descendants_with_tokens()
        .filter_map(|element| element.into_token())
        .filter(|token| token.kind() != SyntaxKind::WHITESPACE && !is_comment(token.kind()))
        .filter(|token| {
            !token
                .parent_ancestors()
                .take_while(|ancestor| ancestor != node)
                .any(|ancestor| ancestor.kind() == SyntaxKind::GENERIC_ARG_LIST)
        })
        .map(|token| token.text().to_string())
        .collect()
}

// A labeled `break` or `continue` leaves an outer loop, so it takes a key of its own.
fn jump(node: &SyntaxNode) -> (UnitKind, u64) {
    let labeled = node
        .children()
        .any(|child| child.kind() == SyntaxKind::LIFETIME);

    (UnitKind::Jump, u64::from(labeled))
}

// A guard is an `if` with no `else` whose block holds one statement that leaves it:
// a `return`, a `break`, a `continue`, or a `panic!`, `unreachable!`, `todo!` or `unimplemented!`.
fn is_guard(node: &SyntaxNode) -> bool {
    if has_token(node, SyntaxKind::ELSE_KW) {
        return false;
    }

    let Some(body) = node
        .children()
        .find(|child| child.kind() == SyntaxKind::BLOCK_EXPR)
        .and_then(|block| {
            block
                .children()
                .find(|child| child.kind() == SyntaxKind::STMT_LIST)
        })
    else {
        return false;
    };

    let statements: Vec<SyntaxNode> = body
        .children()
        .filter(|child| child.kind() != SyntaxKind::ATTR)
        .collect();

    let [statement] = statements.as_slice() else {
        return false;
    };

    let expression = if statement.kind() == SyntaxKind::EXPR_STMT {
        statement.children().next()
    } else {
        Some(statement.clone())
    };

    expression.is_some_and(|expression| match expression.kind() {
        SyntaxKind::RETURN_EXPR | SyntaxKind::BREAK_EXPR | SyntaxKind::CONTINUE_EXPR => true,
        SyntaxKind::MACRO_EXPR => {
            let path = expression
                .descendants()
                .find(|child| child.kind() == SyntaxKind::PATH)
                .map(|node| compact(&node))
                .unwrap_or_default();

            matches!(
                path.rsplit("::").next(),
                Some("panic" | "unreachable" | "todo" | "unimplemented")
            )
        }
        _ => false,
    })
}

// The text of a node with its whitespace and comments left out.
fn compact(node: &SyntaxNode) -> String {
    node.descendants_with_tokens()
        .filter_map(|element| element.into_token())
        .filter(|token| token.kind() != SyntaxKind::WHITESPACE && !is_comment(token.kind()))
        .map(|token| token.text().to_string())
        .collect()
}

fn key_of(text: &str) -> u64 {
    let mut hasher = DefaultHasher::new();
    text.hash(&mut hasher);
    hasher.finish()
}

enum Direction {
    Forward,
    Backward,
}

fn skip_trivia(start: SyntaxToken, direction: Direction) -> Option<SyntaxToken> {
    let mut token = start;

    while token.kind() == SyntaxKind::WHITESPACE || is_comment(token.kind()) {
        token = match direction {
            Direction::Forward => token.next_token()?,
            Direction::Backward => token.prev_token()?,
        };
    }

    Some(token)
}

/// Tells whether the outer doc comments of a node document it: an item, in a body or not, a field or a variant.
/// rustc's `unused_doc_comments` lint flags one on a statement, an expression, a match arm, a macro call or an `extern` block,
/// so it is a plain comment there. A `macro_rules!` is an item rustc takes the doc comment of.
pub(crate) fn is_documentable(node: &SyntaxNode) -> bool {
    (ast::Item::can_cast(node.kind())
        && !matches!(
            node.kind(),
            SyntaxKind::MACRO_CALL | SyntaxKind::EXTERN_BLOCK
        ))
        || matches!(
            node.kind(),
            SyntaxKind::RECORD_FIELD | SyntaxKind::TUPLE_FIELD | SyntaxKind::VARIANT
        )
}

// The outer doc comments and attributes of a node, each a unit, and the rest of the node below them as one more.
// A run of doc comment lines with no blank line inside it is one unit, because a gap inside it belongs to no rule.
// A doc comment on a node it does not document is a plain comment, so it is no unit.
fn add_attached(model: &mut Model, source: &Source, node: &SyntaxNode) {
    let mut units: Vec<Unit> = Vec::new();
    let mut rest = None;
    let mut last_piece = None;
    let documents = is_documentable(node);

    for child in node.children() {
        let kind = match child.kind() {
            SyntaxKind::DOC_COMMENT if !documents && !is_inner(&child) => continue,
            SyntaxKind::DOC_COMMENT if !is_inner(&child) => UnitKind::DocComment,
            SyntaxKind::ATTR if !is_inner(&child) => UnitKind::Attribute,
            _ => {
                rest = child.first_token();
                break;
            }
        };

        last_piece = Some(child.clone());

        let Some(unit) = read_span(source, &child, kind) else {
            continue;
        };

        match units.last_mut() {
            Some(last)
                if kind == UnitKind::DocComment
                    && last.kind == UnitKind::DocComment
                    && unit.first_line == last.last_line + 1 =>
            {
                last.last_line = unit.last_line;
            }
            _ => units.push(unit),
        }
    }

    // The rest starts at the first token past the pieces, a keyword or a name, and ends where the node ends.
    // A node with no child past them, such as `return;`, starts its rest at the token after the last piece,
    // when the pieces open the node: a doc comment the parser recovered inside `( )` documents nothing.
    let end = node.text_range().end();
    let opens = node
        .first_child_or_token()
        .is_some_and(|first| first.as_node().is_some());

    let rest = rest.or_else(|| {
        last_piece?
            .last_token()?
            .next_token()
            .filter(|token| opens && token.text_range().start() < end)
    });

    let (Some(rest), Some(last)) = (rest, node.last_token()) else {
        return;
    };

    let (Some(first), Some(last)) = (
        skip_trivia(rest, Direction::Forward),
        skip_trivia(last, Direction::Backward),
    ) else {
        return;
    };

    if units.is_empty() {
        return;
    }

    units.push(Unit {
        kind: UnitKind::Other,
        first_line: source.line_of(usize::from(first.text_range().start())),
        last_line: source.line_of(usize::from(last.text_range().end()).saturating_sub(1)),
        run_length: 1,
        key: 0,
    });

    add_siblings(model, source, units, ContainerKind::Attached);
}

// An inner doc comment, `//!` or `/*!`, and an inner attribute, `#![...]`, speak for the body around them.
fn is_inner(node: &SyntaxNode) -> bool {
    match node.kind() {
        SyntaxKind::DOC_COMMENT => has_token(node, SyntaxKind::INNER_DOC_COMMENT),
        SyntaxKind::ATTR => has_token(node, SyntaxKind::BANG),
        _ => false,
    }
}

// The lines of a node from its first token to its last, a doc comment included.
fn read_span(source: &Source, node: &SyntaxNode, kind: UnitKind) -> Option<Unit> {
    let range = node.text_range();

    Some(Unit {
        kind,
        first_line: source.line_of(usize::from(range.start())),
        last_line: source.line_of(usize::from(range.end()).checked_sub(1)?),
        run_length: 1,
        key: 0,
    })
}

// The elements of a list, its attributes left out. A list has no padding rule, so it gets no header or footer.
fn add_list(model: &mut Model, source: &Source, node: &SyntaxNode, kind: ContainerKind) {
    let attached: Vec<(usize, usize)> = node
        .children()
        .filter_map(|child| attached_span(source, &child))
        .collect();

    add_attached_siblings(model, source, read_units(source, node), kind, &attached);
}

fn has_token(node: &SyntaxNode, kind: SyntaxKind) -> bool {
    node.children_with_tokens()
        .filter_map(|element| element.into_token())
        .any(|token| token.kind() == kind)
}

// The siblings of a node, and the gaps beside the braces of a body or above the comments that end a file.
fn add_body(
    model: &mut Model,
    source: &Source,
    markers: &[Marker],
    node: &SyntaxNode,
    kind: ContainerKind,
    options: &Options,
) {
    let (mut units, nodes) = read_units_and_nodes(source, node);

    // The items of a file have no braces of their own.
    let braces = (kind != ContainerKind::Module)
        .then(|| {
            Some((
                brace_line(source, node, SyntaxKind::L_CURLY)?,
                brace_line(source, node, SyntaxKind::R_CURLY)?,
            ))
        })
        .flatten();

    // A marker between the doc comments or attributes of a child and the child stands inside the child.
    let attached: Vec<(usize, usize)> = node
        .children()
        .filter_map(|child| attached_span(source, &child))
        .collect();

    add_markers(&mut units, markers, braces, &attached);

    let start = model.units.len();

    add_attached_siblings(model, source, units.clone(), kind, &attached);

    // The facts of a statement or item stand at the index of its unit. A marker comes in the order of its line, and has none.
    if model.units.len() > start {
        let mut nodes = nodes.iter();

        model.facts.resize(start, Facts::default());
        model.facts.extend(units.iter().map(|unit| {
            if matches!(unit.kind, UnitKind::RegionOpen | UnitKind::RegionClose) {
                Facts::default()
            } else {
                nodes
                    .next()
                    .map(|node| read_facts(node, options, !unit.is_multi_line()))
                    .unwrap_or_default()
            }
        }));
    }

    // A body that holds only comments loses the blank lines beside its braces too, so it reads as a body with units does.
    // `rustfmt` keeps the line below the brace of most such bodies, and never writes it back, so the two never undo each other.
    if let Some((open, close)) = braces {
        if units.is_empty() {
            add_comment_only_edges(model, source, open, close);
        } else {
            add_edges(model, source, &units, open, close, UnitKind::Delimiter);
        }
    } else if kind == ContainerKind::Module {
        add_file_footer(model, source, &units);
    }
}

// A paired region marker is a unit of the body it stands in: between its braces, or anywhere in a file,
// and outside every unit of the body, so a marker in a nested body belongs to that body.
fn add_markers(
    units: &mut Vec<Unit>,
    markers: &[Marker],
    braces: Option<(usize, usize)>,
    attached: &[(usize, usize)],
) {
    let markers = match braces {
        Some((open, close)) => stanza_core::regions::markers_in(markers, open + 1..close),
        None => markers,
    };
    let in_unit = |line: usize| {
        let index = units.partition_point(|unit| unit.first_line <= line);
        let docs = attached.partition_point(|&(first, _)| first < line);
        (index > 0 && units[index - 1].last_line >= line)
            || (docs > 0 && attached[docs - 1].1 > line)
    };

    let found: Vec<Unit> = markers
        .iter()
        .filter(|marker| marker.partner.is_some() && !in_unit(marker.line))
        .map(|marker| Unit {
            kind: if marker.opens {
                UnitKind::RegionOpen
            } else {
                UnitKind::RegionClose
            },
            first_line: marker.line,
            last_line: marker.line,
            run_length: 1,
            key: 0,
        })
        .collect();

    if found.is_empty() {
        return;
    }

    units.extend(found);
    units.sort_by_key(|unit| unit.first_line);
    set_run_lengths(units);
}

// The lines of the first outer doc comment or attribute of a node and of the rest of the node below them.
// A doc comment that documents nothing is a plain comment, so the span starts at the first attribute below it.
fn attached_span(source: &Source, node: &SyntaxNode) -> Option<(usize, usize)> {
    let is_piece = |child: &SyntaxNode| {
        matches!(child.kind(), SyntaxKind::DOC_COMMENT | SyntaxKind::ATTR) && !is_inner(child)
    };

    // An expression statement holds the doc comments and attributes of its expression, which starts where it does.
    let mut node = node.clone();

    while let Some(child) = node
        .children()
        .next()
        .filter(|child| !is_piece(child) && child.text_range().start() == node.text_range().start())
    {
        node = child;
    }

    let documents = is_documentable(&node);
    let is_attachment =
        |child: &SyntaxNode| is_piece(child) && (documents || child.kind() == SyntaxKind::ATTR);
    let mut pieces = node
        .children()
        .skip_while(|child| is_piece(child) && !is_attachment(child))
        .take_while(is_attachment);

    let first = pieces.next()?;
    let last = pieces.last().unwrap_or_else(|| first.clone());
    let rest = skip_trivia(last.last_token()?.next_token()?, Direction::Forward)?;

    Some((
        source.line_of(usize::from(first.text_range().start())),
        source.line_of(usize::from(rest.text_range().start())),
    ))
}

// The braces of a body are direct child tokens of its node.
fn brace_line(source: &Source, node: &SyntaxNode, kind: SyntaxKind) -> Option<usize> {
    let token = node
        .children_with_tokens()
        .filter_map(|element| element.into_token())
        .find(|token| token.kind() == kind)?;

    Some(source.line_of(usize::from(token.text_range().start())))
}

#[cfg(test)]
mod tests {
    use ra_ap_syntax::{Edition, SourceFile, SyntaxKind};

    use super::has_rustfmt_skip;

    // Parses an attribute on a function and asks the reader about it.
    fn skips(attribute: &str) -> bool {
        let text = format!(
            "{attribute}
fn f() {{}}
"
        );
        let root = SourceFile::parse(&text, Edition::CURRENT).syntax_node();
        let function = root
            .children()
            .find(|node| node.kind() == SyntaxKind::FN)
            .expect("the text holds a function");

        has_rustfmt_skip(&function)
    }

    #[test]
    fn skips_what_rustfmt_skips() {
        for attribute in [
            "#[rustfmt::skip]",
            "#[rustfmt :: skip]",
            "#[r#rustfmt::skip]",
            "#[rustfmt_skip]",
            "#[cfg_attr(all(unix, rustfmt), rustfmt::skip)]",
            "#[cfg_attr(not(any(windows, unix)), rustfmt::skip)]",
            "#[cfg_attr(feature = \"a,b\", rustfmt::skip)]",
            "#[cfg_attr(feature = \"(\", rustfmt::skip)]",
            "#[cfg_attr(feature = \"]\", rustfmt::skip)]",
            "#[cfg_attr(x, /* , */ rustfmt::skip)]",
            "#[cfg_attr(x, r#rustfmt::skip)]",
            "#[cfg_attr(
    rustfmt,
    rustfmt::skip
)]",
            "#[cfg_attr(x, rustfmt::skip,)]",
            "#[cfg_attr(x, cfg_attr(y, rustfmt::skip))]",
            "#[cfg_attr(x, rustfmt_skip)]",
        ] {
            assert!(skips(attribute), "{attribute} is skipped");
        }
    }

    #[test]
    fn formats_what_rustfmt_formats() {
        for attribute in [
            "#[inline]",
            "#[cfg_attr(x, derive(Debug), rustfmt::skip)]",
            "#[cfg_attr(x, inline, rustfmt::skip)]",
            "#[cfg_attr(x, rustfmt::skip, inline)]",
            "#[cfg_attr(x, doc = \",rustfmt::skip,\")]",
            "#[cfg_attr(x, doc = \"x\", rustfmt::skip)]",
            "#[rustfmt::skip::macros(vec)]",
            "#[cfg_attr(rustfmt::skip, inline)]",
            "#[::rustfmt::skip]",
            "#[cfg_attr(x, rustfmt::skip = \"a\")]",
            "#[cfg_attr(x, rustfmt::skip())]",
            "#[cfg_attr(x)]",
        ] {
            assert!(!skips(attribute), "{attribute} is formatted");
        }
    }
}
