//! Reads the facts of a statement that the rules which keep a statement with its neighbor ask about:
//! the names it binds and reads, the name a `local` binds, the name it seeds, the names a loop builds,
//! the name a chain of method calls starts from, and the receiver of an operation.
//!
//! This mirrors `facts.rs` of `stanza-rust` for Lua. Lua has no naming convention for constants, so every name counts as a variable.

use std::hash::{DefaultHasher, Hash, Hasher};

use full_moon::ast::{
    Assignment, BinOp, Block, Call, Expression, FunctionBody, FunctionCall, FunctionDeclaration,
    GenericFor, Index, LastStmt, LocalAssignment, LocalFunction, NumericFor, Parameter, Prefix,
    Repeat, Stmt, Suffix, Var, VarExpression,
};
use full_moon::tokenizer::TokenReference;
use full_moon::visitors::{Visit, Visitor};
use stanza_core::model::{Facts, ReturnGap};
use stanza_core::{Options, ReturnGaps};

/// Reads the facts of one statement of a block.
#[must_use]
pub fn read_facts(statement: &Stmt, options: &Options) -> Facts {
    let mut facts = Facts::default();

    match statement {
        Stmt::LocalAssignment(local) => read_local(local, &mut facts),
        Stmt::Assignment(assignment) => read_assignment(assignment, &mut facts),
        Stmt::CompoundAssignment(assignment) => {
            facts.reads = reads(assignment.rhs());
        }
        Stmt::If(node) => facts.reads = reads(node.condition()),
        Stmt::While(node) => facts.builds = builds(node.block(), Vec::new()),
        Stmt::Repeat(node) => facts.builds = builds(node.block(), Vec::new()),
        Stmt::NumericFor(node) => {
            facts.builds = builds(
                node.block(),
                vec![node.index_variable().token().to_string()],
            );
        }
        Stmt::GenericFor(node) => {
            let variables = node.names().iter().map(|name| name.token().to_string());

            facts.builds = builds(node.block(), variables.collect());
        }
        Stmt::FunctionCall(call) => {
            facts.calls_on = calls_on(call);

            if is_assertion(call) {
                facts.reads = narrows(call).into_iter().collect();
                facts.narrowing = !facts.reads.is_empty();
                return facts;
            }
        }
        _ => {}
    }

    facts.receiver = receiver(statement, options);
    facts
}

/// Reads the facts of the statement that ends a block: a `return` reads the names of its values.
#[must_use]
pub fn read_last_facts(statement: &LastStmt, options: &Options) -> Facts {
    let mut facts = Facts::default();

    if let LastStmt::Return(node) = statement {
        facts.reads = node.returns().iter().flat_map(reads).collect();
        facts.reads.sort_unstable();
        facts.reads.dedup();

        if options.return_gaps != ReturnGaps::Multiline && !node.returns().is_empty() {
            let name = match node.returns().len() {
                1 => node.returns().iter().next().and_then(direct_name),
                _ => None,
            };
            facts.return_gap = Some(Box::new(ReturnGap::Value {
                name,
                reads: return_reads(node),
            }));
        }
    }

    facts
}

fn direct_name(mut value: &Expression) -> Option<String> {
    while let Expression::Parentheses { expression, .. } = value {
        value = expression;
    }

    match value {
        Expression::Var(Var::Name(name)) => Some(name.token().to_string()),
        _ => None,
    }
}

// A method call passes its receiver as `self`. A dot call names a function in a table.
fn direct_receiver(call: &FunctionCall) -> Option<String> {
    let mut suffixes = call.suffixes();
    if !matches!(suffixes.next(), Some(Suffix::Call(Call::MethodCall(_))))
        || suffixes.next().is_some()
    {
        return None;
    }

    match call.prefix() {
        Prefix::Name(name) => Some(name.token().to_string()),
        Prefix::Expression(value) => direct_name(value),
        _ => None,
    }
}

fn return_reads(node: &impl Visit) -> Vec<String> {
    let mut names = Names {
        for_return: true,
        ..Names::default()
    };
    node.visit(&mut names);
    names.read
}

pub fn return_gap(statement: &Stmt) -> ReturnGap {
    let mut reads = return_reads(statement);
    let receiver = match statement {
        Stmt::FunctionCall(call) => direct_receiver(call),
        Stmt::LocalFunction(local) => {
            reads.push(local.name().token().to_string());
            None
        }
        _ => None,
    };

    ReturnGap::Statement { reads, receiver }
}

fn read_local(local: &LocalAssignment, facts: &mut Facts) {
    let values: Vec<&Expression> = local.expressions().iter().collect();

    facts.reads = values.iter().flat_map(|value| reads(*value)).collect();
    facts.reads.sort_unstable();
    facts.reads.dedup();
    facts.direct_reads = values
        .iter()
        .flat_map(|value| direct_reads(*value))
        .collect();
    facts.direct_reads.sort_unstable();
    facts.direct_reads.dedup();
    facts.binds = local
        .names()
        .iter()
        .map(|name| name.token().to_string())
        .collect();

    if let ([name], [value]) = (facts.binds.as_slice(), values.as_slice()) {
        facts.value_is_call = is_call(value);
        facts.seeds = reads_nothing(value).then(|| name.clone());
        facts.initialized_local_name = Some(name.clone());
    }
}

// `x = v` binds `x`, and `a, b = f()` binds `a` and `b`. A field or an index binds no name.
fn read_assignment(assignment: &Assignment, facts: &mut Facts) {
    let values: Vec<&Expression> = assignment.expressions().iter().collect();

    facts.reads = values.iter().flat_map(|value| reads(*value)).collect();
    facts.reads.sort_unstable();
    facts.reads.dedup();
    facts.direct_reads = values
        .iter()
        .flat_map(|value| direct_reads(*value))
        .collect();
    facts.direct_reads.sort_unstable();
    facts.direct_reads.dedup();
    facts.binds = assignment
        .variables()
        .iter()
        .filter_map(|variable| match variable {
            Var::Name(name) => Some(name.token().to_string()),
            _ => None,
        })
        .collect();

    if let ([name], [value], 1) = (
        facts.binds.as_slice(),
        values.as_slice(),
        assignment.variables().len(),
    ) {
        facts.seeds = reads_nothing(value).then(|| name.clone());
    }
}

// The value of a call, in parentheses or with a Luau type or not.
fn is_call(value: &Expression) -> bool {
    match value {
        Expression::FunctionCall(_) => true,
        Expression::Parentheses { expression, .. }
        | Expression::TypeAssertion { expression, .. } => is_call(expression),
        _ => false,
    }
}

// Every name a node reads, and the names it calls as the callee of a call, each as often as it stands there.
// A name a nested function declares is its own: a parameter, the implicit `self` of a method, a `local`, a `local function`
// and the variable of a `for`, so a use of it inside that function reads no outer name, as C# binds names by symbol.
// A `local` declares its names below itself, so a read above it, or in its own value, still reads the outer name.
// The `until` of a `repeat` sees the locals of its body, as Lua scopes them.
// `...` reads the arguments of the enclosing function, so it counts as a name, except inside a nested function, where it is that one's.
#[derive(Default)]
struct Names {
    read: Vec<String>,
    called: Vec<String>,

    // The names read outside any nested function.
    direct: Vec<String>,

    // The names each block inside a nested function declares so far, the innermost last.
    scopes: Vec<Vec<String>>,

    // The names a block declares before its first statement, the parameters of a function or the variables of a loop,
    // keyed by the block they belong to, so a function in the header of a loop takes none of the loop's.
    pending: Vec<(*const Block, Vec<String>)>,

    // The bodies of the methods declared with `:`, whose functions take an implicit `self`.
    methods: Vec<*const Block>,

    // The bodies of the `repeat` loops, whose scope stays open through the `until`.
    repeats: Vec<*const Block>,

    // How deep the visitor stands inside nested function bodies.
    functions: usize,

    // A whole statement can declare locals inside a block outside any nested function.
    for_return: bool,

    // A call or variable is visited before its prefix. Parentheses can nest another prefix inside it.
    suffix: String,
}

impl Names {
    fn is_declared(&self, name: &str) -> bool {
        self.scopes
            .iter()
            .any(|names| names.iter().any(|declared| declared == name))
    }

    fn declare(&mut self, name: &TokenReference) {
        if let Some(scope) = self.scopes.last_mut() {
            scope.push(name.token().to_string());
        }
    }

    fn qualify<'a>(&mut self, prefix: &Prefix, suffixes: impl Iterator<Item = &'a Suffix>) {
        if !self.for_return {
            return;
        }
        if let Prefix::Expression(value) = prefix {
            let mut inner = value.as_ref();
            while let Expression::Parentheses { expression, .. }
            | Expression::TypeAssertion { expression, .. } = inner
            {
                inner = expression;
            }
            if !matches!(inner, Expression::Var(_)) {
                self.suffix.clear();
                return;
            }
        }

        let outer = std::mem::take(&mut self.suffix);
        for suffix in suffixes {
            match suffix {
                Suffix::Index(Index::Dot { name, .. }) => {
                    self.suffix.push('.');
                    self.suffix.push_str(&name.token().to_string());
                }
                Suffix::Call(Call::MethodCall(method)) => {
                    self.suffix.push('.');
                    self.suffix.push_str(&method.name().token().to_string());
                    return;
                }
                // An index or call ends the path. Its arguments still have their own visits.
                _ => return,
            }
        }
        self.suffix.push_str(&outer);
    }

    fn read(&mut self, name: &TokenReference) {
        let mut name = name.token().to_string();
        if self.for_return {
            if !self.is_declared(&name) {
                name.push_str(&self.suffix);
                self.read.push(name);
            }
            self.suffix.clear();
            return;
        }

        if self.functions == 0 {
            self.direct.push(name.clone());
        }

        if !self.is_declared(&name) {
            self.read.push(name);
        }
    }
}

impl Visitor for Names {
    fn visit_var(&mut self, var: &Var) {
        if let Var::Name(name) = var {
            self.read(name);
        }
    }

    fn visit_var_expression(&mut self, var: &VarExpression) {
        self.qualify(var.prefix(), var.suffixes());
    }

    fn visit_prefix(&mut self, prefix: &Prefix) {
        if let Prefix::Name(name) = prefix {
            self.read(name);
        }
    }

    fn visit_expression(&mut self, expression: &Expression) {
        if let Expression::Symbol(symbol) = expression
            && symbol.token().to_string() == "..."
            && self.functions == 0
        {
            self.read.push("...".to_owned());
            self.direct.push("...".to_owned());
        }
    }

    fn visit_function_declaration(&mut self, node: &FunctionDeclaration) {
        // A declaration such as `function M:foo()` assigns a field of M even inside a nested block.
        if self.for_return {
            let mut names = node.name().names().iter();
            if let Some(root) = names.next() {
                for member in names.chain(node.name().method_name()) {
                    self.suffix.push('.');
                    self.suffix.push_str(&member.token().to_string());
                }
                self.read(root);
            }
        }

        if node.name().method_name().is_some() {
            self.methods.push(std::ptr::from_ref(node.body().block()));
        }
    }

    fn visit_function_body(&mut self, body: &FunctionBody) {
        let block = std::ptr::from_ref(body.block());
        let mut names: Vec<String> = body
            .parameters()
            .iter()
            .filter_map(|parameter| match parameter {
                Parameter::Name(name) => Some(name.token().to_string()),
                _ => None,
            })
            .collect();

        if self.methods.contains(&block) {
            names.push("self".to_owned());
        }

        self.functions += 1;
        self.pending.push((block, names));
    }

    fn visit_function_body_end(&mut self, _: &FunctionBody) {
        self.functions -= 1;
    }

    fn visit_numeric_for(&mut self, node: &NumericFor) {
        self.pending.push((
            std::ptr::from_ref(node.block()),
            vec![node.index_variable().token().to_string()],
        ));
    }

    fn visit_generic_for(&mut self, node: &GenericFor) {
        self.pending.push((
            std::ptr::from_ref(node.block()),
            node.names()
                .iter()
                .map(|name| name.token().to_string())
                .collect(),
        ));
    }

    fn visit_repeat(&mut self, node: &Repeat) {
        self.repeats.push(std::ptr::from_ref(node.block()));
    }

    fn visit_repeat_end(&mut self, _: &Repeat) {
        self.repeats.pop();

        if self.for_return || self.functions > 0 {
            self.scopes.pop();
        }
    }

    fn visit_block(&mut self, block: &Block) {
        let key = std::ptr::from_ref(block);
        let names = match self.pending.iter().rposition(|(owner, _)| *owner == key) {
            Some(index) => self.pending.remove(index).1,
            None => Vec::new(),
        };

        if self.for_return || self.functions > 0 {
            self.scopes.push(names);
        }
    }

    fn visit_block_end(&mut self, block: &Block) {
        let is_repeat = self
            .repeats
            .last()
            .is_some_and(|body| std::ptr::eq(*body, block));

        if (self.for_return || self.functions > 0) && !is_repeat {
            self.scopes.pop();
        }
    }

    fn visit_local_assignment_end(&mut self, local: &LocalAssignment) {
        for name in local.names() {
            self.declare(name);
        }
    }

    fn visit_local_function(&mut self, local: &LocalFunction) {
        self.declare(local.name());
    }

    fn visit_function_call(&mut self, call: &FunctionCall) {
        if self.for_return {
            self.qualify(call.prefix(), call.suffixes());
            return;
        }

        if let (Prefix::Name(name), Some(Suffix::Call(Call::AnonymousCall(_)))) =
            (call.prefix(), call.suffixes().next())
        {
            let name = name.token().to_string();

            if !self.is_declared(&name) {
                self.called.push(name);
            }
        }
    }
}

fn names(node: &impl Visit) -> Names {
    let mut names = Names::default();

    node.visit(&mut names);
    names
}

/// The names an expression reads as values outside any nested function, as `reads` reads them.
#[must_use]
pub fn direct_reads(node: &impl Visit) -> Vec<String> {
    let mut read = names(node).direct;

    read.sort_unstable();
    read.dedup();
    read
}

/// The names an expression reads as values: a name, the root of a field or an index, the callee of a call,
/// and the names a nested function reads. The member a dot names, the method a colon names and a table key are no names read.
#[must_use]
pub fn reads(node: &impl Visit) -> Vec<String> {
    let mut read = names(node).read;

    read.sort_unstable();
    read.dedup();
    read
}

// A value reads no variable when a name stands in it only as the callee of a call, as in `{}`, `0`, `nil` or `setmetatable({}, {})`.
fn reads_nothing(value: &Expression) -> bool {
    let Names {
        mut read, called, ..
    } = names(value);

    for name in &called {
        if let Some(index) = read.iter().position(|read| read == name) {
            read.swap_remove(index);
        }
    }

    read.is_empty()
}

// The names the body of a loop builds: each one it assigns with `=` or a compound operator, directly or through an index,
// and each one `table.insert` grows. A nested function builds nothing of the loop.
// A name the loop declares is its own within its scope, as C# binds names by symbol: a variable of the loop itself,
// the variable of an inner `for`, and a `local` or `local function` of the body or of an inner block, from below that statement on.
fn builds(block: &Block, variables: Vec<String>) -> Vec<String> {
    let mut builder = Builds {
        pending: vec![(std::ptr::from_ref(block), variables)],
        ..Builds::default()
    };

    block.visit(&mut builder);
    builder.names.sort_unstable();
    builder.names.dedup();
    builder.names
}

#[derive(Default)]
struct Builds {
    names: Vec<String>,

    // The names each block of the loop declares so far, the innermost last.
    scopes: Vec<Vec<String>>,

    // The variables of a loop, keyed by the body they belong to.
    pending: Vec<(*const Block, Vec<String>)>,

    // How deep the visitor stands inside nested function bodies.
    depth: usize,
}

impl Builds {
    fn build(&mut self, name: String) {
        let declared = self.scopes.iter().any(|names| names.contains(&name));

        if self.depth == 0 && !declared {
            self.names.push(name);
        }
    }

    fn declare(&mut self, name: &TokenReference) {
        if let Some(scope) = self.scopes.last_mut() {
            scope.push(name.token().to_string());
        }
    }
}

impl Visitor for Builds {
    fn visit_function_body(&mut self, _: &full_moon::ast::FunctionBody) {
        self.depth += 1;
    }

    fn visit_function_body_end(&mut self, _: &full_moon::ast::FunctionBody) {
        self.depth -= 1;
    }

    fn visit_numeric_for(&mut self, node: &NumericFor) {
        self.pending.push((
            std::ptr::from_ref(node.block()),
            vec![node.index_variable().token().to_string()],
        ));
    }

    fn visit_generic_for(&mut self, node: &GenericFor) {
        self.pending.push((
            std::ptr::from_ref(node.block()),
            node.names()
                .iter()
                .map(|name| name.token().to_string())
                .collect(),
        ));
    }

    fn visit_block(&mut self, block: &Block) {
        let key = std::ptr::from_ref(block);
        let names = match self.pending.iter().rposition(|(owner, _)| *owner == key) {
            Some(index) => self.pending.remove(index).1,
            None => Vec::new(),
        };

        self.scopes.push(names);
    }

    fn visit_block_end(&mut self, _: &Block) {
        self.scopes.pop();
    }

    fn visit_local_assignment_end(&mut self, local: &LocalAssignment) {
        for name in local.names() {
            self.declare(name);
        }
    }

    fn visit_local_function(&mut self, local: &LocalFunction) {
        self.declare(local.name());
    }

    fn visit_assignment(&mut self, assignment: &Assignment) {
        for name in assignment.variables().iter().filter_map(base_name) {
            self.build(name);
        }
    }

    fn visit_compound_assignment(&mut self, assignment: &full_moon::ast::CompoundAssignment) {
        if let Some(name) = base_name(assignment.lhs()) {
            self.build(name);
        }
    }

    fn visit_function_call(&mut self, call: &FunctionCall) {
        if let Some(name) = inserts_into(call) {
            self.build(name);
        }
    }
}

// The name under the indexes of a target, as `list` in `list[#list + 1]`. A field such as `t.x` builds no name.
fn base_name(variable: &Var) -> Option<String> {
    match variable {
        Var::Name(name) => Some(name.token().to_string()),
        Var::Expression(expression) => {
            let Prefix::Name(name) = expression.prefix() else {
                return None;
            };

            expression
                .suffixes()
                .all(|suffix| matches!(suffix, Suffix::Index(Index::Brackets { .. })))
                .then(|| name.token().to_string())
        }
        _ => None,
    }
}

// The name `table.insert(name, ...)` grows.
fn inserts_into(call: &FunctionCall) -> Option<String> {
    let suffixes: Vec<&Suffix> = call.suffixes().collect();

    let (
        Prefix::Name(table),
        [
            Suffix::Index(Index::Dot { name, .. }),
            Suffix::Call(Call::AnonymousCall(arguments)),
        ],
    ) = (call.prefix(), suffixes.as_slice())
    else {
        return None;
    };

    if table.token().to_string() != "table" || name.token().to_string() != "insert" {
        return None;
    }

    let full_moon::ast::FunctionArgs::Parentheses { arguments, .. } = arguments.as_ref() else {
        return None;
    };

    match arguments.iter().next()? {
        Expression::Var(Var::Name(name)) => Some(name.token().to_string()),
        _ => None,
    }
}

// A call whose callee starts with the name `assert`, as the reader classes an assertion.
pub(crate) fn is_assertion(call: &FunctionCall) -> bool {
    matches!(call.prefix(), Prefix::Name(name) if name.token().to_string() == "assert")
}

/// The name an `assert` call narrows: `assert(x)`, `assert(x ~= nil)` or `assert(nil ~= x)`,
/// or `assert(type(x) == "string")` with the two sides either way round, with a message or not, as LuaLS and Luau narrow it.
/// An assertion that checks a value, as `assert(x == 1)` or `assert(#x > 0)` does, narrows nothing.
#[must_use]
pub fn narrows(call: &FunctionCall) -> Option<String> {
    let suffixes: Vec<&Suffix> = call.suffixes().collect();

    let [Suffix::Call(Call::AnonymousCall(arguments))] = suffixes.as_slice() else {
        return None;
    };

    let full_moon::ast::FunctionArgs::Parentheses { arguments, .. } = arguments.as_ref() else {
        return None;
    };

    let name = |expression: &Expression| match expression {
        Expression::Var(Var::Name(name)) => Some(name.token().to_string()),
        _ => None,
    };

    let is_nil = |expression: &Expression| matches!(expression, Expression::Symbol(symbol) if symbol.token().to_string() == "nil");

    match arguments.iter().next()? {
        Expression::Var(Var::Name(found)) => Some(found.token().to_string()),
        Expression::BinaryOperator {
            lhs,
            binop: BinOp::TildeEqual(_),
            rhs,
        } => {
            if is_nil(rhs) {
                name(lhs)
            } else if is_nil(lhs) {
                name(rhs)
            } else {
                None
            }
        }
        Expression::BinaryOperator {
            lhs,
            binop: BinOp::TwoEqual(_),
            rhs,
        } => {
            let is_text = |expression: &Expression| matches!(expression, Expression::String(_));

            if is_text(rhs) {
                type_of(lhs)
            } else if is_text(lhs) {
                type_of(rhs)
            } else {
                None
            }
        }
        _ => None,
    }
}

// The name `type(x)` reads, for an assertion that narrows the type of `x`.
fn type_of(expression: &Expression) -> Option<String> {
    let Expression::FunctionCall(call) = expression else {
        return None;
    };

    let Prefix::Name(callee) = call.prefix() else {
        return None;
    };

    let suffixes: Vec<&Suffix> = call.suffixes().collect();

    let [Suffix::Call(Call::AnonymousCall(arguments))] = suffixes.as_slice() else {
        return None;
    };

    let full_moon::ast::FunctionArgs::Parentheses { arguments, .. } = arguments.as_ref() else {
        return None;
    };

    let mut arguments = arguments.iter();

    match (arguments.next(), arguments.next()) {
        (Some(Expression::Var(Var::Name(name))), None) if callee.token().to_string() == "type" => {
            Some(name.token().to_string())
        }
        _ => None,
    }
}

// The name the method-call chain of a call statement starts from, as `item` in `item:open():write(data)`.
// Only `:` calls link the chain, so `item.open():write(data)` and `item.child:load()` read no name.
// An assertion still links a chain for the initialization rule, even though it joins no receiver group.
fn calls_on(call: &FunctionCall) -> Option<String> {
    let Prefix::Name(name) = call.prefix() else {
        return None;
    };

    let mut links = 0;

    for suffix in call.suffixes() {
        let Suffix::Call(Call::MethodCall(_)) = suffix else {
            return None;
        };

        links += 1;
    }

    let name = name.token().to_string();

    (links > 0 && name != "self").then_some(name)
}

// The names of a receiver that is a name and the fields after it, as `["self", "items"]` for `self.items`.
fn owner_path(prefix: &Prefix, suffixes: &[&Suffix]) -> Option<Vec<String>> {
    let Prefix::Name(root) = prefix else {
        return None;
    };

    let mut path = vec![root.token().to_string()];

    for suffix in suffixes {
        let Suffix::Index(Index::Dot { name, .. }) = suffix else {
            return None;
        };

        path.push(name.token().to_string());
    }

    Some(path)
}

// The operation of a statement: a method call, or an assignment to a field, a compound one included,
// with the path of what it operates on.
fn operation_path(statement: &Stmt) -> Option<Vec<String>> {
    match statement {
        Stmt::FunctionCall(call) => {
            let suffixes: Vec<&Suffix> = call.suffixes().collect();
            let (last, owner) = suffixes.split_last()?;

            matches!(last, Suffix::Call(Call::MethodCall(_)))
                .then(|| owner_path(call.prefix(), owner))
                .flatten()
        }
        Stmt::Assignment(assignment) => {
            let [Var::Expression(target)] =
                assignment.variables().iter().collect::<Vec<_>>().as_slice()
            else {
                return None;
            };

            field_owner(target)
        }
        Stmt::CompoundAssignment(assignment) => match assignment.lhs() {
            Var::Expression(target) => field_owner(target),
            _ => None,
        },
        _ => None,
    }
}

fn field_owner(target: &VarExpression) -> Option<Vec<String>> {
    let suffixes: Vec<&Suffix> = target.suffixes().collect();
    let (last, owner) = suffixes.split_last()?;

    matches!(last, Suffix::Index(_))
        .then(|| owner_path(target.prefix(), owner))
        .flatten()
}

// The group of an operation on a selected receiver, read from its path after `self`:
// the first name of the path, or the whole path where `receiver-comparison` is `path`.
fn receiver(statement: &Stmt, options: &Options) -> Option<u64> {
    let mut path = operation_path(statement)?;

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

#[cfg(test)]
mod tests {
    use stanza_core::Options;
    use stanza_core::model::Facts;
    use stanza_core::options::{ReceiverComparison, ReceiverRoots};

    use super::{read_facts, read_last_facts};

    fn facts_of(statement: &str, options: &Options) -> Facts {
        let ast = full_moon::parse_fallible(statement, crate::all_dialects()).into_ast();

        match ast.nodes().stmts().next() {
            Some(statement) => read_facts(statement, options),
            None => match ast.nodes().last_stmt() {
                Some(last) => read_last_facts(last, options),
                None => Facts::default(),
            },
        }
    }

    fn facts(statement: &str) -> Facts {
        facts_of(statement, &Options::default())
    }

    #[test]
    fn a_local_binds_its_names_and_reads_its_values() {
        let found = facts("local a, b = f(x), t.y[i]");

        assert_eq!(found.binds, ["a", "b"]);
        assert_eq!(found.reads, ["f", "i", "t", "x"]);
        assert_eq!(found.initialized_local_name, None);

        let found = facts("local total = sum(items)");

        assert_eq!(found.initialized_local_name.as_deref(), Some("total"));
        assert!(found.value_is_call);
        assert_eq!(found.seeds, None);
    }

    #[test]
    fn a_member_a_method_a_key_and_a_parameter_are_no_names_read() {
        let found = facts("local a = obj.field:method({ key = 1 }, function(p) return p + q end)");

        assert_eq!(found.reads, ["obj", "q"]);

        let found = facts("local b = map(xs, function(a) return a end)");

        assert_eq!(found.reads, ["map", "xs"]);

        let declares = |inner: &str| facts(&format!("local cb = function() {inner} end")).reads;

        assert!(declares("local x = 2 return x").is_empty());
        assert!(declares("for x = 1, 3 do print(x) end").contains(&"print".to_owned()));
        assert!(!declares("for x = 1, 3 do print(x) end").contains(&"x".to_owned()));
        assert!(!declares("for _, x in pairs(t) do print(x) end").contains(&"x".to_owned()));
        assert!(declares("local function x() end return x").is_empty());
        assert_eq!(declares("print(x) local x = 2 return x"), ["print", "x"]);
        assert_eq!(declares("local x = x"), ["x"]);
        assert_eq!(declares("do local x = 1 end return x"), ["x"]);

        // A function in the header of a loop takes none of the loop's variables.
        assert_eq!(
            declares("for _, x in ipairs(filter(function(y) return y end)) do use(x) end"),
            ["filter", "ipairs", "use"]
        );
        assert_eq!(
            declares("for x = 1, (function() return 3 end)() do use(x) end"),
            ["use"]
        );

        // The `until` of a `repeat` sees the locals of its body, and the scope ends after it.
        assert_eq!(declares("repeat local x = step() until x"), ["step"]);
        assert_eq!(
            declares("repeat local y = step() until y return y"),
            ["step", "y"]
        );

        // A method declared with `:` takes an implicit `self`, and a function declared with `.` does not.
        assert!(declares("local o = {} function o:m() return self end return o").is_empty());
        assert_eq!(
            declares("local o = {} function o.f() return self end return o"),
            ["self"]
        );
    }

    #[test]
    fn a_value_that_reads_only_callees_seeds_its_name() {
        assert_eq!(facts("local t = {}").seeds.as_deref(), Some("t"));
        assert_eq!(facts("local n = 0").seeds.as_deref(), Some("n"));
        assert_eq!(
            facts("local t = setmetatable({}, {})").seeds.as_deref(),
            Some("t")
        );
        assert_eq!(facts("local t = setmetatable({}, mt)").seeds, None);
        assert_eq!(facts("total = 0").seeds.as_deref(), Some("total"));
        assert_eq!(facts("local args = {...}").seeds, None);
        assert_eq!(facts("local n = select(\"#\", ...)").seeds, None);
        assert_eq!(
            facts("local f = function(...) return ... end")
                .seeds
                .as_deref(),
            Some("f")
        );
    }

    #[test]
    fn an_assignment_binds_plain_names_only() {
        assert_eq!(facts("a, t.x = 1, 2").binds, ["a"]);
        assert_eq!(facts("t[i] = v").binds, Vec::<String>::new());
        assert_eq!(facts("t[i] = v").reads, ["v"]);
    }

    #[test]
    fn a_loop_builds_what_it_assigns_or_inserts_into() {
        let found = facts(
            "for _, x in ipairs(xs) do\n  list[#list + 1] = x\n  total = total + x\n  table.insert(seen, x)\n  t.n = 1\n  local function g() other = 1 end\nend",
        );

        assert_eq!(found.builds, ["list", "seen", "total"]);
    }

    #[test]
    fn a_name_the_loop_declares_is_its_own() {
        let builds = |statement: &str| facts(statement).builds;

        assert!(builds("for _, v in ipairs(xs) do v = v + 1 end").is_empty());
        assert!(builds("for i = 1, 3 do i = i + 1 end").is_empty());
        assert!(builds("while go() do local t = {} t[1] = 1 end").is_empty());
        assert!(builds("while go() do local function f() end f = nil end").is_empty());
        assert!(builds("while go() do for _, t in ipairs(xs) do t[1] = 1 end end").is_empty());
        assert!(builds("while go() do do local t = {} end end").is_empty());
        assert!(
            builds("while go() do if x then local t = {} table.insert(t, 1) end end").is_empty()
        );

        // A build above the inner `local`, or beside the block that declares it, builds the outer name.
        assert_eq!(builds("while go() do t[1] = 1 local t = {} end"), ["t"]);
        assert_eq!(
            builds("while go() do if x then local t = {} end t[1] = 1 end"),
            ["t"]
        );
        assert_eq!(
            builds("repeat total = total + 1 local total = 0 until total"),
            ["total"]
        );
    }

    #[test]
    fn a_guard_and_a_return_read_their_names() {
        assert_eq!(facts("if not x then return end").reads, ["x"]);
        assert_eq!(facts("return a + b.c").reads, ["a", "b"]);
    }

    #[test]
    fn an_assertion_reads_only_the_name_it_narrows() {
        assert_eq!(facts("assert(x)").reads, ["x"]);
        assert_eq!(facts("assert(x ~= nil, \"no x\")").reads, ["x"]);
        assert_eq!(facts("assert(nil ~= x)").reads, ["x"]);
        assert_eq!(facts("assert(type(x) == \"string\")").reads, ["x"]);
        assert_eq!(facts("assert(\"table\" == type(x), \"no x\")").reads, ["x"]);
        assert!(facts("assert(x)").narrowing);
        assert!(facts("assert(x == 1)").reads.is_empty());
        assert!(!facts("assert(x == 1)").narrowing);
        assert!(facts("assert(#x > 0)").reads.is_empty());
        assert!(facts("assert(type(x) == y)").reads.is_empty());
        assert!(facts("assert(kind(x) == \"string\")").reads.is_empty());
        assert!(facts("assert.is_true(x)").reads.is_empty());
    }

    #[test]
    fn a_method_call_on_a_name_is_made_on_that_name() {
        assert_eq!(facts("item:load()").calls_on.as_deref(), Some("item"));
        assert_eq!(facts("item.child:load()").calls_on, None);
        assert_eq!(facts("self:load()").calls_on, None);
        assert_eq!(facts("load(item)").calls_on, None);
        assert_eq!(
            facts("item:open():write(data)").calls_on.as_deref(),
            Some("item")
        );
        assert_eq!(facts("item.open():write(data)").calls_on, None);
        assert_eq!(facts("item:open().file:write(data)").calls_on, None);
        assert_eq!(facts("item:list()[1]:load()").calls_on, None);
        assert_eq!(facts("self:open():write(data)").calls_on, None);
    }

    #[test]
    fn an_operation_on_a_selected_receiver_has_a_group() {
        let all = Options {
            receiver_roots: ReceiverRoots::All,
            ..Options::default()
        };

        assert!(facts_of("assert:check(x)", &all).receiver.is_none());
        assert!(facts_of("assert.is_true(x)", &all).receiver.is_none());
        assert!(facts_of("assert.deep:check(x)", &all).receiver.is_none());
        assert!(facts_of("logger:check(x)", &all).receiver.is_some());
        assert!(facts("self.items:push(1)").receiver.is_none());
        assert!(facts_of("self.items:push(1)", &all).receiver.is_some());
        assert_eq!(
            facts_of("self.items:push(1)", &all).receiver,
            facts_of("items.count = 1", &all).receiver
        );
        assert_eq!(
            facts_of("items.count += 1", &all).receiver,
            facts_of("items.count = 1", &all).receiver
        );
        assert!(facts_of("count += 1", &all).receiver.is_none());
        assert!(facts_of("push(1)", &all).receiver.is_none());

        let by_path = Options {
            receiver_roots: ReceiverRoots::All,
            receiver_comparison: ReceiverComparison::Path,
            ..Options::default()
        };

        assert_eq!(
            facts_of("item:load()", &all).receiver,
            facts_of("item.child:load()", &all).receiver
        );
        assert_ne!(
            facts_of("item:load()", &by_path).receiver,
            facts_of("item.child:load()", &by_path).receiver
        );
        assert_eq!(
            facts_of("self.item.child:load()", &by_path).receiver,
            facts_of("item.child.n = 1", &by_path).receiver
        );
    }
}
