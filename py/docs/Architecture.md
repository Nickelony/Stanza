# Architecture

Python Stanza assigns each gap between neighboring statements and each call to one rule per pass.
Gap rules change only blank lines, and call rules write parameter names.
Region rules can [name a closing marker](../../docs/python/rules/ZA3405-name-closing-region-marker.md)
or [remove empty regions](../../docs/python/rules/ZA3407-remove-empty-regions.md).

## Engine

The tool uses the standard `ast` and `tokenize` modules and no third-party parser.

- A fix inserts or deletes whole lines, inserts argument names or replaces text in a closing marker.
  The engine can apply these edits directly at line and column positions.
- `ast` gives the first and last line of every statement and `tokenize` gives every comment, which is all a gap needs.
  A name also needs the column of the token that starts an argument, which `tokenize` gives too.
- The tool runs under the interpreter of the project, so it parses the syntax that interpreter parses.
  A file that uses newer syntax than the interpreter is an error for that file.
- The CLI verifies each fix pass. A caller of `fix` can skip verification with `verify=False`.
- Verification compares the new tree with the tree the pass read,
  with the positional tail of each named call moved into leading keywords.
  Any other tree change fails verification.
- The parser accepts a keyword written twice, so verification also compiles the new text and never runs it.
  It refuses a text the compiler refuses, unless the file already failed to compile, as one with a `return` outside a function does.

## Shared analysis

`nickelony_stanza.analysis` reads a file into containers, units and gaps once, whatever number of gap rules are enabled.
The call rules read the file through the [call walker](#call-rules) instead.

- A **container** is a list of sibling units: a module, a class body, a function body, the body of any compound statement, or the cases of a `match`.
  The last statement of a block and the keyword that continues its statement, such as `else`, form a container of two units.
- A **header container** holds the last line of a block header and the first unit of its body, so a rule can read the gap below the header.
- An **element container** holds the elements of a list between brackets: a collection, the arguments of a call or a class,
  or the parameters of a function or a lambda.
- `analysis/elements.py` reads the element containers for the element rules alone,
  which the engine asks apart from the session, because no rule of the owner order judges a gap inside brackets.
- `analysis/lines.py` reads what no gap holds: the runs of blank lines that `ZA3051` caps and the blank lines below a decorator that `ZA3701` removes.
- A **unit** is a statement, a `case`, the line of a clause keyword or of a block header, or the shebang and encoding lines
  and the leading comment block that open a file.
  A decorated definition starts at its first decorator.
- A **gap** is the space between two units.
  It records the comments that lead the next unit, whether a blank line stands in it, whether it is joined, and why it is restricted.
- A **claim** is the question a rule asks of a gap. It reads the tree and the comments,
  and a claim that keeps a section, opens a stanza or finds a loose run reads the blank lines and the other claims too.

The session in `analysis/session.py` asks every enabled gap rule about every gap,
and gives the gap to the first rule in the [owner order](Rule-map.md#one-owner-per-gap) that says yes.
A rule that is off asks nothing, so its gaps pass to the next rule that asks for them.

## Roles

A gap rule writes a blank line or removes one, and the role decides what it owns and who wins a gap two rules ask for:

| Role | Rules | Owns | Against a rule that writes |
| --- | --- | --- | --- |
| `separate` | The rules that add a blank line. | A gap with no blank line. | Reports the gap in the owner order. |
| `keep` | The rules that keep a pair or a group tight. | A gap that holds only blank lines. | Wins, so no `separate` rule sees the gap as asked for. |
| `keep-run` | The rules that keep a run, `ZA3055` and `ZA3056`. | A gap that holds only blank lines. | Yields every gap a `separate` rule asks for, and holds its gap against a moved separation. |
| `gather` | The rules that gather a loose run, `ZA3052` and `ZA3053`. | A gap that holds only blank lines. | Yields every gap a `separate` rule asks for, a moved separation included. |

- `ZA3202`, `ZA3905`, `ZA3112`, `ZA3142`, `ZA3152` and `ZA3162` are the tight halves of the [pairs](Rule-map.md#pairs-and-their-default-halves),
  and `ZA3113` and `ZA3203` are in no pair.
- Naming one half of a pair in `enable` replaces the other half at a level where `Rule.opposite` links them.
- `_read_claims` asks the roles in phases, each reading the claims before it: the keep rules that read no rule,
  the separating rules, the keep rules that read them, the `keep-run` rules, the displaced separations, then `gather`.
- `ZA3013` reads through the joins the keep rules make in the same fix. While `ZA3023` or `ZA3013` is enabled,
  `ZA3059` and `ZA3062` are asked once early, with a memo of their own, so that early answer leaves their final one alone.
- `ZA3023` and `ZA3013` read the separating rules, so they are asked after the others, in owner order:
  `ZA3023` yields the gap above a jump only where `ZA3013` asks for it once every other separator has asked.
- `ZA3059` and `ZA3062` keep a binding only while the blank line above it stays.
  They preview `ZA3055` without the separation a kept binding displaces.
- `ZA3052` and `ZA3053` read a gap any keep rule joins as tight, so a unit beside it is no loose unit.
- A separation a keep rule displaces moves as [the rule map](Rule-map.md#separation-a-keep-rule-displaces) says.
  The session finds the upper gap of each kept group once, so a long chain stays linear.
- A `# noqa` that silences a rule that removes a blank line drops its claim before any separation moves,
  so the gap is judged as if the rule were off there and the next rule may own it.
- That holds for every role but `separate`, and for `ZA3054`, which the session reads for its container alone.
- The engine reads that `# noqa` from `Noqa`, and turns off before analysis a rule that removes a blank line when a file-wide comment silences it.
- `analyze` and `find_findings` take an `observer` that sees the claims of each container before an owner is chosen,
  which the generated tests read to know the gaps a rule asks for.
- `ZA3023`, `ZA3024`, `ZA3058` and `ZA3060` share one reading of the checked stanzas of a container.
- The guard and jump rules read the values of an expression through `read_value_names`:
  a lambda or comprehension local reads nothing outside, while a free capture, a default or the first iterable does.
- The session reads the receiver groups and the dependent-binding chains of a container once.
  While `ZA3061` or `ZA3064` is enabled, the sections of its groups end the runs the grouping rules read.
- `ZA3054` is a `keep` rule that the session handles on its own, because it judges a whole container.
  When it is disabled or silenced, `TWO_UNIT_RULES` lets the keep rules `ZA3057` to `ZA3064`
  and [`ZA3013`](../../docs/python/rules/ZA3013-separate-jump-statements.md#options) judge the gap.
- `ZA3401` writes its blank lines at the markers of a gap, so it is no claim.
  The session gives it the lines it writes, not the gap, so another rule still writes its own blank line elsewhere in the gap.
- Below a block header, `ZA3401` and `ZA3203` share the gap, because one writes below the marker and the other removes the blank lines above it.
- The [`ZA3401` page](../../docs/python/rules/ZA3401-separate-region-markers.md) says how it shares a gap with `ZA3016` and `ZA3407`.
- `ZA3403` writes the blank lines beside a suppression block in the same way.
- `ZA3401` and `ZA3403` each read the markers of the other as neighbors whether or not the other rule is on,
  and an unpaired suppression comment or region marker is an ordinary comment to both.
- While `ZA3401` is off, a region marker moves with a suppression comment, but no blank line goes between the two.
- While either suppression rule is on, the comments that lead a unit start below the closing comment of a block,
  so another rule writes its blank line outside the block.
- `ZA3405`, `ZA3407` and `ZA3404` claim no gap: the engine reads their markers once.

## Restricted gaps

A gap is restricted when a formatter or a convention owns it, and only the rule named for that restriction may ask for it:

| Restriction | Gap | May ask |
| --- | --- | --- |
| `definition` | Beside a function or class, below a block that ends in one, or below the header of a block that is no function or class and opens with one. | No rule. |
| `module-header` | Below the shebang, the encoding line, the comments that open the file above a docstring or an import, or the module docstring. | `ZA3022` |
| `class-docstring` | Below a class docstring unless a definition follows. | `ZA3802` |
| `function-docstring` | Below a function docstring. | `ZA3905` and `ZA3801` |

The gap before a clause keyword is `definition` when the block above ends in a function or class, because the formatters write a blank line there.

A function docstring does not count as a unit when the session looks for a pair of single-line statements.
`ZA3905` and `ZA3801` still read the gap below the docstring, which is no gap between the two statements.

## Fixes

- A gap finding inserts a line ending above the next unit's leading comments or deletes blank lines.
- A finding of `ZA3061` or `ZA3064` deletes the blank lines of every gap of its group,
  so fixing one finding cannot leave a section that changes the others; a gap a `# noqa` silences is no part of the group.
- A finding of `ZA3052` or `ZA3053` reports one gap of a loose run and deletes the blank lines of the whole run.
  A gap a `# noqa` silences is left out, so the findings of one run share one tuple of edits, built once, which the engine applies once.
- A call finding carries one insertion for each argument it names, and an insertion writes `name=` at a column of a line.
- The edits of one pass never overlap, because each gap and each call has one owner.
  The engine also drops a finding that writes into a line `ZA3407` removes or one that `ZA3401` or `ZA3403` writes.
  The findings of one loose run share their edits, which the engine applies once.
- The engine applies the edits last place first, so the lines and columns above stay true.
  An insertion on a line another fix deletes is an error.
- If verification cannot compare a deeply nested tree, the CLI leaves the file as written and reports an error.
- The engine stops when no fixable finding remains. Findings of `report-only` rules may remain.
  If a fixable finding survives the pass limit, the engine raises `FixError`.
- A fix keeps the line endings. Before writing a file or standard output, the CLI encodes the text in the input encoding
  and checks that Python will decode the same text, even if a comment moved into the first two lines.
- The tool writes a fixed file through a temporary file beside it, so a failed write leaves the original, and the file keeps its mode.

## Silencing

- A gap finding is dropped before it becomes an edit when a `# noqa` comment names its code
  on the first line of the unit below the gap or on the line the blank would go above.
- A call finding is dropped when the comment stands on the first line of the call's statement, on the line where the call starts
  or on the line of the `(` that opens its arguments.
- The gap or the call keeps its owner, so no other rule reports it, except at a gap of a rule that removes a blank line,
  which the session hands on before ownership is settled.
- A file-wide comment turns the rules it names off for the file instead.

## Call rules

A call rule writes the name of a parameter before an argument, and it claims no gap, so it has no role and sits outside the owner order.

### Edits and the walker

- A line edit deletes lines and then inserts text before the first of them, and an insertion writes text at a character column of a line.
  The call rules write insertions only, one for each argument they name.
- `analysis/calls.py` lists the calls of a file in source order, each with the first line of its statement.
- The walker skips a call inside a `# fmt: off` region or one that a trailing `# fmt: skip` comment covers,
  as the [comments table](Quirks.md#comments) says.
- The walker skips a call inside an f-string before Python 3.12, whose tokens it cannot read,
  a call inside a self-documenting field, which prints the text of its expression, and a call inside a template string.
- The walker tokenizes the file to find the `(` of a call and the first token of each argument.
  `ast` counts columns in UTF-8 bytes, so each position is converted to a character column.
- A name goes after the `(` or `,` in front of its argument, so a parenthesized argument takes it outside the parentheses.
  If any insertion falls inside a protected region, the walker skips the whole call.
- Python allows no positional argument after a keyword, so a rule names every argument from the first one it names to the last.
  A call is left alone when one of them cannot take a name, such as a positional-only parameter or an unparenthesized generator.

### The owner of a call

The walker asks the call rules in `CALL_RULES` order, and the first rule that plans names for a call owns it.
A line `# noqa` that silences the owner leaves the call as written, and the other rule does not take it over.
`named-argument-ignore` removes a call before any rule judges it.

### The resolver

The resolver reads which parameter each argument fills, from source alone and without importing or running any code.
`binding.py` returns the parameters of the callee or the reason it leaves the call alone, and `resolver.py` settles the callee.

A name resolves when exactly one statement binds it outside every `if`, `try`, `with`, loop and `match`,
and no `global` statement or later star import may rebind it.

A module expression cannot use a binding whose statement has yet to finish, even in a default argument or a class body.
The resolver compares positions in the same tree because two versions of a file can differ in their blank lines.
A write or deletion through a subscript of `__all__` makes its literal list of exports unreliable.

A project module that may rewrite its own namespace, as `dynamic.py` reads it, resolves no name.
`classes.py` reads the method resolution order and the constructor of a class, `scopes.py` the names each scope binds, and `shapes.py` the parameters.

A project module that replaces the `__code__` of a callee leaves that name unresolved.
One that replaces the code of a function it cannot tie to a `def` or `class` of its own leaves every call in the project unresolved.

### Sources and skipped calls

`module_index.py` follows an import or a re-export through the directories of the project roots, then those of `sys.path`, and never imports a module.
The project roots are the `project` source, the standard library is `stdlib`, and the other directories of `sys.path` are `installed`.
A top-level name that the roots and the standard library both define is unreadable, because the interpreter may have loaded the standard one first.

A gap in what the resolver sees leaves the call unresolved, so a skip reason names the gap:

- The callee is a value, a name that is rebound, bound conditionally or rewritten through `globals()`, or a builtin or compiled definition.
- The module is missing, compiled, sourceless or shadowed, a `.pyi` stub stands beside it, or the options leave out its source.
- A decorator, a class shape or a call shape that the resolver does not model stands in the way.
- The callee is a form a type checker reads positionally, or a project module replaces it with a test double or gives it another code object.
- The method is not allowed by `named-argument-methods`, or the dispatch condition below fails.
- The method is a dunder other than the few that construct or call an object, whose parameters are read as positional-only.
- The project passes the caps of the scan, or the scan cannot read a directory or a source file,
  so no check that reads every module can clear the call, as [the project index](#the-project-index) says.

The [rule page](../../docs/python/rules/ZA3501-name-call-arguments.md#what-it-names) lists each skipped callee and the caps.

### The project index

`Projects` in `analysis/projects.py` hands each file the index of its roots: the `source-roots` key, else the roots detected from the file.
Detection takes the directory of the nearest `pyproject.toml`, `setup.py` or `setup.cfg`, its `src` directory,
and the directory above the outermost package that holds the file.
A directory without `__init__.py` inside a package belongs to that package, so it does not end the climb.

The index rejects competing modules in detected roots and checks for a different module beside a script inside a package.
For a dotted import, the check follows namespace directories to the first module or regular package on that path.
An unrelated module in another portion of the namespace does not block the call.
Explicit roots keep their configured order.

On Windows, the index and the project scan match source suffixes such as `.Py` and `.PY`.
The module or package name still has to match the case of the import.
Python checks a package initializer by path, so `util/__INIT__.PY` can take precedence over `util.py`
on a filesystem that ignores case.

The checks for test doubles and for subclasses need every module of the project, so the index shares one scan across callers:

- A root that holds `pyproject.toml`, `setup.py` or `setup.cfg`, its `src` directory, and every root `source-roots` names are read as a whole tree.
- Any other root is read flat: its own `.py` files, plus the regular packages directly under it, each read whole.
- The home directory and a filesystem or drive root are read flat alone, because a tree that large is no project.
  The `source-roots` key refuses them, as the [configuration page](../../docs/python/Configuration.md#keys) says.
- The scan never follows a symlink or junction.
  It skips the directories a [directory scan](../../docs/python/Configuration.md#command-line) skips, every dot-directory, `site-packages`
  and every directory that holds `pyvenv.cfg`, so caches, builds and environments stay out.
- Past the file and size caps that the [rule page](../../docs/python/rules/ZA3501-name-call-arguments.md#what-it-names) gives, the scan stops and every call is left alone,
  because a check that misses a module could clear a call wrongly.
- The scan also stops if it cannot read a directory or source file, or if decoding fails.
  The index reads the encoding declaration even when a comment beside or above it uses the declared encoding.
  It skips files with invalid syntax because the interpreter cannot import them.
- `check`, `fix` and `format` then print one note on stderr for the run, one for the caps and another for a file or directory
  the scan cannot read, which changes neither the output nor the exit code. The flake8 plugin stays silent.

The index keeps its modules for one run, and a run ends with the object that holds its indexes:

- A `stanza-py` command is one run, and so is each flake8 worker process, which keeps its indexes for every file it checks.
- A call of `lint` or `fix` without `projects` is one run of its own, whose passes share fresh indexes,
  so it reads every module as the disk holds it then.
- A caller that checks many files passes one `Projects` to each call to share their indexes across the run.
- Files with the same roots share one index. The indexes of a run share one parse of each module they read from disk.
- A file whose text equals the version the index holds is checked through that tree, and its scope table is built once.
- The disk snapshot lasts for the run. With a call rule enabled, `lint` and `fix` supply the current text even for a file without calls.
  The plugin supplies the text flake8 passes for the file.
- When the text differs from the snapshot, indexes whose roots contain the file share its new parse.
  Passing the original text restores the snapshot.
- Passing a newly saved module to `lint` or `fix` with a call rule enabled refreshes the affected indexes.
  A file beside a script can hide an import, and a new package can take precedence over a module.
  Start a new `Projects` for deletions or changes to the roots.
- The first call a call rule resolves makes the index read every module of the project,
  so a run at the Stanza level reads the whole project before it names a call.
- A project that refuses every call, as the caps, an unreadable directory or file and a rewrite of an unnamed function do,
  leaves each call alone before its scope table or callee is read. Such a run costs little beyond the scan of the project.
- When the index replaces a module or restores its disk version, it clears the caches built from the old version.
  A `FileResolver` kept across that change adopts its file again on the next lookup so it reads the new caches.
- A text that differs only by blank lines, or by arguments of calls inside function bodies that a fix passed by name,
  keeps the version the index holds and its caches, because the resolver reads neither.
- A name written into a call outside a function body replaces the version, because the call may feed a definition, a binding or a stored attribute.
- A text without a path uses [configured roots](../../docs/python/Configuration.md#command-line) but detects none.

Each index keeps its own `ProjectFacts` in `project_facts.py`.
One pass over the module scans collects the paths and the functions whose signatures the project replaces.
The resolver collects patched attributes when it first checks a callee, reads a qualified name or follows a `from` import.

For a write through a possible star import, the resolver checks which names the import can supply and follows their aliases.
It shares those results across calls with the same search path because a script can import a different module beside it.

The first check of a constructor or a subscripted class collects the classes with patched hooks.
When a hook changes, the check follows aliases back to the original names because the patch affects the same class through every name.

The first check of an imported field marker, an inherited default or a dispatched method collects the attribute names the project stores.
Only dispatch needs the list of project classes, including nested classes.
The index keeps a separate hierarchy for each choice of sources because that choice decides which bases the resolver can read.

When the scan omits a file the index reads from disk, checking that file leaves the shared project facts unchanged.
The resolver checks calls in that file against the patches, stores and classes of both the file and the project.
Each import in a chain uses the patches visible to the caller.
The index keeps method resolution orders, dataclass fields, generated parameters and dispatch results separate for each omitted caller
because a patch can change a base class.

When the index keeps an edit to a file outside the roots, it includes the edited module in the project.
Its changes can then affect calls in other files that share the index.

### The dispatch condition

A call through `self`, `cls` or `super()` dispatches on the class of the caller, so the resolver names it only when the dispatch is safe:

- The method is found through the method resolution order of the class, and `super()` through the classes after it.
- The receiver still names the first parameter. A nested write through `nonlocal` counts as a write to that parameter.
- The first parameter of an implicit `__class_getitem__` or `__init_subclass__` holds the class.
  Construction also passes the class to `__new__`, though attribute lookup treats it as a static method.
- Every project class that inherits the class must reach the same definition, or the call is left alone.
- The check reads project classes only, because it assumes no code outside the roots subclasses a project class,
  and it relies on the [scan](#the-project-index) having read every one.
- An attribute that any project module assigns under the method's name, such as `self.name = ...`, also refuses the call.
