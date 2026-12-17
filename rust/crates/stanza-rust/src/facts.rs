//! Reads the facts of a statement that the rules which keep a statement with its neighbor ask about, and `separate-receiver-groups` too:
//! the names it binds and reads, the name a `let` binds, the name it seeds, the names a loop builds,
//! the name a chain of method calls starts from, the receiver of an operation, and whether a doc comment above it documents it.

use std::collections::HashMap;
use std::hash::{DefaultHasher, Hash, Hasher};

use ra_ap_syntax::{AstNode, SyntaxKind, SyntaxNode, SyntaxToken, ast};
use stanza_core::model::{Facts, ReturnGap};
use stanza_core::{Options, ReturnGaps};

use crate::read::{first_expression, is_documentable, method_name, unwrap};

/// The methods through which a loop builds the value of a name, as `push` builds a `Vec`.
pub const BUILDERS: [&str; 11] = [
    "push",
    "push_str",
    "push_back",
    "push_front",
    "insert",
    "extend",
    "extend_from_slice",
    "append",
    "or_insert",
    "or_insert_with",
    "or_default",
];

/// A single-line item can bind or read a value shared with a return in its block.
pub fn read_facts(node: &SyntaxNode, options: &Options, single_line: bool) -> Facts {
    let mut facts = Facts {
        doc_is_plain: !is_documentable(node),
        ..Facts::default()
    };

    if node.kind() == SyntaxKind::LET_STMT {
        read_let(
            node,
            &mut facts,
            single_line && options.return_gaps != ReturnGaps::Multiline,
        );

        return facts;
    }

    let expression = if node.kind() == SyntaxKind::EXPR_STMT {
        match first_expression(node) {
            Some(expression) => expression,
            None => return facts,
        }
    } else if ast::Expr::can_cast(node.kind()) {
        // The last expression of a block, which gives its value.
        facts.reads = reads(node);
        node.clone()
    } else {
        if single_line && options.return_gaps != ReturnGaps::Multiline && is_value_item(node) {
            let mut reads = read_names(node, ReadKind::Values);
            reads.extend(pattern_name(node));
            facts.return_gap = Some(Box::new(ReturnGap::Statement {
                reads,
                receiver: None,
            }));
        }

        return facts;
    };

    let expression = unwrap(expression);

    if options.return_gaps != ReturnGaps::Multiline
        && (single_line || expression.kind() == SyntaxKind::RETURN_EXPR)
    {
        facts.return_gap = return_gap(&expression).map(Box::new);
    }

    match expression.kind() {
        SyntaxKind::IF_EXPR => {
            if let Some(condition) = first_expression(&expression) {
                facts.reads = reads(&condition);
            }
        }
        SyntaxKind::RETURN_EXPR | SyntaxKind::BREAK_EXPR => facts.reads = reads(&expression),
        SyntaxKind::FOR_EXPR | SyntaxKind::WHILE_EXPR | SyntaxKind::LOOP_EXPR => {
            facts.builds = builds(&expression);
        }
        SyntaxKind::BIN_EXPR if is_plain_assignment(&expression) => {
            let mut sides = expressions(&expression);
            let (target, value) = (sides.next(), sides.next());

            if let (Some(name), Some(value)) = (target.as_ref().and_then(plain_name), value) {
                facts.reads = reads(&value);

                if is_variable(&name) {
                    facts.seeds = reads_nothing(&value).then(|| name.clone());
                    facts.binds = vec![name];
                }
            }
        }
        _ => {}
    }

    facts.receiver = receiver(&expression, options);
    facts.calls_on = calls_on(&expression);

    facts
}

fn is_value_item(node: &SyntaxNode) -> bool {
    matches!(
        node.kind(),
        SyntaxKind::CONST | SyntaxKind::STATIC | SyntaxKind::FN
    )
}

// A raw identifier and its plain spelling name the same value.
fn value_name(mut name: String) -> String {
    if name.starts_with("r#") {
        name.drain(..2);
    }

    name
}

// Parentheses preserve the name. A `?` on the name itself returns or calls on a different value.
fn direct_name(mut value: SyntaxNode) -> Option<String> {
    while value.kind() == SyntaxKind::PAREN_EXPR {
        value = first_expression(&value)?;
    }

    plain_name(&value)
}

fn return_gap(expression: &SyntaxNode) -> Option<ReturnGap> {
    if expression.kind() == SyntaxKind::RETURN_EXPR {
        let value = first_expression(expression)?;
        return Some(ReturnGap::Value {
            reads: read_names(&value, ReadKind::Values),
            name: direct_name(value),
        });
    }

    let mut call = expression.clone();
    if call.kind() == SyntaxKind::AWAIT_EXPR {
        call = unwrap(first_expression(&call)?);
    }

    let receiver = if call.kind() == SyntaxKind::METHOD_CALL_EXPR {
        first_expression(&call).and_then(direct_name)
    } else {
        None
    };

    Some(ReturnGap::Statement {
        reads: read_names(expression, ReadKind::Values),
        receiver,
    })
}

fn read_let(node: &SyntaxNode, facts: &mut Facts, for_return: bool) {
    let Some(statement) = ast::LetStmt::cast(node.clone()) else {
        return;
    };

    let pattern = statement.pat().map(|pattern| pattern.syntax().clone());
    let value = statement.initializer().map(|value| value.syntax().clone());

    if let Some(value) = &value {
        facts.reads = reads(value);
        facts.direct_reads = direct_reads(value);
    }

    // A `let ... else` binds its pattern below the guard too, even though keepers skip it.
    if for_return {
        let mut names = read_names(node, ReadKind::Values);
        if let Some(pattern) = &pattern {
            names.extend(pattern_names(pattern));
        }

        facts.return_gap = Some(Box::new(ReturnGap::Statement {
            reads: names,
            receiver: None,
        }));
    }

    if statement.let_else().is_some() {
        return;
    }

    if let Some(pattern) = &pattern {
        facts.binds = pattern_names(pattern)
            .filter(|name| is_variable(name))
            .collect();
    }

    // One plain name, `x` or `mut x`, and no `ref`, `@` or destructuring.
    let name = pattern
        .filter(|pattern| {
            pattern.kind() == SyntaxKind::IDENT_PAT
                && !pattern
                    .children()
                    .any(|child| ast::Pat::can_cast(child.kind()))
        })
        .and_then(|pattern| pattern_name(&pattern))
        .filter(|name| is_variable(name));

    if let (Some(name), Some(value)) = (name, value) {
        facts.value_is_call = is_call(&value);
        facts.seeds = reads_nothing(&value).then(|| name.clone());
        facts.initialized_local_name = Some(name);
    }
}

fn pattern_names(pattern: &SyntaxNode) -> impl Iterator<Item = String> {
    pattern
        .descendants()
        .filter(|child| child.kind() == SyntaxKind::IDENT_PAT)
        .filter_map(|child| pattern_name(&child))
}

fn pattern_name(pattern: &SyntaxNode) -> Option<String> {
    pattern
        .children()
        .find(|child| child.kind() == SyntaxKind::NAME)
        .map(|name| value_name(name.text().to_string()))
}

// A local is written in snake case; a name that starts with a capital is a constant, a unit struct or a variant.
fn is_variable(name: &str) -> bool {
    name.chars()
        .next()
        .is_some_and(|first| first.is_lowercase() || first == '_')
}

fn expressions(node: &SyntaxNode) -> impl Iterator<Item = SyntaxNode> {
    node.children()
        .filter(|child| ast::Expr::can_cast(child.kind()))
}

fn binary_operator(expression: &SyntaxNode) -> Option<ast::BinaryOp> {
    ast::BinExpr::cast(expression.clone())?.op_kind()
}

pub(crate) fn is_assignment(expression: &SyntaxNode) -> bool {
    matches!(
        binary_operator(expression),
        Some(ast::BinaryOp::Assignment { .. })
    )
}

fn is_plain_assignment(expression: &SyntaxNode) -> bool {
    matches!(
        binary_operator(expression),
        Some(ast::BinaryOp::Assignment { op: None })
    )
}

// The name of a path of one segment, such as `x` or `self`, with no `::` before it.
fn plain_name(expression: &SyntaxNode) -> Option<String> {
    let path = ast::PathExpr::cast(expression.clone())?.path()?;
    let segment = path.segment()?;

    if path.qualifier().is_some() || segment.coloncolon_token().is_some() {
        return None;
    }

    Some(value_name(segment.name_ref()?.text().to_string()))
}

// A qualified name is one value. A module such as `self` in `self::ANSWER` is no receiver.
fn value_path(node: &SyntaxNode) -> Option<String> {
    let path = ast::PathExpr::cast(node.clone())?.path()?;
    let mut name = String::new();
    for segment in path.segments() {
        if !name.is_empty() || segment.coloncolon_token().is_some() {
            name.push_str("::");
        }
        name.push_str(&value_name(segment.name_ref()?.text().to_string()));
    }

    // A call contributes its callee and arguments. Its result has no visible path.
    for parent in node.ancestors().skip(1) {
        match parent.kind() {
            SyntaxKind::PAREN_EXPR => continue,
            SyntaxKind::FIELD_EXPR | SyntaxKind::METHOD_CALL_EXPR => {
                name.push('.');
                name.push_str(&value_name(method_name(&parent)));
                if parent.kind() == SyntaxKind::METHOD_CALL_EXPR {
                    break;
                }
            }
            _ => break,
        }
    }
    Some(name)
}

// The value of a call, awaited or with a `?` or not.
fn is_call(value: &SyntaxNode) -> bool {
    let mut value = unwrap(value.clone());

    while value.kind() == SyntaxKind::AWAIT_EXPR {
        match first_expression(&value) {
            Some(inner) => value = unwrap(inner),
            None => break,
        }
    }

    matches!(
        value.kind(),
        SyntaxKind::CALL_EXPR | SyntaxKind::METHOD_CALL_EXPR
    )
}

/// The names an expression reads as values: a path of one name, a closure that captures one included,
/// and a name a macro writes as an argument or a format string captures. The member a dot names, a method and a path with `::` are no names read,
/// and nor is a name a closure declares, as `value` in `|value| *value > 0`, which `Reader` tells apart.
#[must_use]
pub fn reads(node: &SyntaxNode) -> Vec<String> {
    read_names(node, ReadKind::Variables)
}

/// The names an expression reads as `reads` reads them, apart from those inside a closure or a nested function,
/// as C#'s ZA0061 skips anonymous and local functions.
#[must_use]
pub fn direct_reads(node: &SyntaxNode) -> Vec<String> {
    read_names(node, ReadKind::Direct)
}

#[derive(Default, PartialEq, Eq)]
enum ReadKind {
    #[default]
    Variables,
    Direct,
    Builds,
    // A return can share a constant with a statement as well as a local.
    Values,
}

fn read_names(node: &SyntaxNode, kind: ReadKind) -> Vec<String> {
    let mut reader = Reader {
        kind,
        ..Reader::default()
    };

    // A frame for the expression itself, so a pattern a bare condition declares, as in `if let Some(x) = k && x > 0`, is in scope.
    reader.open();
    reader.walk(node);
    reader.close();

    let mut names = reader.names;

    if reader.kind != ReadKind::Values {
        names.retain(|name| is_variable(name));
    }
    names.sort_unstable();
    names.dedup();
    names
}

// Reads the names of an expression in one walk, with the names declared inside it in scope where Rust scopes them:
// the parameters of a closure in its body, a `let` from its end to the end of its block, and a value item throughout its block,
// the pattern of an `if let` or a `while let` in the rest of its condition and its body, that of a match arm in its guard and its expression,
// and that of a `for` in its body. A name in scope is no read of the outer name, as C# binds a name by its symbol.
#[derive(Default)]
struct Reader {
    names: Vec<String>,

    // How many declarations in scope give each name, and the names each open scope declared, so closing one takes them out.
    scope: HashMap<String, usize>,
    frames: Vec<Vec<String>>,

    kind: ReadKind,
}

impl Reader {
    fn open(&mut self) {
        self.frames.push(Vec::new());
    }

    fn close(&mut self) {
        for name in self.frames.pop().unwrap_or_default() {
            if let Some(count) = self.scope.get_mut(&name) {
                *count -= 1;

                if *count == 0 {
                    self.scope.remove(&name);
                }
            }
        }
    }

    fn declare(&mut self, name: String) {
        if let Some(frame) = self.frames.last_mut() {
            *self.scope.entry(name.clone()).or_default() += 1;
            frame.push(name);
        }
    }

    // Declares every name a pattern binds, as `x` and `y` in `(x, &y)`.
    fn declare_pattern(&mut self, pattern: &SyntaxNode) {
        for name in pattern_names(pattern) {
            self.declare(name);
        }
    }

    fn read(&mut self, name: String) {
        let root = name.split('.').next().unwrap_or_default();
        if !self.scope.contains_key(root) {
            self.names.push(name);
        }
    }

    fn walk_children(&mut self, node: &SyntaxNode) {
        for child in node.children() {
            self.walk(&child);
        }
    }

    fn walk(&mut self, node: &SyntaxNode) {
        if self.kind == ReadKind::Builds {
            if ast::Item::can_cast(node.kind())
                || matches!(
                    node.kind(),
                    SyntaxKind::CLOSURE_EXPR | SyntaxKind::TOKEN_TREE
                )
            {
                return;
            }
            let builds = is_assignment(node)
                || (node.kind() == SyntaxKind::METHOD_CALL_EXPR
                    && BUILDERS.contains(&method_name(node).as_str()));
            if builds
                && let Some(name) = first_expression(node).and_then(|target| base_name(&target))
            {
                self.read(name);
            }
        } else {
            let name = if self.kind == ReadKind::Values {
                value_path(node)
            } else {
                plain_name(node)
            };
            if let Some(name) = name {
                self.read(name);
            }
        }

        match node.kind() {
            // A nested `fn` captures no local, so nothing it names reads one.
            SyntaxKind::FN => {}
            SyntaxKind::CLOSURE_EXPR if self.kind == ReadKind::Direct => {}
            SyntaxKind::ATTR | SyntaxKind::GENERIC_ARG_LIST if self.kind == ReadKind::Values => {}
            SyntaxKind::TOKEN_TREE => {
                for name in macro_names(node, self.kind == ReadKind::Values) {
                    self.read(name);
                }
            }
            SyntaxKind::CLOSURE_EXPR => {
                self.open();

                for params in node
                    .children()
                    .filter(|child| child.kind() == SyntaxKind::PARAM_LIST)
                {
                    self.declare_pattern(&params);
                }

                for part in node
                    .children()
                    .filter(|child| child.kind() != SyntaxKind::PARAM_LIST)
                {
                    self.walk(&part);
                }

                self.close();
            }
            // Return gaps compare values a statement mentions, including the one it assigns.
            SyntaxKind::BIN_EXPR
                if matches!(self.kind, ReadKind::Variables | ReadKind::Direct)
                    && is_plain_assignment(node) =>
            {
                let mut sides = expressions(node);
                if let Some(target) = sides.next()
                    && direct_name(target.clone()).is_none()
                {
                    self.walk(&target);
                }
                for value in sides {
                    self.walk(&value);
                }
            }
            SyntaxKind::STMT_LIST => {
                self.open();

                for item in node.children().filter(is_value_item) {
                    if let Some(name) = pattern_name(&item) {
                        self.declare(name);
                    }
                }

                self.walk_children(node);
                self.close();
            }
            SyntaxKind::LET_STMT => {
                let pattern = node.children().find(|part| ast::Pat::can_cast(part.kind()));

                for part in node
                    .children()
                    .filter(|part| Some(part) != pattern.as_ref())
                {
                    self.walk(&part);
                }

                if let Some(pattern) = pattern {
                    self.declare_pattern(&pattern);
                }
            }
            // The pattern of an `if let` or a `while let` is in scope in the rest of the condition and in the body, not in the `else`.
            SyntaxKind::IF_EXPR | SyntaxKind::WHILE_EXPR => {
                let skip_attributes = matches!(self.kind, ReadKind::Values | ReadKind::Builds);
                let mut parts = node.children().filter(|part| {
                    part.kind() != SyntaxKind::LABEL
                        && (!skip_attributes || part.kind() != SyntaxKind::ATTR)
                });
                let condition = parts.next();
                let body = parts.next();

                self.open();
                self.walk_all(condition.iter().chain(body.iter()));
                self.close();
                self.walk_all(parts.collect::<Vec<_>>().iter());
            }
            SyntaxKind::LET_EXPR => {
                let pattern = node.children().find(|part| ast::Pat::can_cast(part.kind()));

                for part in node
                    .children()
                    .filter(|part| Some(part) != pattern.as_ref())
                {
                    self.walk(&part);
                }

                if let Some(pattern) = pattern {
                    self.declare_pattern(&pattern);
                }
            }
            // The pattern of a match arm is in scope in its guard and its expression.
            SyntaxKind::MATCH_ARM => {
                self.open();

                for part in node.children() {
                    if ast::Pat::can_cast(part.kind()) {
                        self.declare_pattern(&part);
                    } else {
                        self.walk(&part);
                    }
                }

                self.close();
            }
            // The pattern of a `for` is in scope in its body, not in the value it loops over.
            SyntaxKind::FOR_EXPR => {
                let Some(each) = ast::ForExpr::cast(node.clone()) else {
                    return;
                };

                if let Some(iterable) = each.iterable() {
                    self.walk(iterable.syntax());
                }

                self.open();

                if let Some(pattern) = each.pat() {
                    self.declare_pattern(pattern.syntax());
                }

                if let Some(body) = ast::HasLoopBody::loop_body(&each) {
                    self.walk(body.syntax());
                }

                self.close();
            }
            _ => self.walk_children(node),
        }
    }

    fn walk_all<'n>(&mut self, nodes: impl Iterator<Item = &'n SyntaxNode>) {
        for node in nodes {
            self.walk(node);
        }
    }
}

// A macro token tree can keep the two colons of a path as adjacent tokens.
fn paired_colon(token: &SyntaxToken, direction: Direction) -> bool {
    if token.kind() != SyntaxKind::COLON {
        return false;
    }

    match direction {
        Direction::Back => token.prev_token(),
        Direction::Ahead => token.next_token(),
    }
    .is_some_and(|next| next.kind() == SyntaxKind::COLON)
}

// A token tree can split `!=` into adjacent tokens. The name before it is a value.
fn is_macro_bang(token: &SyntaxToken) -> bool {
    token.kind() == SyntaxKind::BANG
        && token
            .next_token()
            .is_none_or(|next| next.kind() != SyntaxKind::EQ)
}

fn macro_path(mut token: SyntaxToken) -> String {
    let mut path = value_name(token.text().to_string());
    while let Some(dot) = macro_neighbor(&token, Direction::Ahead, true)
        && dot.kind() == SyntaxKind::DOT
        && let Some(field) = macro_neighbor(&dot, Direction::Ahead, true)
        && matches!(field.kind(), SyntaxKind::IDENT | SyntaxKind::INT_NUMBER)
    {
        path.push('.');
        path.push_str(field.text().strip_prefix("r#").unwrap_or(field.text()));
        token = field;
    }
    path
}

// The names inside the arguments of a macro, which the parser keeps as plain tokens,
// and the names the format string of a standard formatting macro captures, as `name` in `format!("{name}!")`.
fn macro_names(node: &SyntaxNode, for_return: bool) -> impl Iterator<Item = String> {
    node.descendants()
        .filter(|node| node.kind() == SyntaxKind::TOKEN_TREE)
        .flat_map(move |tree| {
            // Only commas directly in this tree advance its format argument.
            // A comma in a turbofish still counts as an argument separator.
            let mut position =
                standard_macro_name(&tree).and_then(|name| commas_before_format(&name));
            tree.children_with_tokens()
                .filter_map(|element| element.into_token())
                .flat_map(move |token| {
                    #[cfg(test)]
                    MACRO_STEPS.set(MACRO_STEPS.get() + 1);
                    match token.kind() {
                        SyntaxKind::COMMA => position = position.and_then(|n| n.checked_sub(1)),
                        SyntaxKind::STRING if position == Some(0) => return captures(token.text()),
                        _ if is_macro_value(&token, for_return) => {
                            return vec![if for_return {
                                macro_path(token)
                            } else {
                                value_name(token.text().to_string())
                            }];
                        }
                        _ => {}
                    }
                    Vec::new()
                })
        })
}

fn is_macro_value(token: &SyntaxToken, for_return: bool) -> bool {
    (token.kind() == SyntaxKind::IDENT || for_return && token.kind() == SyntaxKind::SELF_KW)
        && !macro_neighbor(token, Direction::Back, true).is_some_and(|before| {
            matches!(before.kind(), SyntaxKind::DOT | SyntaxKind::COLON2)
                || paired_colon(&before, Direction::Back)
        })
        && !macro_neighbor(token, Direction::Ahead, true).is_some_and(|after| {
            is_macro_bang(&after)
                || after.kind() == SyntaxKind::COLON2
                || paired_colon(&after, Direction::Ahead)
        })
}

// The commas a formatting macro takes before its format string: `write!` takes the writer first, `assert_eq!` two values.
fn commas_before_format(name: &str) -> Option<usize> {
    match name {
        "format" | "print" | "println" | "eprint" | "eprintln" | "panic" | "format_args"
        | "unreachable" | "todo" | "unimplemented" => Some(0),
        "write" | "writeln" | "assert" | "debug_assert" => Some(1),
        "assert_eq" | "assert_ne" | "debug_assert_eq" | "debug_assert_ne" => Some(2),
        _ => None,
    }
}

// The name of the macro a token tree belongs to, bare or behind `std::`, `core::` or `alloc::`, so `my::format!` is none.
fn standard_macro_name(tree: &SyntaxNode) -> Option<String> {
    let bang = neighbor(&tree.first_token()?, Direction::Back)?;
    let name = neighbor(&bang, Direction::Back)?;

    if bang.kind() != SyntaxKind::BANG || name.kind() != SyntaxKind::IDENT {
        return None;
    }

    let Some(colons) =
        neighbor(&name, Direction::Back).filter(|token| token.kind() == SyntaxKind::COLON2)
    else {
        return Some(name.text().to_string());
    };

    let root = neighbor(&colons, Direction::Back)?;

    let is_root = matches!(root.text(), "std" | "core" | "alloc")
        && !neighbor(&root, Direction::Back).is_some_and(|before| {
            before.kind() == SyntaxKind::COLON2
                && neighbor(&before, Direction::Back)
                    .is_some_and(|path| path.kind() == SyntaxKind::IDENT)
        });

    is_root.then(|| name.text().to_string())
}

// The text of a string literal with each escape replaced by a space, so `\u{a}` captures nothing.
// A raw string holds no escapes.
fn unescaped(literal: &str) -> String {
    let (Some(open), Some(close)) = (literal.find('"'), literal.rfind('"')) else {
        return String::new();
    };

    let body = &literal[open + 1..close.max(open + 1)];

    if literal.starts_with('r') {
        return body.to_string();
    }

    let mut text = String::new();
    let mut chars = body.chars();

    while let Some(char) = chars.next() {
        if char != '\\' {
            text.push(char);
            continue;
        }

        if chars.next() == Some('u') {
            chars
                .by_ref()
                .take_while(|&char| char != '}')
                .for_each(drop);
        }

        text.push(' ');
    }

    text
}

fn is_name(text: &str) -> bool {
    text.chars()
        .next()
        .is_some_and(|first| first.is_alphabetic() || first == '_')
        && text
            .chars()
            .all(|char| char.is_alphanumeric() || char == '_')
}

// The names in the `{name}` and `{name:…}` pieces of a string literal, and the `width$` and `.precision$` names of a spec.
// A `{{` writes a brace and captures nothing.
fn captures(literal: &str) -> Vec<String> {
    let text = unescaped(literal);
    let mut names = Vec::new();
    let mut chars = text.chars().peekable();

    while let Some(char) = chars.next() {
        if char != '{' {
            continue;
        }

        if chars.next_if_eq(&'{').is_some() {
            continue;
        }

        let piece: String = chars.by_ref().take_while(|&char| char != '}').collect();
        let (argument, spec) = piece.split_once(':').unwrap_or((&piece, ""));

        if is_name(argument.trim()) {
            names.push(argument.trim().to_string());
        }

        let mut word = String::new();

        for char in spec.chars() {
            if char.is_alphanumeric() || char == '_' {
                word.push(char);
                continue;
            }

            // The `0` flag runs into the width that follows it, as in `{x:0width$}`.
            let name = word.trim_start_matches(|digit: char| digit.is_ascii_digit());

            if char == '$' && is_name(name) {
                names.push(name.to_string());
            }

            word.clear();
        }
    }

    names
}

enum Direction {
    Back,
    Ahead,
}

fn neighbor(token: &SyntaxToken, direction: Direction) -> Option<SyntaxToken> {
    macro_neighbor(token, direction, false)
}

fn macro_neighbor(
    token: &SyntaxToken,
    direction: Direction,
    skip_comments: bool,
) -> Option<SyntaxToken> {
    let mut current = token.clone();

    loop {
        current = match direction {
            Direction::Back => current.prev_token()?,
            Direction::Ahead => current.next_token()?,
        };

        if current.kind() != SyntaxKind::WHITESPACE
            && !(skip_comments && current.kind() == SyntaxKind::COMMENT)
        {
            return Some(current);
        }
    }
}

// A value reads no variable when a name stands in it only as the callee of a call, as in `Vec::new()` or `0` or `vec![]`.
fn reads_nothing(value: &SyntaxNode) -> bool {
    let reads_name = value.descendants().any(|child| {
        plain_name(&child).is_some_and(|name| is_variable(&name))
            && !child.parent().is_some_and(|parent| {
                parent.kind() == SyntaxKind::CALL_EXPR
                    && first_expression(&parent).as_ref() == Some(&child)
            })
    });

    !reads_name && macro_names(value, false).all(|name| !is_variable(&name))
}

// The names the body of a loop builds: each one it assigns, with `=` or a compound operator, through `*` or an index,
// and each one it calls a builder method on. A closure and a nested item build nothing of the loop.
fn builds(node: &SyntaxNode) -> Vec<String> {
    read_names(node, ReadKind::Builds)
}

// The name under a `*`, an index, parentheses and the method calls of a chain, as `map` in `*map.entry(k).or_insert(0)`.
fn base_name(expression: &SyntaxNode) -> Option<String> {
    let mut current = expression.clone();

    while matches!(
        current.kind(),
        SyntaxKind::PREFIX_EXPR
            | SyntaxKind::PAREN_EXPR
            | SyntaxKind::INDEX_EXPR
            | SyntaxKind::METHOD_CALL_EXPR
    ) {
        current = first_expression(&current)?;
    }

    plain_name(&current).filter(|name| is_variable(name) && name != "self")
}

// The operation of a statement: a method call, awaited or not, or an assignment to a member.
fn operation_owner(expression: &SyntaxNode) -> Option<SyntaxNode> {
    let mut expression = expression.clone();

    while expression.kind() == SyntaxKind::AWAIT_EXPR {
        expression = unwrap(first_expression(&expression)?);
    }

    match expression.kind() {
        SyntaxKind::METHOD_CALL_EXPR => first_expression(&expression),
        _ if is_assignment(&expression) => {
            let target = first_expression(&expression)?;

            (target.kind() == SyntaxKind::FIELD_EXPR)
                .then(|| first_expression(&target))
                .flatten()
        }
        _ => None,
    }
}

// The names of a receiver that is a path of names and fields, as `["self", "db", "items"]` for `self.db.items`.
// A call, an index or anything else in the path makes it no receiver. A leading `self` stays; `receiver` drops it.
fn owner_path(expression: &SyntaxNode) -> Option<Vec<String>> {
    match expression.kind() {
        SyntaxKind::PAREN_EXPR => owner_path(&first_expression(expression)?),
        SyntaxKind::PATH_EXPR => Some(vec![plain_name(expression)?]),
        SyntaxKind::FIELD_EXPR => {
            let mut path = owner_path(&first_expression(expression)?)?;
            let field = expression
                .children()
                .find(|child| child.kind() == SyntaxKind::NAME_REF)?;

            path.push(value_name(field.text().to_string()));
            Some(path)
        }
        _ => None,
    }
}

// The group of an operation on a selected receiver, read from the first name of its path or from all of it,
// as `receiver-comparison` chooses.
fn receiver(expression: &SyntaxNode, options: &Options) -> Option<u64> {
    let mut path = owner_path(&operation_owner(expression)?)?;

    if path.first().is_some_and(|name| name == "self") {
        path.remove(0);
    }

    let names: Vec<&str> = path.iter().map(String::as_str).collect();

    if !options.receiver_roots.selects(&names) {
        return None;
    }

    let mut hasher = DefaultHasher::new();
    options
        .receiver_comparison
        .compared(&names)
        .hash(&mut hasher);

    Some(hasher.finish())
}

// The name the method-call chain of a statement starts from, as `item` in `item.open().await?.write(data)`.
// An `.await`, a `?` and parentheses are transparent, and only method calls link the chain,
// so a field, as in `item.child.load()`, an index or a call of a function reads no name.
// Rust reads no method as an assertion or a guard, so no link of a chain keeps it apart, as one keeps a C# chain apart.
fn calls_on(expression: &SyntaxNode) -> Option<String> {
    let mut expression = expression.clone();
    let mut links = 0;

    loop {
        match expression.kind() {
            SyntaxKind::AWAIT_EXPR | SyntaxKind::TRY_EXPR | SyntaxKind::PAREN_EXPR => {}
            SyntaxKind::METHOD_CALL_EXPR => links += 1,
            _ => break,
        }

        expression = first_expression(&expression)?;
    }

    if links == 0 {
        return None;
    }

    plain_name(&expression).filter(|name| is_variable(name) && name != "self")
}

#[cfg(test)]
thread_local! { static MACRO_STEPS: std::cell::Cell<usize> = const { std::cell::Cell::new(0) }; }

#[cfg(test)]
mod tests {
    use ra_ap_syntax::{Edition, SourceFile};

    use super::{ReadKind, captures, direct_reads, read_facts, read_names, reads};
    use ra_ap_syntax::SyntaxKind;
    use stanza_core::Options;

    #[test]
    fn a_format_string_captures_its_named_pieces() {
        assert_eq!(
            captures(r#""{a} {b:?} {{c}} {0} {} {d.e} {_f:>8}""#),
            ["a", "b", "_f"]
        );
        assert_eq!(captures(r##"r#"{a}"#"##), ["a"]);
        assert_eq!(captures(r#""x\u{a} \\{b} \u{feff}{c}""#), ["b", "c"]);
        assert_eq!(captures(r#"r"\u{a}""#), ["a"]);
        assert_eq!(
            captures(r#""{x:>width$} {y:.prec$} {:w$} {:1$}""#),
            ["x", "width", "y", "prec", "w"]
        );
        assert_eq!(
            captures(r#""{x:0width$} {y:#0size$x} {:01$}""#),
            ["x", "width", "y", "size"]
        );
        assert_eq!(reads_of(r#"::alloc::format!("{a}");"#), ["a"]);
    }

    #[test]
    fn raw_and_plain_names_share_a_scope() {
        assert_eq!(reads_of("r#answer + answer + r#type;"), ["answer", "type"]);
        assert!(reads_of("|r#answer| answer;").is_empty());
        assert!(reads_of("|answer| r#answer;").is_empty());
        assert!(reads_of("{ let r#answer = 0; answer };").is_empty());
        assert_eq!(
            reads_of("show!(r#answer, item.r#field);"),
            ["answer", "item"]
        );
        assert!(reads_of("module::r#answer;").is_empty());
        assert!(reads_of("::r#answer;").is_empty());
        assert!(reads_of("show!(module::r#answer);").is_empty());
        assert!(reads_of("show!(module:: /* value */ r#answer);").is_empty());
        assert!(reads_of("show!(answer /* macro */ !());").is_empty());
        assert!(reads_of("r#CONSTANT;").is_empty());
    }

    #[test]
    fn a_plain_assignment_reads_only_the_value_unless_the_target_needs_a_read() {
        assert_eq!(reads_of("|| { x = y; };"), ["y"]);
        assert_eq!(reads_of("(x) = y;"), ["y"]);
        assert_eq!(reads_of("x = x + 1;"), ["x"]);
        assert_eq!(reads_of("x += y;"), ["x", "y"]);
        assert_eq!(reads_of("x.field = y;"), ["x", "y"]);
        assert_eq!(reads_of("x[i] = y;"), ["i", "x", "y"]);
        assert_eq!(reads_of("*x = y;"), ["x", "y"]);
    }

    #[test]
    fn an_assignment_target_still_counts_when_comparing_return_values() {
        let root = SourceFile::parse("fn f() { x = y; }", Edition::CURRENT).syntax_node();
        let assignment = root
            .descendants()
            .find(|node| node.kind() == SyntaxKind::BIN_EXPR)
            .unwrap();

        assert_eq!(direct_reads(&assignment), ["y"]);
        assert_eq!(read_names(&assignment, ReadKind::Values), ["x", "y"]);
    }

    #[test]
    fn local_value_items_shadow_outer_names_throughout_the_block() {
        assert!(reads_of("|| { x; const x: i32 = 1; };").is_empty());
        assert!(reads_of("|| { static x: i32 = 1; x };").is_empty());
        assert_eq!(reads_of("|| { { const x: i32 = 1; } x };"), ["x"]);
    }

    #[test]
    fn a_closure_parameter_is_no_name_read() {
        assert_eq!(
            reads_of("xs.iter().any(|value| *value > limit);"),
            ["limit", "xs"]
        );
        assert_eq!(reads_of("xs.map(|(a, b)| a + b + c);"), ["c", "xs"]);
        assert_eq!(reads_of("g(|a| a, a);"), ["a", "g"]);
        assert_eq!(reads_of("xs.map(|&x| x + c);"), ["c", "xs"]);
        assert_eq!(
            reads_of(r#"xs.any(|x| format!("{x}") == id);"#),
            ["id", "xs"]
        );
        assert_eq!(reads_of("xs.any(|x| println!(\"{}\", x, y));"), ["xs", "y"]);
    }

    #[test]
    fn a_value_read_skips_closures_and_nested_functions() {
        let text = "fn f() { let y = g(x, |v| v + z, { fn h() -> u8 { w } h() }); }";
        let root = SourceFile::parse(text, Edition::CURRENT).syntax_node();
        let value = root
            .descendants()
            .find(|node| node.kind() == SyntaxKind::CALL_EXPR)
            .expect("the value is a call");

        assert_eq!(direct_reads(&value), ["g", "x"]);
    }

    #[test]
    fn a_pattern_declares_its_names_where_rust_scopes_them() {
        assert_eq!(
            reads_of("xs.any(|c| if let Some(x) = c { x == 1 } else { x == 2 });"),
            ["x", "xs"]
        );
        assert_eq!(
            reads_of("xs.any(|c| if let Some(x) = c && x > 1 { true } else { false });"),
            ["xs"]
        );
        assert_eq!(
            reads_of("xs.any(|c| { while let Some(x) = c.next() { x; } x });"),
            ["x", "xs"]
        );
        assert_eq!(
            reads_of("xs.any(|c| match c { Some(x) if x > y => x == 1, _ => x == 2 });"),
            ["x", "xs", "y"]
        );
        assert_eq!(
            reads_of("xs.any(|c| { for x in x.iter() { x; } true });"),
            ["x", "xs"]
        );
        assert_eq!(
            reads_of("xs.any(|c| { let Some(x) = c else { return x; }; x == 1 });"),
            ["x", "xs"]
        );
        assert_eq!(reads_of("if let Some(x) = c { x } else { 0 };"), ["c"]);
        assert_eq!(reads_of("match k { Some(x) => x, None => y };"), ["k", "y"]);
        assert_eq!(reads_of("for x in xs { x; }"), ["xs"]);
        assert_eq!(reads_of("{ let x = 1; x };"), Vec::<String>::new());
        assert_eq!(reads_of("{ let x = x + 1; x };"), ["x"]);
        assert_eq!(
            reads_of("match k { Some(x) => map(|v| x + v), None => 0 };"),
            ["k", "map"]
        );
    }

    #[test]
    fn a_name_a_closure_body_declares_is_no_read_of_the_outer_name() {
        assert_eq!(reads_of("map(|v| { let x = v + 1; x });"), ["map"]);
        assert_eq!(reads_of("map(|v| { let (x, w) = v; x + w });"), ["map"]);
        assert_eq!(reads_of("map(|v| { fn x() {} x() });"), ["map"]);
        assert_eq!(
            reads_of("map(|v| { fn h(y: u8) -> u8 { x + y } h(v) });"),
            ["map"]
        );
        assert_eq!(
            reads_of("{ fn h(y: u8) -> u8 { x + y } h(1) };"),
            Vec::<String>::new()
        );
        assert_eq!(reads_of("map(|v| { let x = x + v; x });"), ["map", "x"]);
        assert_eq!(
            reads_of("map(|v| { if v { let x = 1; } x });"),
            ["map", "x"]
        );
    }

    // The value of the statement in `fn f() { ... }`, read as `reads` reads it.
    fn reads_of(statement: &str) -> Vec<String> {
        let text = format!("fn f() {{ {statement} }}");
        let root = SourceFile::parse(&text, Edition::CURRENT).syntax_node();
        let body = root
            .descendants()
            .find(|node| node.kind() == SyntaxKind::STMT_LIST)
            .expect("the function has a body");

        reads(&body)
    }

    #[test]
    fn a_bare_condition_keeps_the_names_its_if_let_declares() {
        let text = "fn f() { if let Some(x) = k && x > 0 { return 0; } }";
        let root = SourceFile::parse(text, Edition::CURRENT).syntax_node();
        let condition = root
            .descendants()
            .find(|node| node.kind() == SyntaxKind::IF_EXPR)
            .and_then(|node| node.first_child())
            .expect("the if has a condition");

        assert_eq!(reads(&condition), ["k"]);
    }

    #[test]
    fn a_method_call_chain_is_made_on_the_name_it_starts_from() {
        assert_eq!(calls_on_of("item.load();").as_deref(), Some("item"));
        assert_eq!(
            calls_on_of("item.open().write(data);").as_deref(),
            Some("item")
        );
        assert_eq!(
            calls_on_of("(item.open().await?).write(data)?;").as_deref(),
            Some("item")
        );
        assert_eq!(calls_on_of("item.child.load();"), None);
        assert_eq!(calls_on_of("item.child.load().check();"), None);
        assert_eq!(calls_on_of("items[0].load();"), None);
        assert_eq!(calls_on_of("self.load().check();"), None);
        assert_eq!(calls_on_of("Item::new().load();"), None);
        assert_eq!(calls_on_of("load(item);"), None);
    }

    // The name the one statement in `fn f() { ... }` makes its calls on.
    fn calls_on_of(statement: &str) -> Option<String> {
        let text = format!("fn f() {{ {statement} }}");
        let root = SourceFile::parse(&text, Edition::CURRENT).syntax_node();
        let node = root
            .descendants()
            .find(|node| node.kind() == SyntaxKind::EXPR_STMT)
            .expect("the function has a statement");

        read_facts(&node, &Options::default(), true).calls_on
    }

    #[test]
    fn only_the_format_string_of_a_formatting_macro_captures() {
        assert_eq!(reads_of(r#"println!("{a}", "{b}");"#), ["a"]);
        assert_eq!(reads_of(r#"writeln!(out, "{a}");"#), ["a", "out"]);
        assert_eq!(reads_of(r#"assert_eq!(x, "{a}", "{b}");"#), ["b", "x"]);
        assert!(reads_of(r#"custom!("{a}");"#).is_empty());
        assert!(reads_of(r#"my::format!("{a}");"#).is_empty());
        assert_eq!(reads_of(r#"std::format!("{a}");"#), ["a"]);
        assert_eq!(reads_of(r#"::core::panic!("{a}");"#), ["a"]);
        assert_eq!(reads_of(r#"unreachable!("{a}");"#), ["a"]);
    }

    #[test]
    fn a_macro_reads_each_argument_once_per_walk() {
        for name in ["vec", "format"] {
            let args = r#""{x}","#.repeat(256);
            super::MACRO_STEPS.set(0);
            let names = reads_of(&format!("{name}![{args}];"));
            assert_eq!(names, if name == "format" { vec!["x"] } else { vec![] });
            let steps = super::MACRO_STEPS.get();
            assert_eq!(steps, 2 * 256 + 2);
        }
        assert_eq!(
            reads_of(r#"vec![format!("{x}"), writeln!(out, "{y}"), "{z}"];"#),
            ["out", "x", "y"]
        );
    }

    #[test]
    fn a_loop_builds_only_names_that_reach_it_from_outside() {
        for (statement, expected) in [
            ("for mut total in items { total += 1; }", vec![]),
            ("for i in items { let mut total = 0; total += i; }", vec![]),
            (
                "while let Some(mut total) = next() { total.push(1); }",
                vec![],
            ),
            ("loop { let (mut a, b) = f(); a.push(b); }", vec![]),
            (
                "loop { let _ = || total += 1; fn f() { total += 1; } }",
                vec![],
            ),
            (
                "for i in items { total += i; let mut total = 0; }",
                vec!["total"],
            ),
            (
                "loop { { let mut total = 0; total += 1; } total.push(1); }",
                vec!["total"],
            ),
            ("loop { let total = { total += 1; total }; }", vec!["total"]),
        ] {
            let root = SourceFile::parse(&format!("fn f() {{ {statement} }}"), Edition::CURRENT)
                .syntax_node();
            let node = root
                .descendants()
                .find(|node| {
                    matches!(
                        node.kind(),
                        SyntaxKind::FOR_EXPR | SyntaxKind::WHILE_EXPR | SyntaxKind::LOOP_EXPR
                    )
                })
                .unwrap();
            assert_eq!(super::builds(&node), expected, "{statement}");
        }
    }
}
