//! Reads a Lua syntax tree into the units of its blocks, once, whatever number of rules are enabled.
//! `stanza-core` reads the gaps between the units.
//!
//! Every block with at least one statement is a container, whatever opens it: a chunk, `do`, `then`, `else`,
//! `repeat`, a function body or a loop. A paired `--#region` or `--#endregion` comment and a paired
//! `-- stylua: ignore start` or `-- stylua: ignore end` comment between its statements is a unit of the block too.
//! The fields of a table constructor and the arguments of a call in parentheses are containers of their own,
//! which only the rules about elements read. A long string is no container.
//! The reader skips the contents of a statement or field that StyLua leaves alone (see `skip`).
//!
//! A block that holds comments and no statement gets a footer container only, because StyLua removes the blank lines above
//! the closing keyword of such a block and keeps those below its opening keyword.
//! A block closed by `until` marks its closing line, because StyLua keeps a blank line above `until`.

use std::collections::{BTreeMap, BTreeSet};
use std::hash::{DefaultHasher, Hash, Hasher};
use std::ops::Range;

use full_moon::ast::{
    Ast, Block, Call, Do, Expression, FunctionArgs, FunctionBody, FunctionCall, GenericFor, If,
    Index, NumericFor, Prefix, Repeat, Stmt, Suffix, TableConstructor, Var, While,
};
use full_moon::node::Node;
use full_moon::tokenizer::{TokenReference, TokenType};
use full_moon::visitors::Visitor;
use stanza_core::Options;
use stanza_core::model::{ContainerKind, Facts, Model, Unit, UnitKind};
use stanza_core::read::{
    add_attached_siblings, add_comment_only_footer, add_edges, add_file_footer, add_file_top,
    add_run_gap, add_siblings, plain_header, set_run_lengths,
};
use stanza_core::source::{LineClass, Source};

use crate::facts::{is_assertion, read_facts, read_last_facts};
use crate::regions::{Marker, read_markers};
use crate::skip::{Skipper, Verdict, region_toggle};
use crate::source::{token_references, tokens_of};

/// The key of the line that closes a block with `elseif` or `else`, which continues the `if` statement. Any other closing line has key 0.
pub const CLAUSE_KEY: u64 = 1;

/// Reads every container of a file that holds at least two units, with the gaps between its units.
/// A block also gets a header container and a footer container, for the lines that open and close it.
#[must_use]
pub fn read_model(source: &Source, ast: &Ast) -> Model {
    read_model_and_markers(source, ast).0
}

/// Reads the model as `read_model` does, and the region markers the rules act on.
///
/// A pair of markers is a region only when both markers are units of a block. A marker inside a table constructor,
/// between the doc comments of a statement and the statement, or in a block of comments, is no unit,
/// so neither it nor its partner pairs, and no rule pads or removes them.
#[must_use]
pub fn read_model_and_markers(source: &Source, ast: &Ast) -> (Model, Vec<Marker>) {
    read_model_and_markers_with(source, ast, &Options::default())
}

/// Reads the model and the markers as `read_model_and_markers` does, with the options of a run,
/// which choose the receivers the receiver rules group.
#[must_use]
pub fn read_model_and_markers_with(
    source: &Source,
    ast: &Ast,
    options: &Options,
) -> (Model, Vec<Marker>) {
    let mut markers = read_markers(source);
    let model = read_with_markers(source, ast, &markers, options);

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
        (read_with_markers(source, ast, &markers, options), markers)
    } else {
        (model, markers)
    }
}

fn read_with_markers(source: &Source, ast: &Ast, markers: &[Marker], options: &Options) -> Model {
    // The byte range of every token in order, the end of the file last.
    // The sort matters: full-moon lists the tokens of a Luau type annotation out of order.
    let mut suppressions = Vec::new();
    let mut tokens: Vec<Range<usize>> = token_references(ast)
        .inspect(|reference| read_suppressions(source, reference, &mut suppressions))
        .map(|reference| {
            let token = reference.token();
            token.start_position().bytes()..token.end_position().bytes()
        })
        .collect();

    tokens.sort_by_key(|token| token.start);
    suppressions.sort_by_key(|comment| comment.byte);

    let mut reader = Reader {
        source,
        tokens: &tokens,
        markers,
        options,
        suppressions,
        model: Model {
            lines: source.classes().to_vec(),
            region_padding: options.region_padding,
            return_gaps: options.return_gaps,
            ..Model::default()
        },
        left_alone: BTreeMap::new(),
        seen_chunk: false,
        chunk: None,
    };

    reader.visit_ast(ast);

    let chunk = reader.chunk.take();
    let mut model = reader.model;

    match chunk {
        Some(chunk) => {
            add_file_header(&mut model, source, &chunk);
            add_file_footer(&mut model, source, &chunk.units);
        }
        None => add_file_footer(&mut model, source, &[]),
    }

    model
}

struct Reader<'a> {
    source: &'a Source<'a>,
    tokens: &'a [Range<usize>],
    markers: &'a [Marker],

    // The options of the run, which the facts of a statement read.
    options: &'a Options,

    suppressions: Vec<Suppression>,
    model: Model,

    // Disjoint byte ranges keyed by their start. Each block or table records its ignored
    // statements or fields before the visitor reaches their descendants.
    left_alone: BTreeMap<usize, usize>,

    // The first block the visitor meets is the chunk, which no keyword opens or closes.
    seen_chunk: bool,
    chunk: Option<Chunk>,
}

// What the file header and the file footer read of the chunk.
struct Chunk {
    // The units of the chunk in line order, markers and suppression comments included.
    units: Vec<Unit>,

    // The first statement of the chunk, and the line its doc comments start on when it has any.
    first_statement: Unit,
    first_attached: Option<usize>,

    // The last line of the `---` comments above the first statement that a blank line parts from it: the doc comment of the file.
    file_doc: Option<usize>,
}

// A statement or field, its span and the verdict on its leading comments.
struct Statement {
    unit: Unit,
    bytes: Range<usize>,
    verdict: Verdict,
    facts: Facts,
}

// What a unit of a block is, beside its kind: a statement and what StyLua does with it, or a comment.
#[derive(Clone, Copy, PartialEq, Eq)]
enum Piece {
    Statement(Verdict),
    Comment,
}

impl Visitor for Reader<'_> {
    fn visit_block(&mut self, block: &Block) {
        let is_chunk = !std::mem::replace(&mut self.seen_chunk, true);

        let Some(start) = block.start_position() else {
            return;
        };

        if self.is_left_alone(start.bytes()) {
            return;
        }

        let statements = self.read_statements(block, is_chunk);

        let (Some(first), Some(last)) = (statements.first(), statements.last()) else {
            return;
        };

        let mut previous = Verdict::Format;
        for statement in &statements {
            self.protect(statement, previous);
            previous = statement.verdict;
        }

        let edges = if is_chunk {
            None
        } else {
            self.brace_lines(first.bytes.start, last.bytes.end)
        };

        let lines = match edges {
            Some((open, close, _, _)) => open + 1..close,
            None => 0..self.source.line_count(),
        };

        self.add_block(&statements, &lines, edges, is_chunk);
    }

    fn visit_do(&mut self, node: &Do) {
        self.read_empty_block(node.block(), node.end_token());
    }

    fn visit_while(&mut self, node: &While) {
        self.read_empty_block(node.block(), node.end_token());
    }

    fn visit_numeric_for(&mut self, node: &NumericFor) {
        self.read_empty_block(node.block(), node.end_token());
    }

    fn visit_generic_for(&mut self, node: &GenericFor) {
        self.read_empty_block(node.block(), node.end_token());
    }

    fn visit_repeat(&mut self, node: &Repeat) {
        self.read_empty_block(node.block(), node.until_token());
    }

    fn visit_function_body(&mut self, node: &FunctionBody) {
        self.read_empty_block(node.block(), node.end_token());
    }

    fn visit_if(&mut self, node: &If) {
        // Each block is closed by the keyword that starts the next branch, or by `end`.
        let mut branches = vec![node.block()];

        if let Some(else_ifs) = node.else_if() {
            branches.extend(else_ifs.iter().map(full_moon::ast::ElseIf::block));
        }

        let mut closers: Vec<&TokenReference> = node
            .else_if()
            .into_iter()
            .flatten()
            .map(full_moon::ast::ElseIf::else_if_token)
            .collect();

        if let (Some(else_token), Some(else_block)) = (node.else_token(), node.else_block()) {
            closers.push(else_token);
            branches.push(else_block);
        }

        closers.push(node.end_token());

        for (block, closer) in branches.into_iter().zip(closers) {
            self.read_empty_block(block, closer);
        }
    }

    // The fields of a table constructor, with the doc comments above each.
    fn visit_table_constructor(&mut self, node: &TableConstructor) {
        let (open, _) = node.braces().tokens();

        if self.is_left_alone(open.token().start_position().bytes()) {
            return;
        }

        let mut floor = self.source.line_of(open.token().end_position().bytes()) + 1;
        let mut units = Vec::new();
        let mut attached = Vec::new();

        let mut skipper = Skipper::default();
        let mut previous = Verdict::Format;
        for field in node.fields() {
            let Some(item) = self.read_statement(
                field,
                None,
                (UnitKind::Other, 0),
                &mut skipper,
                Facts::default(),
            ) else {
                continue;
            };
            let unit = item.unit;
            self.protect(&item, previous);
            let inside = previous == Verdict::InRegion && item.verdict == Verdict::InRegion;
            previous = item.verdict;

            // Split the list where the gap between two fields belongs to an ignored range.
            if inside {
                add_attached_siblings(
                    &mut self.model,
                    self.source,
                    std::mem::take(&mut units),
                    ContainerKind::Elements,
                    &attached,
                );
                attached.clear();
            }
            let docs = doc_runs(self.source, floor, unit.first_line);

            if !inside && let Some(top) = docs.first() {
                attached.push((top.start, unit.first_line));
                self.add_attached(&docs, unit, None, None);
            }

            floor = unit.last_line + 1;
            units.push(unit);
        }

        add_attached_siblings(
            &mut self.model,
            self.source,
            units,
            ContainerKind::Elements,
            &attached,
        );
    }

    // The arguments of a call in parentheses. A call with a table or a string as its argument has no list.
    fn visit_function_args(&mut self, node: &FunctionArgs) {
        let FunctionArgs::Parentheses {
            parentheses,
            arguments,
        } = node
        else {
            return;
        };

        let (open, _) = parentheses.tokens();

        if self.is_left_alone(open.token().start_position().bytes()) {
            return;
        }

        let units = arguments
            .iter()
            .filter_map(|argument| self.span(argument))
            .collect();

        add_siblings(
            &mut self.model,
            self.source,
            units,
            ContainerKind::Arguments,
        );
    }
}

impl Reader<'_> {
    fn is_left_alone(&self, byte: usize) -> bool {
        self.left_alone
            .range(..=byte)
            .next_back()
            .is_some_and(|(_, &end)| byte < end)
    }

    fn protect(&mut self, item: &Statement, previous: Verdict) {
        if !item.verdict.is_left_alone() {
            return;
        }

        self.left_alone.insert(item.bytes.start, item.bytes.end);
        let lines = item.unit.first_line..item.unit.last_line + 1;
        let joins = previous == Verdict::InRegion && item.verdict == Verdict::InRegion;
        match self.model.left_alone.last_mut() {
            Some(last) if joins => last.end = lines.end,
            _ => self.model.left_alone.push(lines),
        }
    }

    // A block with no statement and at least one comment line: only the gap above its closing keyword is read.
    // The token just before the closing keyword is the one that opens the block.
    fn read_empty_block(&mut self, block: &Block, closer: &TokenReference) {
        if block.start_position().is_some() {
            return;
        }

        let close = closer.token().start_position().bytes();

        if self.is_left_alone(close) {
            return;
        }

        let Some(before) = self
            .tokens
            .partition_point(|token| token.start < close)
            .checked_sub(1)
        else {
            return;
        };

        let open = self
            .source
            .line_of(self.tokens[before].end.saturating_sub(1));

        let kind = if closer.token().to_string() == "until" {
            UnitKind::Until
        } else {
            UnitKind::Delimiter
        };

        let close_line = self.source.line_of(close);

        add_comment_only_footer(&mut self.model, self.source, open, close_line, kind);
    }

    fn read_statements(&self, block: &Block, is_chunk: bool) -> Vec<Statement> {
        let mut skipper = Skipper::default();
        let mut statements = Vec::new();

        for (statement, semicolon) in block.stmts_with_semicolon() {
            let (kind, key) = classify(statement, is_chunk);

            if let Some(mut item) = self.read_statement(
                statement,
                semicolon.as_ref(),
                (kind, key),
                &mut skipper,
                read_facts(statement, self.options),
            ) {
                if self.options.return_gaps != stanza_core::ReturnGaps::Multiline
                    && !item.unit.is_multi_line()
                {
                    item.facts.return_gap = Some(Box::new(crate::facts::return_gap(statement)));
                }
                statements.push(item);
            }
        }

        if let Some((last, semicolon)) = block.last_stmt_with_semicolon() {
            // A `return`, `break` or `continue` ends the block, and leaves it.
            statements.extend(self.read_statement(
                last,
                semicolon.as_ref(),
                (UnitKind::Jump, 0),
                &mut skipper,
                read_last_facts(last, self.options),
            ));
        }

        statements
    }

    fn read_statement(
        &self,
        node: &impl Node,
        semicolon: Option<&TokenReference>,
        (kind, key): (UnitKind, u64),
        skipper: &mut Skipper,
        facts: Facts,
    ) -> Option<Statement> {
        let start = node.start_position()?.bytes();

        // full-moon lists the tokens of a Luau type annotation out of order, braces first, so `end_position`
        // can stop short of a closing brace. The end of a statement is the furthest end of any of its tokens.
        let end = tokens_of(node)
            .into_iter()
            .chain(semicolon)
            .map(|reference| reference.token().end_position().bytes())
            .max()?;

        // The first token carries the comments that lead a statement or field.
        let (leading, _) = node.surrounding_trivia();

        let comments = leading.iter().filter_map(|token| match token.token_type() {
            TokenType::SingleLineComment { comment }
            | TokenType::MultiLineComment { comment, .. } => Some(comment.as_str()),
            _ => None,
        });

        let verdict = skipper.judge(comments);

        Some(Statement {
            unit: Unit {
                kind,
                first_line: self.source.line_of(start),
                last_line: self.source.line_of(end.saturating_sub(1)),
                run_length: 1,
                key,
            },
            bytes: start..end,
            verdict,
            facts,
        })
    }

    // An argument spans its first token through the furthest end of any of its tokens.
    fn span(&self, node: &impl Node) -> Option<Unit> {
        let start = node.start_position()?.bytes();
        let end = tokens_of(node)
            .into_iter()
            .map(|reference| reference.token().end_position().bytes())
            .max()?;

        Some(Unit {
            first_line: self.source.line_of(start),
            last_line: self.source.line_of(end.saturating_sub(1)),
            ..comment_unit(0, UnitKind::Other)
        })
    }

    // The units of a block, its containers, and the gaps beside the keywords that open and close it.
    fn add_block(
        &mut self,
        statements: &[Statement],
        lines: &Range<usize>,
        edges: Option<(usize, usize, UnitKind, u64)>,
        is_chunk: bool,
    ) {
        let statement_units: Vec<Unit> =
            statements.iter().map(|statement| statement.unit).collect();

        // The doc comments above each statement: the runs of `---` lines with only blank lines below them.
        // The doc comment of the file, which a blank line parts from the first statement, documents no statement.
        let mut docs: Vec<Vec<Range<usize>>> = Vec::new();
        let mut file_doc = None;
        let mut floor = lines.start;

        for (index, unit) in statement_units.iter().enumerate() {
            // The gap between ignored statements stays untouched, including the part below a doc comment.
            let inside = index > 0
                && statements[index - 1].verdict == Verdict::InRegion
                && statements[index].verdict == Verdict::InRegion;
            let mut runs = if inside {
                Vec::new()
            } else {
                doc_runs(self.source, floor, unit.first_line)
            };

            if is_chunk
                && index == 0
                && let Some(last) = runs.last()
                && last.end < unit.first_line
            {
                file_doc = Some(last.end - 1);
                runs.clear();
            }

            docs.push(runs);
            floor = unit.last_line + 1;
        }

        let attached: Vec<(usize, usize)> = docs
            .iter()
            .zip(&statement_units)
            .filter_map(|(runs, unit)| Some((runs.first()?.start, unit.first_line)))
            .collect();

        let SuppressionRanges { pairs, protected } = self.suppression_ranges(statements, lines);
        let mut units: Vec<(Unit, Piece, Facts)> = statements
            .iter()
            .map(|statement| {
                (
                    statement.unit,
                    Piece::Statement(statement.verdict),
                    statement.facts.clone(),
                )
            })
            .collect();

        for &(open, close) in &pairs {
            units.push((
                comment_unit(open, UnitKind::SuppressionOpen),
                Piece::Comment,
                Facts::default(),
            ));
            units.push((self.close_unit(close), Piece::Comment, Facts::default()));
        }

        // A marker inside a region that StyLua leaves alone stands where no gap is judged, so it is no unit.
        let in_region = |line: usize| {
            let before = protected.partition_point(|range| range.start < line);
            before > 0 && line < protected[before - 1].end
        };

        for marker in stanza_core::regions::markers_in(self.markers, lines.clone()) {
            if marker.partner.is_some()
                && !in_unit(&statement_units, marker.line)
                && !in_region(marker.line)
                && !attached
                    .get(attached.partition_point(|&(_, rest)| rest <= marker.line))
                    .is_some_and(|&(first, _)| first < marker.line)
            {
                let kind = if marker.opens {
                    UnitKind::RegionOpen
                } else {
                    UnitKind::RegionClose
                };

                units.push((
                    comment_unit(marker.line, kind),
                    Piece::Comment,
                    Facts::default(),
                ));
            }
        }

        units.sort_by_key(|(unit, _, _)| unit.first_line);

        let mut facts = Vec::with_capacity(units.len());
        let (mut units, pieces): (Vec<Unit>, Vec<Piece>) = units
            .into_iter()
            .map(|(unit, piece, fact)| {
                facts.push(fact);
                (unit, piece)
            })
            .unzip();

        set_run_lengths(&mut units);
        self.add_segments(&units, &pieces, facts, &attached);

        // The doc comments of a statement, and the comments of a suppression block it opens or closes, travel with it.
        for (index, unit) in statement_units.iter().enumerate() {
            let above = index
                .checked_sub(1)
                .map(|before| statement_units[before].last_line);
            let opens = pairs
                .get(pairs.partition_point(|&(open, _)| above.is_some_and(|line| open <= line)))
                .filter(|&&(open, _)| open < unit.first_line)
                .map(|&(open, _)| open);

            let closes = pairs
                .get(pairs.partition_point(|&(_, close)| close <= unit.last_line))
                .filter(|&&(_, close)| {
                    statement_units
                        .get(index + 1)
                        .is_none_or(|after| close < after.first_line)
                })
                .map(|&(_, close)| close);

            self.add_attached(&docs[index], *unit, opens, closes);
        }

        if let Some((open, close, close_kind, close_key)) = edges {
            self.add_edges(&units, &attached, open, close, (close_kind, close_key));
        }

        if is_chunk {
            self.chunk = Some(Chunk {
                units,
                first_statement: statement_units[0],
                first_attached: docs[0].first().map(|run| run.start),
                file_doc,
            });
        }
    }

    // A range protects markers only when it holds a statement. Only paired line comments also give the padding rules units.
    fn suppression_ranges(
        &self,
        statements: &[Statement],
        lines: &Range<usize>,
    ) -> SuppressionRanges {
        let first = self
            .suppressions
            .partition_point(|comment| comment.line < lines.start);
        let mut ranges = SuppressionRanges::default();
        let mut open = None;

        for comment in &self.suppressions[first..] {
            if comment.line >= lines.end {
                break;
            }

            let next = statements.partition_point(|item| item.bytes.end <= comment.byte);
            if statements
                .get(next)
                .is_some_and(|item| item.bytes.contains(&comment.byte))
            {
                continue;
            }

            if comment.starts {
                open.get_or_insert((comment, next));
            } else if let Some((start, index)) = open.take()
                && index < next
            {
                ranges.protected.push(start.line..comment.line);
                if start.standalone && comment.standalone {
                    ranges.pairs.push((start.line, comment.line));
                }
            }
        }

        if let Some((start, index)) = open
            && index < statements.len()
        {
            ranges.protected.push(start.line..lines.end);
        }

        ranges
    }

    // The statements of a block form one container, except that StyLua keeps the gaps inside a `stylua: ignore` region,
    // so a region cuts the container: the gap above its first statement and below its last stay judged.
    // A paired start comment and the statement below it, and the statement above a paired end comment and that comment,
    // stand inside the region too, so the attached container of the statement judges those gaps.
    // The facts of a statement stand at the index of its unit, and a comment has none.
    fn add_segments(
        &mut self,
        units: &[Unit],
        pieces: &[Piece],
        mut facts: Vec<Facts>,
        attached: &[(usize, usize)],
    ) {
        let inside = |index: usize, comment: UnitKind| match pieces[index] {
            Piece::Statement(verdict) => verdict == Verdict::InRegion,
            Piece::Comment => units[index].kind == comment,
        };

        let mut start = 0;

        for index in 0..units.len() {
            let cut_after = index + 1 < units.len()
                && inside(index, UnitKind::SuppressionOpen)
                && inside(index + 1, UnitKind::SuppressionClose);

            if cut_after || index + 1 == units.len() {
                let first = self.model.units.len();

                add_attached_siblings(
                    &mut self.model,
                    self.source,
                    units[start..=index].to_vec(),
                    ContainerKind::Block,
                    attached,
                );

                if self.model.units.len() > first {
                    self.model.facts.resize(first, Facts::default());
                    self.model
                        .facts
                        .extend(facts[start..=index].iter_mut().map(std::mem::take));
                }

                start = index + 1;
            }
        }
    }

    // The attached container of a statement or a field: the start comment of a suppression block it opens,
    // its doc comments, the rest of it, and the end comment of a suppression block it closes. Fewer than two pieces add nothing.
    fn add_attached(
        &mut self,
        docs: &[Range<usize>],
        rest: Unit,
        opens: Option<usize>,
        closes: Option<usize>,
    ) {
        let mut pieces: Vec<Unit> = Vec::new();

        pieces.extend(opens.map(|line| comment_unit(line, UnitKind::SuppressionOpen)));
        pieces.extend(docs.iter().map(|run| Unit {
            last_line: run.end - 1,
            ..comment_unit(run.start, UnitKind::DocComment)
        }));
        pieces.push(Unit {
            first_line: rest.first_line,
            last_line: rest.last_line,
            ..comment_unit(0, UnitKind::Other)
        });
        pieces.extend(closes.map(|line| self.close_unit(line)));

        add_siblings(
            &mut self.model,
            self.source,
            pieces,
            ContainerKind::Attached,
        );
    }

    // The end comment of a suppression block, with the unpaired end comments directly below it, which StyLua reads as nothing,
    // so a blank line another rule writes below the block goes below them all.
    fn close_unit(&self, close: usize) -> Unit {
        let mut last = close;
        let first = self
            .suppressions
            .partition_point(|comment| comment.line <= close);
        for comment in &self.suppressions[first..] {
            if comment.line != last + 1 || comment.starts || !comment.standalone {
                break;
            }
            last += 1;
        }

        Unit {
            last_line: last,
            ..comment_unit(close, UnitKind::SuppressionClose)
        }
    }

    // The header and footer containers of a block. Comments between the opening keyword and the first unit end the header at the first of them,
    // and the lines from that comment down to the unit, or to its doc comments, get a gap that only the rule that collapses blank lines reads.
    // The footer reads the same way from the last comment above the closing keyword, so both rules read a block in one pass.
    fn add_edges(
        &mut self,
        units: &[Unit],
        attached: &[(usize, usize)],
        open: usize,
        close: usize,
        (close_kind, close_key): (UnitKind, u64),
    ) {
        let (Some(&first), Some(&last)) = (units.first(), units.last()) else {
            return;
        };

        let top = (open + 1..first.first_line)
            .find(|&line| self.source.class(line) == LineClass::Comment)
            .map(|line| self.comment_at(line));

        let bottom = (last.last_line + 1..close)
            .rfind(|&line| self.source.class(line) == LineClass::Comment)
            .map(|line| self.comment_at(line));

        add_edges(
            &mut self.model,
            self.source,
            &[top.unwrap_or(first), bottom.unwrap_or(last)],
            open,
            close,
            close_kind,
        );

        // The footer is the last container `add_edges` adds, and its closing line the last unit.
        if close_key != 0
            && let Some(footer) = self.model.containers.last()
            && footer.kind == ContainerKind::Footer
        {
            let index = footer.units.end - 1;

            self.model.units[index].key = close_key;
        }

        if let Some(top) = top {
            let end = attached
                .iter()
                .find(|&&(_, rest)| rest == first.first_line)
                .map_or(first.first_line, |&(start, _)| start);

            add_run_gap(&mut self.model, self.source, top, end);
        }

        if let Some(bottom) = bottom {
            add_run_gap(&mut self.model, self.source, last, bottom.first_line);
        }
    }

    // The comment whose lines hold a line, from the line it starts on to the line it ends on.
    fn comment_at(&self, line: usize) -> Unit {
        let span = self.source.comment_span(line);

        Unit {
            last_line: span.end - 1,
            ..comment_unit(span.start, UnitKind::Other)
        }
    }

    // The lines of the token before the first statement and of the token after the last, which open and close the block,
    // and the kind of the closing line: `until` is its own kind. The key of the closing line is `CLAUSE_KEY` for `elseif` and `else`.
    fn brace_lines(
        &self,
        first_start: usize,
        last_end: usize,
    ) -> Option<(usize, usize, UnitKind, u64)> {
        let before = self
            .tokens
            .partition_point(|token| token.start < first_start)
            .checked_sub(1)?;

        let after = self.tokens.partition_point(|token| token.start < last_end);
        let closer = self.tokens.get(after)?;

        let text = self.source.slice(closer.clone());

        let kind = if text == "until" {
            UnitKind::Until
        } else {
            UnitKind::Delimiter
        };

        let key = if matches!(text, "elseif" | "else") {
            CLAUSE_KEY
        } else {
            0
        };

        Some((
            self.source
                .line_of(self.tokens[before].end.saturating_sub(1)),
            self.source.line_of(closer.start),
            kind,
            key,
        ))
    }
}

fn comment_unit(line: usize, kind: UnitKind) -> Unit {
    Unit {
        kind,
        first_line: line,
        last_line: line,
        run_length: 1,
        key: 0,
    }
}

// Tells whether a line falls inside one of the units, which stand in line order.
fn in_unit(units: &[Unit], line: usize) -> bool {
    let after = units.partition_point(|unit| unit.first_line <= line);

    after > 0 && units[after - 1].last_line >= line
}

struct Suppression {
    byte: usize,
    line: usize,
    starts: bool,
    standalone: bool,
}

#[derive(Default)]
struct SuppressionRanges {
    protected: Vec<Range<usize>>,
    pairs: Vec<(usize, usize)>,
}

// Only leading trivia can change StyLua's state. Long comments can hold several directives.
fn read_suppressions(source: &Source, reference: &TokenReference, comments: &mut Vec<Suppression>) {
    for token in reference.leading_trivia() {
        let (body, line_comment) = match token.token_type() {
            TokenType::SingleLineComment { comment } => (comment, true),
            TokenType::MultiLineComment { comment, .. } => (comment, false),
            _ => continue,
        };

        for starts in body.lines().filter_map(region_toggle) {
            let byte = token.start_position().bytes();
            let line = source.line_of(byte);
            comments.push(Suppression {
                byte,
                line,
                starts,
                standalone: line_comment && source.class(line) == LineClass::Comment,
            });
        }
    }
}

/// Tells whether a comment line is a doc comment: it opens with exactly `---`, as LuaLS and LDoc read it.
/// A `----` banner is a plain comment. A `---@meta` line marks the file, and a `---@cast` or `---@diagnostic` line
/// directs the checker at its own place, so neither documents a statement.
#[must_use]
pub fn is_doc_comment(text: &str) -> bool {
    text.starts_with("---")
        && !text.starts_with("----")
        && !["meta", "cast", "diagnostic"]
            .iter()
            .any(|name| has_tag(text, name))
}

/// Tells whether a comment line is `---@meta`, which marks a file of LuaLS definitions.
#[must_use]
pub fn is_meta(text: &str) -> bool {
    has_tag(text, "meta")
}

/// Tells whether a comment directs a tool at its own place or at the line below it: a `stanza:`, `stylua:`, `selene:` or `luacheck:` comment,
/// or a `---@cast` or `---@diagnostic` line.
#[must_use]
pub fn is_directive(text: &str) -> bool {
    let body = text.trim_start_matches('-').trim_start();

    ["stanza:", "stylua:", "selene:", "luacheck:"]
        .iter()
        .any(|tool| body.starts_with(tool))
        || has_tag(text, "cast")
        || has_tag(text, "diagnostic")
}

// Whether a `---` line opens with the LuaLS tag `@name`.
fn has_tag(text: &str, name: &str) -> bool {
    text.strip_prefix("---")
        .map(str::trim_start)
        .and_then(|rest| rest.strip_prefix('@'))
        .and_then(|rest| rest.strip_prefix(name))
        .is_some_and(|rest| {
            rest.is_empty() || !rest.starts_with(|c: char| c.is_alphanumeric() || c == '_')
        })
}

// Whether a run of doc comment lines defines a type, which stands on its own when a blank line parts it from the statement below.
fn defines_type(source: &Source, run: &Range<usize>) -> bool {
    source.comments_in(run.clone()).iter().any(|comment| {
        ["class", "alias", "enum"]
            .iter()
            .any(|name| has_tag(&comment.text, name))
    })
}

fn is_doc_line(source: &Source, line: usize) -> bool {
    source.class(line) == LineClass::Comment
        && source
            .comments_in(line..line + 1)
            .iter()
            .any(|comment| is_doc_comment(&comment.text))
}

// The runs of doc comment lines above a line, down to `floor`, top to bottom, with only blank lines between them and below the last.
// A run that defines a type and that a blank line parts from the line below it stands on its own, as LuaLS binds it to nothing,
// so it ends the walk, and the runs above it are no doc comments of the line either.
fn doc_runs(source: &Source, floor: usize, first_line: usize) -> Vec<Range<usize>> {
    let mut runs = Vec::new();
    let mut line = first_line;

    while line > floor {
        let above = line - 1;

        if source.class(above) == LineClass::Blank {
            line = above;
        } else if is_doc_line(source, above) {
            let mut start = above;

            while start > floor && is_doc_line(source, start - 1) {
                start -= 1;
            }

            if source.class(line) == LineClass::Blank && defines_type(source, &(start..above + 1)) {
                break;
            }

            runs.push(start..above + 1);
            line = start;
        } else {
            break;
        }
    }

    runs.reverse();
    runs
}

// The header of a file is its shebang, its `---@meta` line and its doc comment, and, above a first import,
// the first run of plain comments below them. A region marker or a suppression comment above the first statement ends it.
fn add_file_header(model: &mut Model, source: &Source, chunk: &Chunk) {
    let first = chunk.units[0];
    let limit = chunk
        .first_attached
        .unwrap_or(chunk.first_statement.first_line)
        .min(first.first_line);

    let mut end = (limit > 0 && source.line_text(0).starts_with("#!")).then_some(0);

    for comment in source.comments_in(0..limit) {
        if source.class(comment.first_line) == LineClass::Comment && is_meta(&comment.text) {
            end = Some(comment.first_line);
        }
    }

    if let Some(doc) = chunk.file_doc.filter(|&doc| doc < limit) {
        end = Some(end.map_or(doc, |end| end.max(doc)));
    }

    // A doc comment that opens the file and that a blank line parts from what follows is the doc comment of the file,
    // even when plain comments stand between it and the first statement.
    let start = end.map_or(0, |line| line + 1);
    if let Some(first_doc) = (start..limit).find(|&line| source.class(line) != LineClass::Blank)
        && is_doc_line(source, first_doc)
    {
        let last_doc = (first_doc..limit)
            .take_while(|&line| is_doc_line(source, line))
            .last()
            .unwrap_or(first_doc);

        if last_doc + 1 < limit
            && source.class(last_doc + 1) == LineClass::Blank
            && !defines_type(source, &(first_doc..last_doc + 1))
        {
            end = Some(last_doc);
        }
    }

    // The first unit is the first statement unless a region marker or a suppression comment stands above it,
    // which ends the header above itself. A comment that directs a tool at the statement below it ends the header too.
    let opens_with_statement = first.first_line == chunk.first_statement.first_line;

    if chunk.first_statement.kind == UnitKind::Import {
        let start = end.map_or(0, |line| line + 1);
        let run = plain_header(source, start..limit, |text| {
            !is_doc_comment(text) && !is_directive(text)
        });

        if !run.is_empty() {
            end = Some(run.end - 1);
        }
    }

    // With no header, the text above the first unit gets the gap only the collapsing rule reads.
    let Some(end) = end else {
        add_file_top(model, source, limit);

        return;
    };

    let header = Unit {
        last_line: end,
        ..comment_unit(0, UnitKind::Other)
    };

    let attached: Vec<(usize, usize)> = chunk
        .first_attached
        .filter(|_| opens_with_statement)
        .map(|start| (start, first.first_line))
        .into_iter()
        .collect();

    add_attached_siblings(
        model,
        source,
        vec![header, first],
        ContainerKind::FileHeader,
        &attached,
    );
}

// The kind of a statement, and the key that tells two of one kind apart.
// An import is one only at the top level of the file, because the import section is the file's.
fn classify(statement: &Stmt, is_chunk: bool) -> (UnitKind, u64) {
    match statement {
        Stmt::LocalAssignment(local) => {
            let closes = local
                .attributes()
                .flatten()
                .any(|attribute| attribute.name().token().to_string() == "close");

            let values: Vec<&Expression> = local.expressions().iter().collect();

            if closes {
                (UnitKind::ToBeClosed, 0)
            } else if is_chunk && !values.is_empty() && values.iter().all(|value| is_require(value))
            {
                (UnitKind::Import, 0)
            } else if local.names().len() == 1
                && matches!(values.as_slice(), [Expression::Function(_)])
            {
                (UnitKind::Function, 0)
            } else {
                (UnitKind::Declaration, 0)
            }
        }
        Stmt::LocalFunction(_) => (UnitKind::Function, 0),
        Stmt::FunctionCall(call) => classify_call(call, is_chunk),
        Stmt::Assignment(_) | Stmt::CompoundAssignment(_) => (UnitKind::Assignment, 0),
        Stmt::Goto(_) => (UnitKind::Jump, 0),
        Stmt::If(node) if is_guard(node) => (UnitKind::Guard, 0),
        _ => (UnitKind::Other, 0),
    }
}

// A guard is an `if` with no `elseif` or `else` whose body is one statement that leaves:
// a `return`, `break`, `continue` or `goto`, or an `error(...)` call, which is Lua's `throw`.
fn is_guard(node: &If) -> bool {
    if node.else_if().is_some_and(|branches| !branches.is_empty()) || node.else_block().is_some() {
        return false;
    }

    let body = node.block();
    let statements: Vec<&Stmt> = body.stmts().collect();

    match (statements.as_slice(), body.last_stmt()) {
        ([], Some(_)) => true,
        ([Stmt::Goto(_)], None) => true,
        ([Stmt::FunctionCall(call)], None) => {
            matches!(call.prefix(), Prefix::Name(name) if name.token().to_string() == "error")
                && call.suffixes().count() == 1
        }
        _ => false,
    }
}

// A call of `require` alone is an import at the top level, a call whose callee starts with `assert` is an assertion,
// and any other call is keyed by its callee.
fn classify_call(call: &FunctionCall, is_chunk: bool) -> (UnitKind, u64) {
    if is_chunk && is_require_call(call) {
        return (UnitKind::Import, 0);
    }

    if is_assertion(call) {
        return (UnitKind::Assertion, 0);
    }

    (UnitKind::Call, key_of(&callee(call)))
}

// `require(...)`, `require "x"` or `require { ... }`, called once and no more.
fn is_require_call(call: &FunctionCall) -> bool {
    let suffixes: Vec<&Suffix> = call.suffixes().collect();

    is_require_name(call.prefix())
        && matches!(suffixes.as_slice(), [Suffix::Call(Call::AnonymousCall(_))])
}

fn is_require_name(prefix: &Prefix) -> bool {
    matches!(prefix, Prefix::Name(name) if name.token().to_string() == "require")
}

// A value that is a `require` call, a field of one such as `require("x").y`, or one of those in parentheses or with a Luau type.
fn is_require(value: &Expression) -> bool {
    match value {
        Expression::FunctionCall(call) => is_require_call(call),
        Expression::Var(Var::Expression(expression)) => {
            let suffixes: Vec<&Suffix> = expression.suffixes().collect();

            is_require_name(expression.prefix())
                && matches!(
                    suffixes.split_first(),
                    Some((Suffix::Call(Call::AnonymousCall(_)), rest))
                        if !rest.is_empty() && rest.iter().all(|suffix| matches!(suffix, Suffix::Index(_)))
                )
        }
        Expression::Parentheses { expression, .. }
        | Expression::TypeAssertion { expression, .. } => is_require(expression),
        _ => false,
    }
}

// The path of a callee without the arguments of its calls or the keys of its brackets, so `t[a]:m(1)` and `t[b]:m(2)` read `t[]:m` both,
// and `a().b()` and `a.b()` stay two paths.
fn callee(call: &FunctionCall) -> String {
    let mut text = match call.prefix() {
        Prefix::Name(name) => name.token().to_string(),
        Prefix::Expression(expression) => compact(expression.as_ref()),
        _ => String::new(),
    };

    let suffixes: Vec<&Suffix> = call.suffixes().collect();

    for (index, suffix) in suffixes.iter().enumerate() {
        let is_last = index + 1 == suffixes.len();

        match suffix {
            Suffix::Index(Index::Dot { name, .. }) => {
                text.push('.');
                text.push_str(&name.token().to_string());
            }
            Suffix::Index(_) => text.push_str("[]"),
            Suffix::Call(Call::MethodCall(method)) => {
                text.push(':');
                text.push_str(&method.name().token().to_string());

                if !is_last {
                    text.push_str("()");
                }
            }
            Suffix::Call(_) if !is_last => text.push_str("()"),
            _ => {}
        }
    }

    text
}

// The text of a node with its whitespace and comments left out.
fn compact(node: &impl Node) -> String {
    tokens_of(node)
        .into_iter()
        .map(|reference| reference.token().to_string())
        .collect()
}

fn key_of(text: &str) -> u64 {
    let mut hasher = DefaultHasher::new();
    text.hash(&mut hasher);
    hasher.finish()
}

#[cfg(test)]
mod tests {
    use stanza_core::model::{ContainerKind, UnitKind};

    use super::{is_doc_comment, is_meta, read_model};
    use crate::source::read_source;

    #[test]
    fn the_facts_of_a_statement_stand_at_the_index_of_its_unit() {
        let text = "local a = 1
--#region Setup
local b = a
--#endregion
return b
";
        let ast = full_moon::parse_fallible(text, crate::all_dialects()).into_ast();
        let source = read_source(text, &ast);
        let model = read_model(&source, &ast);

        let block = model
            .containers
            .iter()
            .find(|container| container.kind == ContainerKind::Block)
            .expect("the chunk is a block");

        let read: Vec<(UnitKind, Vec<String>)> = block
            .units
            .clone()
            .map(|index| (model.units[index].kind, model.facts(index).binds.clone()))
            .collect();

        assert_eq!(
            read,
            [
                (UnitKind::Declaration, vec!["a".to_owned()]),
                (UnitKind::RegionOpen, vec![]),
                (UnitKind::Declaration, vec!["b".to_owned()]),
                (UnitKind::RegionClose, vec![]),
                (UnitKind::Jump, vec![]),
            ]
        );
        assert_eq!(model.facts(block.units.end - 1).reads, ["b"]);
    }

    #[test]
    fn a_doc_comment_opens_with_exactly_three_dashes() {
        assert!(is_doc_comment("--- Adds two numbers."));
        assert!(is_doc_comment("---@param a number"));
        assert!(is_doc_comment("---"));
        assert!(!is_doc_comment("---- A banner"));
        assert!(!is_doc_comment("-- A comment"));
        assert!(!is_doc_comment("---@meta"));
        assert!(!is_doc_comment("---@cast x string"));
        assert!(!is_doc_comment(
            "---@diagnostic disable-next-line: no-unknown"
        ));
        assert!(is_doc_comment("---@castle"));
    }

    #[test]
    fn a_meta_line_may_name_its_module() {
        assert!(is_meta("---@meta"));
        assert!(is_meta("--- @meta socket"));
        assert!(!is_meta("---@metatable"));
        assert!(!is_meta("-- @meta"));
    }
}
