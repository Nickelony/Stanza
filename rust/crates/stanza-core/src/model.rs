//! The facts the rules read: units, the gaps between them and the containers that hold them.
//!
//! This ports `analysis/model.py` of Python Stanza. Everything refers to everything else by index, so the
//! model owns no syntax node and needs no lifetime. Lines are counted from 0, as `Vec` indexes are.
//! A language's reader fills the model from its own syntax tree, and the rules of that language read it.

use std::ops::Range;

use crate::options::{RegionPadding, ReturnGaps};
use crate::source::LineClass;

/// The kinds of container a file holds.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum ContainerKind {
    /// The items of a Rust file.
    Module,
    /// The items of a Rust `mod`, `impl`, `trait` or `extern` block.
    Items,
    /// The statements of a body: a Rust braced block, or a Lua chunk or block.
    Block,
    /// The line of an opening brace, or of the keyword that opens a block, and the first unit below it,
    /// or the first comment below it when comments stand above that unit in Lua.
    Header,
    /// The last unit of a block and the line of its closing brace or keyword,
    /// or the last unit of a Rust file and the first line of the last comment below it.
    Footer,
    /// The outer doc comments of one item, field or variant, the attributes of a node, and the rest of it below them,
    /// or the Lua doc comments of a statement or field, with the `-- stylua: ignore` comments that open or close a block around it.
    Attached,
    /// The arguments of a Rust call, or the arguments in the parentheses of a Lua call.
    Arguments,
    /// The parameters of a Rust function or closure.
    Parameters,
    /// The elements of a Rust array, or the fields of a Lua table constructor.
    Elements,
    /// The fields of a Rust struct literal.
    Fields,
    /// The arms of a Rust `match`.
    Arms,
    /// The fields of a Rust `struct` or `union` declaration, or of a variant with named fields.
    FieldDeclarations,
    /// The variants of a Rust `enum`.
    Variants,
    /// The header of a file and the first unit below it.
    FileHeader,
}

impl ContainerKind {
    /// Tells whether the units are statements or items, which the separating rules judge.
    #[must_use]
    pub fn holds_siblings(self) -> bool {
        matches!(self, Self::Module | Self::Items | Self::Block)
    }
}

/// What a unit is, as far as a rule needs to know.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum UnitKind {
    /// A statement that declares a name: a Rust `let`, or a Lua `local` that is no import, no function and no `<close>`.
    Declaration,
    /// A Rust `let mut`, a kind apart from `let`.
    MutableDeclaration,
    /// A statement that calls a function, a method or a macro. The unit's `key` tells the callees apart.
    Call,
    /// A Rust `assert!` statement, or another macro whose name starts with `assert` or `debug_assert`,
    /// or a Lua call whose callee starts with the name `assert`.
    Assertion,
    /// A Rust statement that awaits a value.
    Await,
    /// A Rust or Lua assignment statement, compound operators included.
    Assignment,
    /// A Rust `return`, `break` or `continue` statement, or a Lua `return`, `break`, `goto` or `continue`.
    Jump,
    /// A Rust guard: a `let … else`, or an `if` with no `else` whose body only leaves the block.
    /// A Lua guard is an `if` with no `elseif` or `else` whose body is one jump or one `error(...)` call.
    Guard,
    /// A Rust `fn` item inside a block, or a Lua `local function` or a `local` of one name whose value is a function.
    Function,
    /// The expression that ends a Rust block and gives its value, the implicit return.
    Tail,
    /// A `// #region` comment that a `// #endregion` closes, or a Lua `--#region` comment that a `--#endregion` closes.
    RegionOpen,
    /// A `// #endregion` comment that closes a `// #region`, or a Lua `--#endregion` comment that closes a `--#region`.
    RegionClose,
    /// A Rust `use` or `extern crate` declaration, or, at the top level of a Lua file, a `local` whose every value is a `require` call
    /// or a statement that only calls `require`.
    Import,
    /// A Lua `local` with a `<close>` attribute, whose value is closed where its block ends:
    /// the counterpart of a C# `using` declaration.
    ToBeClosed,
    /// A Lua `-- stylua: ignore start` comment that a `-- stylua: ignore end` comment of the same block closes.
    SuppressionOpen,
    /// A Lua `-- stylua: ignore end` comment that closes a `-- stylua: ignore start` comment of the same block.
    SuppressionClose,
    /// A run of Rust outer doc comments, or of Lua `---` comments, with no blank line inside it.
    DocComment,
    /// A Rust outer attribute.
    Attribute,
    /// The line of a brace or keyword that opens or closes a block.
    Delimiter,
    /// The line of a Lua `until`, which StyLua keeps a blank line above.
    Until,
    /// Any other statement or item.
    Other,
}

/// One sibling of a container: a statement, an item, or the line of a brace.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Unit {
    pub kind: UnitKind,
    pub first_line: usize,
    pub last_line: usize,

    /// How many units of the same kind stand in an unbroken row with this one, itself included.
    /// Reading it once here keeps the rules that judge each gap linear.
    pub run_length: usize,

    /// What tells two units of one kind apart for a run, such as the callee of a call; 0 when the kind is enough.
    pub key: u64,
}

impl Unit {
    /// Tells whether the unit spans more than one line.
    #[must_use]
    pub fn is_multi_line(&self) -> bool {
        self.last_line > self.first_line
    }
}

/// A comment token on a comment line that travels with the unit below it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct LeadComment {
    pub line: usize,
    pub text: String,
}

/// The space between two neighboring units, read once so the rules see the same facts.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Gap {
    /// The line a blank line goes above: the first line of the comments that lead the next unit, or the unit itself.
    pub insert_line: usize,
    pub lead_comments: Vec<LeadComment>,

    /// True when any comment stands between the two units, a trailing comment on the first unit included.
    pub has_comment: bool,

    /// True when a blank line stands directly above the next unit and its leading comments.
    pub is_blank: bool,

    /// True when no blank line can stand here: the units share a line, or something that is no comment lies between them.
    pub is_joined: bool,

    /// The lines a rule that removes the gap deletes; empty when the gap holds anything but blank lines.
    /// A header or footer gap deletes the blank run beside the brace and keeps the blank lines beside a comment.
    pub blank_lines: Range<usize>,

    /// All but the last line of each run of two or more blank lines in the gap, which a rule that collapses blank lines deletes.
    /// Empty when no run holds two, or when something that is no comment lies in the gap.
    pub extra_blank_lines: Vec<Range<usize>>,
}

/// A list of sibling units, such as the body of a function, with the gaps between them.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Container {
    pub kind: ContainerKind,

    /// The range of `Model::units` that this container holds.
    pub units: Range<usize>,

    /// The range of `Model::gaps`. The gap at offset `n` lies between the units at offsets `n` and `n + 1`.
    pub gaps: Range<usize>,
}

/// Every container of a file, with the units and gaps they hold in flat lists.
#[derive(Debug, Default, Clone, PartialEq, Eq)]
pub struct Model {
    pub containers: Vec<Container>,
    pub units: Vec<Unit>,
    pub gaps: Vec<Gap>,

    /// The class of each line of the file, which a removal reads for the lines beside the units it takes.
    pub lines: Vec<LineClass>,

    /// The facts of each unit, at the index of the unit in `units`. A language that reads none leaves the list short.
    pub facts: Vec<Facts>,

    /// The `region-padding` of the run, which the reader copies from its options for `separate-region-markers`.
    pub region_padding: RegionPadding,
    pub return_gaps: ReturnGaps,

    /// The lines the formatter leaves as written and those no rule reads, such as an item marked `#[rustfmt::skip]`
    /// or the body of a Rust macro, whose blank lines a reset keeps.
    pub left_alone: Vec<Range<usize>>,
}

/// The optional return checks read dot-separated value paths. A method contributes its full path,
/// while only a call directly on a name gives a receiver for the longer stanza.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum ReturnGap {
    /// A return may read many names but return only one directly.
    Value {
        name: Option<String>,
        reads: Vec<String>,
    },
    Statement {
        reads: Vec<String>,
        receiver: Option<String>,
    },
}

/// What a statement binds, reads, seeds, builds and calls on, which the rules that keep a statement with its neighbor read.
/// The rule that separates the groups of a receiver reads the receiver.
/// A unit the reader finds none of these in has the empty value.
#[derive(Debug, Default, Clone, PartialEq, Eq)]
pub struct Facts {
    pub return_gap: Option<Box<ReturnGap>>,

    /// The names a binding gives: those of a `let` pattern, or the one name a plain `=` assigns.
    pub binds: Vec<String>,

    /// The names a statement reads as values: in the value of a `let`, the condition of a guard,
    /// the value of a jump or a tail, or the value of an assignment.
    pub reads: Vec<String>,

    /// The names of `reads` that the value of a binding reads outside any nested function or closure:
    /// the value of a `let` in Rust, and of a `local` or an assignment in Lua.
    /// The rule that keeps dependent bindings together reads them, as C#'s `ZA0061` does.
    pub direct_reads: Vec<String>,

    /// The name of a local variable that its declaration gives a value: a Rust `let` of one plain name without an `else`,
    /// or a Lua `local` of one name and one value. A Lua assignment sets none.
    pub initialized_local_name: Option<String>,

    /// True when the value of that local is a call, whether or not it is awaited or ends in `?`.
    pub value_is_call: bool,

    /// The name a binding of one plain name seeds with a value that reads no variable.
    pub seeds: Option<String>,

    /// The names the body of a loop builds: assigns, or grows through a method such as `push`.
    pub builds: Vec<String>,

    /// The name the method-call chain of a call statement starts from, as `item` in `item.open().write(data)`.
    pub calls_on: Option<String>,

    /// The group of an operation on a selected receiver, the same for every operation on a receiver that starts with the same name.
    pub receiver: Option<u64>,

    /// Whether an assertion narrows the name it reads, as Lua's `assert(x)` does, which makes it a check of a checked stanza.
    /// A Rust assertion narrows nothing.
    pub narrowing: bool,

    /// Whether a doc comment above the unit documents nothing, so the rules read it as a plain comment,
    /// as they do above a Rust node it does not document, which rustc's `unused_doc_comments` lint flags.
    pub doc_is_plain: bool,
}

static NO_FACTS: Facts = Facts {
    return_gap: None,
    binds: Vec::new(),
    reads: Vec::new(),
    direct_reads: Vec::new(),
    initialized_local_name: None,
    value_is_call: false,
    seeds: None,
    builds: Vec::new(),
    calls_on: None,
    receiver: None,
    narrowing: false,
    doc_is_plain: false,
};

impl Model {
    /// The facts of the unit at an index of `units`, or the empty value when the reader gave it none.
    #[must_use]
    pub fn facts(&self, index: usize) -> &Facts {
        self.facts.get(index).unwrap_or(&NO_FACTS)
    }
}
