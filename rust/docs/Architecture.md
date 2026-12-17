# Architecture

The `rust/` workspace holds Stanza for Rust and Stanza for Lua, which share a rule engine and a command line.
Gap rules change only blank lines.
[Region rules](#the-pass-loop) can also remove empty regions or rewrite closing marker comments.
Both ship user docs, under [`docs/rust`](../../docs/rust/Configuration.md) and [`docs/lua`](../../docs/lua/Configuration.md), and no release yet.
The [Rust workflow](../../.github/workflows/rust.yml) runs the [Rust gates](../../CONTRIBUTING.md#rust) for the workspace.
This page records how the code is built, so a contributor can add a rule.

## Crates

- `stanza-core` holds what a tool for any language calls:
  the model, the shape of a rule, the edits, the fix loop, the file walk and the command line. It knows no syntax tree.
- In `stanza-core`, `regions.rs` pairs region markers, `runs.rs` reads runs and stanzas,
  and `groups.rs` judges accumulators, initializations and receiver groups from the facts each language supplies.
- `stanza-rust` holds the `stanza-rs` command: the parser, the reader that finds the units of a file, and the rules.
- `stanza-lua` holds the `stanza-lua` command, built the same way for Lua and Luau.

Each language supplies functions to find edits and check what they change.
Its `Tool` value names the command, the extensions it reads and its rules.
These are plain functions and data, with no trait, because no rule needs a language registry or a plugin framework.

## Model

`stanza-rust` reads a file with `ra_ap_syntax`, rust-analyzer's syntax tree, which keeps every comment and whitespace token.
`stanza-lua` reads a file with `full_moon`, which keeps them as the trivia of each token.
The workspace pins each parser to an exact version, because a release of either may break the API.

`read.rs` of each language walks the tree and finds the units of each body.
`stanza-core` reads the gaps between them into the model of `model.rs`,
which mirrors `analysis/model.py` of [Python Stanza](../../py/docs/Architecture.md#shared-analysis):

- A **unit** is a statement or an item, or the line of a brace or keyword.
  It holds its first and last line and its kind, and no syntax node.
- A **gap** is the space between two neighboring units, with the facts the rules read:
  the lead comments, whether a blank line stands in it, and whether it is joined.
- A **container** is a list of sibling units. It holds ranges of the flat `units` and `gaps` lists of the `Model`, so nothing needs a lifetime.
- A **header** container holds the line that opens a body and the first unit below it.
  A **footer** container holds the last unit and the line that closes the body.
- A file whose last item or statement has comments below it gets a footer too, which ends on the first line of the last comment.
  Its gap has no blank lines to remove, so only `collapse-extra-blank-lines` reads it.
- A file with no item or statement gets such a footer from its first line of text to its last comment.
- A file with no header gets one from its first line of text to its first region marker, or to its first item or statement.
  It ends above the doc comments and attributes of the item, whose attached container judges the gap below them.
- A paired region marker is a unit of the body it stands in.
  A pair whose marker is no unit, such as one between an item's doc comment and the item, is no region.
- An **attached** container holds the outer doc comments and attributes of one Rust node, each a unit, and the rest of the node below them.
  In Lua it holds the doc comments of a statement or a field, and the comments of a `stylua: ignore` block it opens or closes.
- A Rust doc comment counts only where it documents an item, a field or a variant.
  Above a statement, an expression, a match arm, a macro call or an `extern` block it is a plain comment,
  and no attached container holds it.
- The model also keeps the class of each line, blank, comment or code, which a removal reads for the blank lines beside it.
- The **facts** of a statement of a block, or of an item, sit at the index of its unit.
  They hold the names it binds and reads, and the name a `let` binds and whether its value is a call.
- The facts also hold the name a statement seeds, the names a loop builds, the name a chain of method calls starts from
  and the group of an operation on a selected receiver.
  They also say whether a doc comment above the statement or item is a plain comment.
- `facts.rs` reads the facts.
  The rules that keep a statement with its neighbor ask for them, and so does `separate-receiver-groups`.

A comment directly above a unit travels with it, so a blank line goes above the comment.
A unit that starts on the last line of a comment that began on an earlier line is joined to the unit before it,
because a blank line there would land inside the comment.

The doc comments and attributes of a unit travel with it too: a gap between siblings ends above them,
so the blank lines below them belong to the attached container alone.

A closing region marker stays with the lines above it, so a blank line goes below a marker that is no unit, such as one between two fields.
A blank line above such a marker already sets the gap apart, and an unmatched marker is a plain comment.

A Rust macro body is a token tree. The reader builds no gaps inside it.
For the surrounding statement, `facts.rs` reads names in macro arguments and names a format string captures,
such as `count` in `println!("{count}")`.

## Lua

Every block with a statement is a container, whatever opens it: a chunk, `do`, `then`, `else`, `repeat`, a function body or a loop.
A table constructor and the parentheses of a call are containers of their fields and arguments, which hold no siblings,
so only the rules that judge a list read them. A long string or long comment is one token, so no rule reads inside it.

The kind of a statement is that of a C# statement where Lua has one.

- A `local` that holds only `require` calls at the top of the file, and a bare `require` there, are a `Use`.
- A `local` of one name and an anonymous function is a `Function`, as `local function` is.
- A `local` with `<close>` is a `ToBeClosed`, and a call whose callee starts with `assert` is an `Assertion`.
- Any other call is a `Call`, whose key is a hash of the path of its callee, such as `a.b` or `obj:m`.
- A statement that sets names, fields or indexes with `=`, or with a Luau compound operator, is an `Assignment`.
- A `return`, `break`, `goto` or Luau `continue` is a `Jump`.
- An `if` with no `elseif` or `else` whose body is one jump, or one `error(...)` call, is a `Guard`.

`regions.rs` of `stanza-core` reads the `--#region` and `--#endregion` markers and pairs them innermost first, as it reads the Rust markers.
Paired markers between statements are units of the block unless either falls inside a skipped statement or an ignored range.
A range can start or end in a long comment, and one with no end comment extends to the end of the block.

A doc comment is a run of `---` lines, and the reader puts the runs above a statement in its attached container,
up to a blank line below a run that defines a type, which LuaLS binds to nothing.

A `-- stylua: ignore start` and the next `-- stylua: ignore end` of one block are units too, when a statement stands between them.
The start comment sits in the attached container of the first statement of the block, and the end comment in that of the last.
The gaps immediately inside the paired line comments belong to `remove-suppression-block-padding`.
A blank line another rule writes below the block lands below the end comment.

A header ends at the first comment below the line that opens a block, and a footer starts at the last comment above the line that closes it.
The lines between that comment and the statement get a gap that only `collapse-extra-blank-lines` reads,
so the padding and the runs of a block settle in one pass.

The line that opens a block is the line of the token before its first statement, so a Luau return type is part of the header.
The line that closes it is the line of the token after its last statement: `end`, `else`, `elseif` or `until`.
The closing line of `else` and `elseif` carries the key `CLAUSE_KEY`, which `separate-clause-keywords` reads.

`full_moon` is the parser of StyLua, and the workspace pins the version StyLua 2.6.0 builds on.
Stanza enables `lua54`, `luajit` and `luau` to read Lua 5.1 to 5.4, LuaJIT and Luau together.
A file that fails is read again without Luau, then as Lua 5.1 and then as Luau, because two dialects can read one text in two ways.
[StyLua's build](../../docs/lua/Working-with-StyLua.md#detecting-the-formatter) determines which dialects it reads.

`full_moon` lists the tokens of a Luau type annotation out of order, so `end_position` can stop short of a closing brace.
The reader takes the end of a statement from the furthest token and sorts the tokens before it looks one up.

`skip.rs` decides StyLua's skip comments as StyLua does.
Each block and table starts with formatting on.
The reader records the byte ranges of ignored statements and fields before visiting their children,
so it skips the blocks and lists inside them. It records their lines for the reset.
Rules still judge the gaps outside an ignored range.

## The pass loop

For each rule pass, `engine.rs` parses the current text and builds a model to find edits.
`fix.rs` of `stanza-core` applies them with `edit.rs` and checks the result again, even after the last of `MAX_PASSES` passes.
The rules settle when that check finds nothing.

- An edit inserts one blank line above a line, deletes lines or rewrites a comment line, and it refers to the lines of the original text.
- Two edits that touch one line are an error, because each gap has one owner.
- Validation builds a separate model and compares tokens before and after the edits, ignoring whitespace.
  It reuses the result for the edited text as the starting point for the next validation.
- The comparison allows edits to region markers and rejects other token changes.
  A deletion must contain both markers of each region it removes.
- If the final rule pass reaches the limit with findings left, `fix` and `format` report the file and leave it unchanged.
  If only the [formatter disagrees](../../docs/rust/Working-with-rustfmt.md#the-format-command), `format` writes the rules' result.
- The parser reads the text with LF endings and without a byte order mark.
  Edits keep the mark. Each new blank line takes the ending of the line above it.
- Existing lines keep their endings. Deleting an unterminated last line removes the ending of the new last line too.
- A file with a syntax error is reported and left alone.

## How a rule plugs in

A rule is a `Rule` value in `rules/` of a language crate, which `rules.rs` of `stanza-core` shapes.
It holds a name, a message, a role, a level and a `claim` function that answers whether the rule wants one gap.
`ALL_RULES` lists the rules in owner order, so a gap goes to the first rule that claims it.

A claim that reads the blank lines above its gap, as `separate-jump-statements` does, asks `gap_takes_line` of the gaps above,
so a gap that a rule fills in the same pass counts as blank.
It asks `keeping_rule` too, so a blank gap that a `Keep` rule empties in the same pass counts as tight.
The session gives a gap to the rule `separating_rule` finds, so both read one answer.

A `Keep` rule that reads other gaps does so through these helpers of `runs.rs`, so the text settles in one pass in any table order:

- `joins_sections` reads only the blank lines a run already holds, which its own removals never undo.
- `stands_alone` asks the gap above the unit, as `separate-jump-statements` does, and asks nothing below.
- `separator_asks` asks the `Separate` claims directly, and no `Keep` claim, so a rule that leaves a gap another rule wants never calls itself.
  `keep-statement-runs-together` and `keep-member-runs-together` use it with `joins_sections`.

| Role | Owns | Writes |
| --- | --- | --- |
| `Separate` | A gap with no blank line, and no joined gap. | One blank line above the next unit and its lead comments. |
| `Keep` | A gap that holds blank lines. | A deletion of those lines. |
| `Gather` | A gap that holds blank lines, that no `Keep` rule takes and that no `Separate` rule would write back. | A deletion of those lines. |
| `Remove` | A gap with no comment and no code, such as the one inside an empty region. | A deletion of both units, the gap and the blank lines beside them. |
| `Collapse` | A gap with a run of two or more blank lines that no `Keep` or `Gather` rule takes. | A deletion of all but the last line of each run. |

A pair of units of the same kinds around the units a `Remove` rule takes, with no comment or code between, goes in the same deletion,
so nested empty regions go in one pass.

A removal takes the blank lines directly below its units when a blank line, the opening brace or the start of the file stands directly above them,
whatever stands below those lines.
It takes the blank lines above them when they end the file, or when only other removals stand below them, so none stays.
With a comment directly above the units, the blank lines below them stay, as they would for a hand that deletes the units.

Above the comment that ends a body or the file, a removal with text above it takes the blank lines on both sides but one.
An enabled `Collapse` rule that no comment silences would cut the run a hand leaves to that line, so the text settles in one pass.

A gap of another container whose unit below goes in that pass reads a comment that silences its `Collapse` rule
down to the first line of code below the removal, as the removal does.
So its run stays when the run below the removal stays.

The session asks the `Remove` rules first, then the `Keep` rules, so they win a gap both want, then the `Gather` rules,
then the `Collapse` rules, then the `Separate` rules.

A gap that a `Keep` rule claims takes no blank line, whether or not it holds one, and `keeping_rule` finds that rule.
A gap between siblings that holds a comment goes to its other owners, as in C#, so no `Keep` rule silences `separate-commented-siblings`.
A header or footer gap has no other owner, so `remove-block-padding` still removes the blank lines beside the brace there.

A gap that `region-padding = "tight"` leaves to the text, below an opening marker or above a closing one, goes to no `Separate` or `Gather` rule.
So it keeps a blank line already there and gets none, though a keeping rule may still remove one,
and `collapse-extra-blank-lines` still cuts a run of two or more to one.

A `Separate` rule of either language that judges statements claims through `or_above_kept_group` of `runs.rs`,
so a blank line it asks for inside a group that a `GROUP_KEEPERS` rule holds goes above the group, as
[the rule map](Rule-map.md#the-boundary-of-a-kept-group) says.
It reads the group with that move left out, so a claim that asks about other gaps never calls itself.

Each call to `find_findings` owns a `RunCache` for its model, rules and suppressions.
Claims share the groups, moved claims, checked stanzas and jump starts of that call through `ClaimContext`.
A nested call gets its own cache, because unit and gap indices start again in each model.

A `Gather` rule asks `asks_for_line`, which gives the answer of `gap_takes_line` for the gap without its blank lines,
so it never removes a line that a `Separate` rule writes back, in any table order.
A `Rewrite` rule judges no gap. For `name-closing-region-marker`, `regions.rs` finds the names to change
and the language writes each closing marker and checks that it reads back with the new name.

A `Gather` rule asks on a `gathered` context, which a run rule reads as C#'s gathering walk does.
The gap below a lone declaration then counts as open,
so the blank line a run rule writes there never frees the gap above it to be gathered in the next pass.

Each gap has one owner, so only an edit that reaches past its gap meets the edit of another gap:
the removal of an empty region, which meets the edits of the gaps beside it in other containers.

`drop_conflicts` ranks the roles in the order the session asks them, whatever their place in the table.
So it keeps the removal and leaves the other edit for the next pass, and the pass count never depends on the table order.
That also holds for a blank line written directly below the deleted lines.

Among the other findings the role ranks first and the table position second.
No two of their edits meet, so that ranking is a guard and decides nothing.

A container that loses units to a `Remove` rule reports only its removals in that pass.
The next pass judges its other gaps without those units, so no claim reads a unit that goes.
A text with an empty region then settles as the text without it does, in any table order.

To add a rule, follow [A Rust or Lua rule](../../CONTRIBUTING.md#a-rust-or-lua-rule).

## Order with the formatter

Run Stanza after rustfmt or StyLua, because a formatter reflows a construct, and a blank line written beside a construct that it then joins stays.
rustfmt and StyLua keep a blank line between two statements and remove the blank lines at the start and end of most blocks.
A rule that writes a blank line between two units never lands at the start or end of a block, so neither formatter undoes it.

StyLua keeps a blank line before `until`, so `remove-block-padding` leaves it.
StyLua also removes the blank line above the closer of a block of comments, so the rule does too.

## Levels, configuration and silencing

- `levels.rs` holds `Level` and `RuleLevel`. A rule declares a `RuleLevel`: minimal, recommended, stanza or opt-in.
  A `Level` enables the rules of its own level and below, and an opt-in rule is in no level.
- `config.rs` reads the table of a tool, `[rust]` or `[lua]`, from the nearest `stanza.toml` or `.stanza.toml` that has it.
  A `Tool` value names the table, so the core knows no language.
- `options.rs` reads the options of the rules, such as `receiver-roots`, beside the keys every table takes.
  The `TableSpec` of a tool lists the options its table accepts, and a table refuses any other as an unknown key.
- The command hands the options to the language, whose reader turns them into facts and copies `region-padding` into the model,
  so a claim reads them from the model alone.
- The flags override the file, and `disable` applies last.
  `glob.rs` reads the `exclude` globs as `py/` does,
  and `files.rs` never opens a directory that one matches.
- `suppress.rs` reads the `stanza: ignore` and `stanza: ignore-file` comments from the comment tokens of the `Source`.
  The session asks it before a rule owns a gap: a silenced `Keep` rule hands the gap on, and a silenced `Separate` rule leaves it as written.
- A `Remove` rule reads the comments on and directly above the first unit it removes, so a kept region keeps its comment.
- At the first proposed insertion the session indexes the attached containers of the model.
  A blank line may stand above the first doc comment or attribute and never between it and the node.
- `metadata.rs` writes the keys, levels, formatter choices and rules of a `Tool` as JSON.
  Each language crate stores the output as `metadata.json`.
  A test holds the stored file equal to the live output, and `STANZA_WRITE_METADATA=1` rewrites it.
- `formatter.rs` runs the formatter of a `Tool` through standard input and output, and finds it on the path in no relative directory.
  `cli.rs` runs the pipeline of the `format` command: format, fix, format, and a second fix when the last format changed the text.
- `reset.rs` removes the blank lines of a text before that pipeline when `format --reset` asks for it.
  It reads the line classes and the `Use` units of the model.
- It keeps the blank lines of the `left_alone` ranges of the model, which each language fills
  with the lines its formatter skips and those where no rule judges gaps, such as a Rust macro body.
- The `reset` function of a `Tool` adds the lines inside strings that span lines, such as a raw string,
  and the gaps its formatter sorts by group, such as those between Rust's `mod` declarations.
- The reset and the rules share the line classes. Several comments can share a comment line.
  A block comment that starts or ends beside code counts as code throughout.
- A `Tool` also names a `skip` function that lists files a run leaves out with a reason.
  `stanza-rust` reads the `mod x;` declarations that carry `rustfmt::skip` in `skip.rs`, and `stanza-lua` skips Luau definitions files.

## Comment-only blocks and `until`

`add_comment_only_footer` of `stanza-core` gives a block that holds only comments a footer container and no header,
because StyLua removes the blank line above the closer of such a block and keeps the one below its opener.
A closer that is `until` has its own `UnitKind`, which `remove-block-padding` leaves out.

`add_comment_only_edges` gives a Rust body that holds only comments a header and a footer container,
so the body loses the blank lines beside both braces, as a body with units does.
`rustfmt` keeps the line below the opening brace of most such bodies, but never writes it back, so the two never undo each other.

In a Rust body, the first and the last comment stand in for the first and the last unit.
A third footer runs from the first comment to the last, and only `collapse-extra-blank-lines` reads its gap, as it does at the end of a file.
In a Lua block of comments, the footer starts at the last comment, and the lines above it get such a gap too.
