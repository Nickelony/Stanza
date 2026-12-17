# Quirks

Python syntax leaves a few places where a blank line would change a meaning, split a unit, move a comment or touch content,
and where a call cannot take a parameter name.
This page lists each place and the decision the rules take there.

## One owner per gap

Most fixes only write or remove blank lines, and no fix moves code.
The call rules also write [parameter names](#calls), `ZA3405` writes the name of a region in its closing marker,
and `ZA3407` removes the markers of an empty region.
The [shared analysis](Architecture.md#shared-analysis) reads each file once and gives each gap to one rule.

- A rule asks for a gap from the syntax tree and the comments.
  Some rules also read the blank lines a file has: to keep a section, to find a binding that opens a stanza,
  or to find a loose run.
- A rule that removes a blank line acts only on one that stands.
- A blank line another rule's fix writes stands where `ZA3013` already ends its stanza, so any fix order reaches one text.
- The first enabled rule in the [owner order](Rule-map.md#one-owner-per-gap) that asks for a gap reports it, and the others stay silent.
- A rule that is off asks for nothing, so the next rule that asks for the gap reports it.
- `ZA3013` ends its stanza at a blank line or at a gap another rule asks for,
  and reads through a blank line that a keep rule removes in the same fix.
- `ZA3054` takes priority in a container of exactly two single-line units, as the [next section](#two-single-line-units) says.
  A function docstring above them does not count as a unit.
- A rule that keeps a pair apart wins a gap over the rules that write a blank line.
- A rule that keeps a run yields every gap that a rule which writes a blank line asks for, as the [architecture](Architecture.md#roles) says.
- A gap is satisfied when a blank line stands anywhere between the previous unit and the first line of the next unit's leading comments.

## Two single-line units

`ZA3054` removes the blank line between the only two units of a container when each spans one line.
When `ZA3054` is disabled or silenced, the keep rules `ZA3057` to `ZA3064` can still remove the blank line.
Only [`ZA3013`](../../docs/python/rules/ZA3013-separate-jump-statements.md#options) can add one,
before an unrelated value return with `unrelated` or `multiline-or-unrelated`.

A function docstring is documentation and no step of the code, so it does not count as a unit.
A pair whose upper statement is the first below a function docstring reads as the pair at the start of the body,
whatever the gap between them holds: blank lines, a comment or a joined `;`.

| Quirk | Decision |
| --- | --- |
| A container | A module, a class body, a function body, or the body of any compound statement. |
| A comment between the two units, a trailing one included | Keeps the blank line. |
| A multi-line unit, including a statement that continues with a backslash | Keeps the blank line, and `ZA3001` asks for it. |
| A function, a class, an import, a shebang or a module or class docstring | The container is skipped, because a formatter or another rule owns the gap. |
| A function docstring above two single-line statements | The docstring is no unit, so `ZA3054` judges the gap between the two statements. |
| A function docstring above one statement | No pair, because the docstring is no unit. `ZA3905` or `ZA3801` judges the gap below it. |
| Two statements on one line | Joined, so the rule leaves them. |
| A guard above one statement | `ZA3012` asks for no blank line. |
| A declaration above a `return` that reads its value | `ZA3013` asks for no blank line. |

## Comments

| Quirk | Decision |
| --- | --- |
| A comment directly above a statement, such as `# noqa`, `# pragma: no cover`, `# pylint: disable-next=...` or `# fmt: skip` | It belongs to the statement. The blank line goes above the comment, so the comment stays adjacent. The comments that open the file are its header, which [`ZA3022`](../../docs/python/rules/ZA3022-separate-file-header.md) owns, except a directive that looks forward, which stays with the statement. Above a first statement other than the module docstring or an import, the header ends at the last directive that judges the whole file. |
| A comment that trails the previous statement, as in `a = 1  # note` then `b = 2` | It belongs to the previous statement. Only a comment on a later line can lead the next one. |
| A comment separated from the statement below by a blank line | It is detached, and a blank line that stands between it and the statement satisfies the gap. |
| A tool directive, a comment that opens with `type:`, `noqa`, `pragma`, `fmt:`, `yapf:`, `pylint:`, `pyright:`, `pyre-`, `mypy:`, `isort:`, `flake8:`, `ruff:`, `nosec`, `noinspection` or `pytype:` in any case | `ZA3016` and the clause rules read this one definition. |
| A tool directive above a statement | It stays attached, but `ZA3016` ignores it, because it annotates a line and does not introduce a group. |
| A comment below the closing comment of a [suppression block](../../docs/python/rules/ZA3403-separate-suppression-blocks.md), while `ZA3403` or `ZA3404` is enabled | It leads its own group, so `ZA3016` and the other rules write the blank line below the closing comment, outside the block. |
| A [region marker](../../docs/python/rules/ZA3401-separate-region-markers.md): a `# region` or `# endregion` comment on a line of its own, with or without the space after the `#` | `ZA3016` reads it as no heading once it pairs with another marker, while `ZA3401` is enabled, and reads the markers of an empty region that `ZA3407` removes the same way. Otherwise it is a comment like any other. `ZA3401` and `ZA3403` read the markers of each other as neighbors, and no blank line goes between a region marker and a suppression comment. |
| A comment indented deeper than the statement below, as at the end of an `if` body | It trails the block above, so the blank line goes below it. |
| A comment indented less than the statement below | The gap is left as written, because the owner of the comment is unclear. |
| A comment inside a unit | Never read. Only the lines between two units count. |
| A standalone `# fmt: off` or `# yapf: disable` | It protects the lines through the first `# fmt: on` or `# yapf: enable`, or through the end of the file. A second opening comment inside has no effect. |
| A comment that says both `# fmt: off` and `# fmt: on` | It closes an open region and opens none. An off with `# fmt: skip` opens none either. |
| A standalone `# fmt: off` before a closing `)`, `]` or `}` | It opens no region, even across blank lines or other comments. |
| A formatter region | Gaps between statements keep their lines and calls get no argument names. The [suppression rules](../../docs/python/rules/ZA3403-separate-suppression-blocks.md) judge the gaps beside the opening and closing comments. They leave nested blocks alone. |
| A `# fmt: skip` comment that trails code | Every gap is judged as usual. A call gets no name when the comment trails one of its lines or the last line of the simple statement that holds it. |

## Docstrings

| Quirk | Decision |
| --- | --- |
| The module docstring | A unit that opens the file, or follows the shebang and encoding lines. `ZA3022` asks for the blank line below it. |
| The class docstring | [`ZA3802`](../../docs/python/rules/ZA3802-separate-class-docstring.md) asks for the blank line below it unless a definition follows. |
| The function docstring | `ZA3905` removes the blank line below it, as pydocstyle `D202` asks, and `ZA3801`, its opt-in other half, asks for one. `ZA3054` does not count the docstring as a unit. `ZA3203` removes the blank line above it, as `D201` asks. |
| A string below the first statement | Not a docstring. It is a statement like any other. |
| The shebang and the encoding line | One unit, the preamble. `ZA3022` asks for the blank line below it. The encoding line counts on line one, or on line two under a comment. |
| The comments that open the file | One unit, and `ZA3022` asks for the blank line below it. The unit is the first run of comment lines, which a blank line ends. Above a first statement other than the module docstring or an import, it ends at the last directive that judges the whole file, and the comments below that directive lead the statement. |

## Definitions

| Quirk | Decision |
| --- | --- |
| A function or class, with its decorators | One unit that starts at the first decorator. The gaps beside it belong to the formatter and are left as written. |
| A statement below a function or class, or below a block that ends in one | Left alone, because the formatter forces the blank lines there. |
| `@overload` stubs and a `def f(): ...` on one line | Definitions, so the gaps stay as written. |
| `if TYPE_CHECKING:` | A block like any other. The imports inside it form a section of their own. |

## Statements

| Quirk | Decision |
| --- | --- |
| `if`, `elif` and `else` | One statement. The gap before a keyword between two blocks is judged by `ZA3201` and `ZA3202` alone, as the [next section](#clause-keywords) says. |
| `try`, `except`, `else` and `finally` | One statement, and each clause body is a container of its own. |
| `with` and `async with`, `for` and `async for`, `while` | Multi-line statements, unless written on one line. |
| `match` | The statement is one unit. The gap between two `case` clauses is judged by `ZA3111`, `ZA3112` and `ZA3113`, and the statements around it by `ZA3001`. |
| A call through `super()` | A base call. [`ZA3014`](../../docs/python/rules/ZA3014-separate-base-call.md#options) sets it apart at the selected ends of a function body. Any other call through `super()` is an invocation. |
| `signal.connect(handler)` | A subscription while `ZA3008` is enabled and `subscription-roots` matches the callee, else an invocation. |
| `global` and `nonlocal` | Declarations of a kind each, so a run of `global` names stands apart from a run of assignments. |
| `yield` and `yield from` | A yield statement while `ZA3007` is enabled, else a plain statement. A `yield` that binds a name, as in `data = yield`, is a declaration. |
| A walrus, a lambda or a comprehension inside a statement | Part of the statement. They never change which run it joins. |
| `__all__ = [...]` | A declaration like any other. |
| `if __name__ == "__main__":` | A multi-line statement like any other. |
| `import` and `from ... import` | A run of imports ends at the first statement below it. Two multi-line imports in a row stay together. |

## Clause keywords

The gap before an `elif`, `else`, `except`, `except*` or `finally` is a gap of its own,
between the last statement of the block above and the line of the keyword.

| Quirk | Decision |
| --- | --- |
| A keyword on a line of its own, as the formatters write it | The gap lies between the last line of the block and the keyword. |
| A comment at the indent of the keyword | It leads the keyword, so `ZA3201` writes the blank line above the comment. |
| A comment indented deeper than the keyword | It trails the block above, so `ZA3201` writes the blank line below it and `ZA3202` removes the blank lines below it. |
| A comment in the gap | `ZA3202` removes the blank lines above the first comment and keeps the ones below it, as `ZA0202` does. |
| A tool directive in the gap, such as `# noqa` or `# fmt: off` | The gap stays as written, as a preprocessor directive keeps a gap in C#, and `ZA3403` writes no blank line there either. Any other comment follows the rows above. |
| A block that ends in a function or class | The gap belongs to the formatter, which writes a blank line there, and no rule asks for it. |
| An `else:` that holds an `if` | An `else` clause and no `elif`, because the keyword stands on its own line. |
| A `case` clause | No clause keyword. `ZA3111`, `ZA3112` and `ZA3113` judge the gap between two cases. |

## Block headers

The gap below a header is between its last line, the one that holds the colon, and the first unit of the body.
`ZA3203` alone judges it.

| Quirk | Decision |
| --- | --- |
| A header on several lines | The gap starts below the line that holds the colon. |
| A body on the line of its header, as in `if ok: start()` | One line, so there is no gap. |
| A header with a trailing comment | The comment belongs to the header, and the blank lines below it go. |
| A comment in the gap | The blank lines above the first comment go, and the ones between comments or below the last comment stay. |
| A tool directive in the gap, or a `# fmt: off` region | The gap stays as written. `ZA3403` writes no blank line above a suppression comment there, and `ZA3404` removes none, but both judge the lines inside the block. |
| A comment indented less than the body | The gap stays as written. |
| A function or class docstring | The first unit of the body, so the blank lines above it go. The ones below a function docstring are the gap of `ZA3905` and `ZA3801`. |
| `elif` and `else` | Headers of their own. The line of the keyword is the end of the header. |
| `match` | The gap lies between the `match` line and the first `case`, and between each `case` line and its body. |
| A function or class below an `if`, `else`, `try`, `with`, `case` or loop header | Left alone, because the formatters write a blank line there. A comment above the definition frees the gap. |
| A function or class below a `def` or `class` header | Free, so the blank lines go. |

## Gaps no rule owns

A gap is joined, and the rules leave it as written, when a blank line would split a pair or change a meaning.

| Quirk | Decision |
| --- | --- |
| Two statements on one line, as in `a = 1; b = 2` | Joined. |
| A single-line compound statement, as in `if ok: return` | One line. The statement is a guard when it jumps. |
| A backslash continuation | The statement spans the lines it joins, so no gap lies inside it. |
| A line inside brackets | Part of the statement, so no rule of a body reads it. The element rules `ZA3141` to `ZA3163` read the gaps between the elements of a list, and `ZA3051` reads its runs of blank lines. |
| A form feed or a line of spaces | A blank line. |

## Content a rule never touches

- A string, a triple-quoted string and an f-string are inside a unit, so no gap reaches them.
- The fix inserts a line break at the start of the line of the next unit, so it never lands inside a string.
- A name goes before the first token of an argument, so it never lands inside a string either.
  A call inside an f-string gets names on Python 3.12 and later, and is skipped before, because the tokenizer reads the whole f-string as one token.
- A call inside a self-documenting field such as `{call(1)=}` is skipped on every version, because the field prints the text of its expression.
- A call inside a template string (`t"..."`, Python 3.14 and later) is skipped, because each interpolation keeps the text it was written with.
- A line break uses the line ending the file already uses, so a CRLF file stays CRLF, and the encoding and the byte order mark stay as read.
- After a fix, the tool compares the syntax tree with the expected one, as the [architecture](Architecture.md#engine) says,
  and refuses to write a file whose tree differs or whose text the compiler refuses.
- A file whose tree is too deeply nested to compare, such as an expression of 1,200 terms, is an error after a fix, so the file is left as written.
  `check` still reports its findings.

## Loose and kept runs

| Quirk | Decision |
| --- | --- |
| A loose run | A chain of single-line statements, or of class members, with blank lines alone between neighbors. |
| A comment, a trailing comment or a multi-line unit | Ends the run, and `ZA3052`, `ZA3053`, `ZA3055` and `ZA3056` keep its blank lines. |
| A jump, an import, a function or a class | It is no part of a loose run. |
| A unit tight against its other neighbor | It stays out of the run, unless a rule that writes a blank line asks for that gap. |
| A gap that a rule which writes a blank line asks for | It stays blank, and it ends the run. |
| Two declarations of different types | One run for `ZA3055` while `ZA3003` is off, and two runs while it is enabled. |
| A blank line between two sections of a run | `ZA3055` and `ZA3056` keep it when each side holds at least two units tight against each other, and a lone unit between two sections is a section. |
| A blank line between two sections of a group that `ZA3064` or `ZA3061` keeps | It ends the runs of the grouping rules, so `ZA3052` and `ZA3055` keep it too. |
| A blank line that a keep rule removes, such as `ZA3058` or `ZA3064` | It reads as tight, so no unit of the kept group joins a loose run. |

## Calls

A call rule names an argument only when it can tell which parameter the argument fills, so it leaves a call alone at the first doubt.
The [rule page](../../docs/python/rules/ZA3501-name-call-arguments.md#what-it-names) lists the callees it reads, and this table lists the places it stops.

| Quirk | Decision |
| --- | --- |
| A builtin or a function of a compiled module, such as `print` or `math.floor` | Left alone, because it has no source. |
| A call through a value: a local name or parameter that hides the callee, a method of a local variable or an attribute, a call result or a name assigned a value such as a lambda | Left alone, because the class of the value is unknown. |
| A name bound more than once, inside an `if`, `try`, `with`, loop or `match`, rebound by a `:=` even in a header, declared `global` elsewhere, or bound by no statement the rule reads | Left alone, because the binding that runs is unknown. |
| Any name of a project module that writes `globals()`, runs `exec` in its own namespace, runs a module-level `eval` of a text that is not a constant or holds `:=`, or reaches those functions by an alias | Left alone, because a name may be rebound with no statement that binds it. Reading `globals()`, `exec(code, namespace)` and a constant `eval` are no write. |
| A decorator that may change the signature, such as `functools.lru_cache` or a decorator of the project | Left alone. A few that keep the signature, such as `staticmethod`, `classmethod` and `abc.abstractmethod`, are read through. |
| A module that is missing, compiled, sourceless, unparsable or shadowed, or beside which a `.pyi` stub stands | Left alone, because the rule cannot read the one signature that applies. |
| A callee from a source that `named-argument-sources` leaves out, or a method that `named-argument-methods` excludes | Left alone, as the [options](../../docs/python/rules/ZA3501-name-call-arguments.md#options) say. |
| A class shape the rule does not model, such as a custom `__new__`, a metaclass, a base it cannot read or a body that touches `__annotations__` or reads `exec`, `eval`, `vars`, `locals` or `__builtins__`, even through an alias or `getattr` | Left alone. A repeated annotation in a dataclass or named tuple keeps its first place. |
| A parenthesized annotation such as `(x): int` | It adds no field to a dataclass or a named tuple. An assignment to the same name can still supply a default. |
| A dataclass with several bases | Each base contributes all its fields, including those it inherits, in reverse method resolution order. The first occurrence sets the position and the last sets the field options. Private names such as `__key` are distinct when Python mangles them to different names. |
| A dataclass annotation `pad: "ClassVar[int]"` with `ClassVar` imported from `typing` | With `from __future__ import annotations`, the quotes remain in the annotation and `pad` is a field. Without that import, the dataclass recognizes the class variable if the name is bound when the decorator runs. The rule skips the call if a late import, a star import or a stub leaves the marker in doubt. |
| A write such as `markers.Marker = int` before `from markers import Marker` | A write to an imported marker name can change which arguments the constructor takes. The rule skips the call even if the write targets another object with the same attribute name. |
| An inherited dataclass default | An assignment to `Base.pad`, a call to `setattr` or a patch such as `patch.object(Base, "pad", replacement)` can hide a field. The rule skips the constructor if it sees a write to the same attribute name in any scanned project module, the base, the subclass or the caller. |
| An exception constructor | Left alone. Even an initializer that calls `super().__init__()` can read the original `args` first. |
| A call through `Box[int]` | A generic class can bind like `Box`. A custom or patched `__class_getitem__` can change both `Box[int].draw` and the base of `class Child(Box[int])`, so the rule skips those lookups. |
| `Class.method(obj, ...)` | The receiver stays positional and the names start at the next argument. |
| A positional-only or mangled parameter | Stays positional. A call where one follows an argument that needs a name is left alone. |
| A callee whose `__code__` a project module assigns or deletes | Left alone, matched by the last name of the callee when the write is to a `def` or `class` the module binds or to a method of such a class. Any other write leaves every call in the project alone, as the next row says. |
| A `__code__` write that the rule cannot tie to a `def` or method | Every call in the project is left alone. That is `handlers[name].__code__ = ...` or a write through a parameter, a loop variable or an alias. So is a write to a `def` that a decorator other than `staticmethod` or `classmethod` wraps, or to a name that another statement rebinds. The same holds for a method whose name the module sets or deletes on any object, as `cls.f = target` does. |
| A rewrite through a frame (`sys._getframe(...).f_globals`), the `__globals__` of a function, `object.__setattr__`, `sys.modules[__name__]` or an alias of `__import__("builtins")` | Not seen. Disable `ZA3501` and `ZA3502` for a project that relies on such rewrites. |
| A project module that assigns `lib.f = lib.target` on an import or patches a constructor | The [rule page](../../docs/python/rules/ZA3501-name-call-arguments.md#what-it-names) lists the replacements the rule sees. A computed attribute name or a write through `type.__setattr__` can escape the check. |
| A callee that a test double replaces, a form a type checker reads positionally, or a dunder method | Left alone or kept positional, as the [rule page](../../docs/python/rules/ZA3501-name-call-arguments.md#what-it-names) lists. |
| A call with `*args` or `**kwargs`, or with more positional arguments than the callee takes | Left alone. |
| An argument that is a generator or a `:=` expression without parentheses of its own | The call is left alone, because a name cannot stand in front of it. |
| A region between `# fmt: off` and `# fmt: on`, or a call that a trailing `# fmt: skip` comment covers | Left alone, as the [comments table](#comments) says. |
| A call inside an f-string before Python 3.12, inside a self-documenting field such as `{call(1)=}`, or inside a template string | Left alone, as the [content section](#content-a-rule-never-touches) says. |
| A call through `self`, `cls` or `super()` | Named only when no project class that inherits the method reaches another definition. |
| Any call, when the project passes the size caps of its scan, or its scan cannot read a directory or a source file | Left alone, because the checks read every module, as the [architecture](Architecture.md#the-project-index) says. |
| A directory the project scan cannot read, even when `exclude` covers it | The scan ignores `exclude`, so the call rules leave every call of the project alone; `source-roots` names the directories to read instead. |

## Out of scope

- Stub files, `.pyi`, are skipped, because Black and Ruff lay stubs out with other blank-line rules.
- Notebooks are not read.
- A file that does not parse with the running interpreter is an error, and the other files are still handled.
