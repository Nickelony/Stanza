# Rule map

Each C# rule of Stanza is mirrored, adapted or left out of Python Stanza, and this page says which and why.
It also names the Python rules that have no C# rule.
The Python rules lay out blank lines, because Black and `ruff format` keep what a file has between statements
and add none, apart from the blank lines around a definition.
They also name the arguments of a call, which no Python formatter does.

A formatter that removes what a rule writes decides the rule's level and whether `last-word` keeps it on, never whether the rule exists,
as [Working with formatters](../../docs/python/Working-with-formatters.md#who-has-the-last-word) says.

Everything else in the C# families is a brace, a comma or a line break that Python's syntax, the formatters or pycodestyle own,
or a rule the tables below name.

## Naming

A Python rule keeps the number of its C# counterpart plus 3000, in the range `ZA3001` to `ZA3999`: `ZA0054` becomes `ZA3054`.
Python tools are configured and silenced by code, as in `# noqa: ZA3054` or `flake8 --enable-extensions=ZA3 --select ZA3`,
so the code is the identity.
The pages show the code and the name.

A rule takes the name of its JS rule.
A rule with no JS rule of its own takes its name from its C# title
by the [naming steps of JS Stanza](../../js/eslint-plugin/docs/Rule-map.md#naming),
as `ZA3003` does from `ZA0003 - Separate same-type declaration runs`.
A word for a construct that Python lacks takes the Python construct:

- The collection rules say `collection-elements` because a Python collection can hold dictionary entries or sequence elements,
  which JS judges separately as object members and array elements.
- `ZA3111`, `ZA3112` and `ZA3113` say `cases` where the JS rules say `switch-cases`,
  because Python has `match` and `case` but no `switch`.
- `ZA3008` says `subscription` where its C# title says `event subscription`,
  because Python has no event syntax.
- `ZA3203` says `block` where its C# title says `brace`, because a Python block has no braces.
- `ZA3905` is `keep-docstring-with-body`, where its C# title says `documentation comment` and `declaration`,
  because a function docstring is a string at the top of the body, not a comment above the function.
- `ZA3405` says `marker` where its C# title says `directive`, because a Python region has no directive, as the JS rule does.
- `ZA3404` says `suppression-block` where its C# title says `directive block`,
  because the block opens and closes at tool comments, not at directives, as the JS rule does.
- `ZA3701` says `decorator` and `definition` where its C# title says `attribute` and `declaration`,
  because a Python decorator stands above a function or a class, which the formatters call a definition.

`ZA3502` is `name-literal-arguments` and breaks the steps:
it drops `of a call`, which `name-call-arguments` beside it already says.

The codes `ZA3800` to `ZA3899` are reserved for rules that have no C# counterpart,
and the C# side keeps `ZA0800` to `ZA0899` unused for that reason.
Such a rule has no title to take a name from.
For example, `ZA3801` takes the name of its other half, with `separate` for `keep` and `from` for `with`.

## Mirrored and adapted

| C# rule | Python rule | Level | Difference |
| --- | --- | --- | --- |
| `ZA0001` Separate multi-line constructs | [`ZA3001`](../../docs/python/rules/ZA3001-separate-multi-line-constructs.md) `separate-multi-line-constructs` | stanza | A block whose body stands on its own lines is multi-line, so such an `if`, `for`, `with` or `try` stands apart. |
| `ZA0002` Separate declaration runs | [`ZA3002`](../../docs/python/rules/ZA3002-separate-declaration-runs.md) `separate-declaration-runs` | stanza | Python has no declarations, so a declaration binds names: an assignment to names, an annotated assignment, `global`, `nonlocal` or `type`. C# can split `var` from explicitly typed declarations through `stanza_declaration_typing`. An annotation makes no kind here and the rule has no such option, because `ZA3003` splits by the written annotation. `declaration-shapes` is the counterpart of `stanza_declaration_shapes`. |
| `ZA0003` Separate same-type declaration runs | [`ZA3003`](../../docs/python/rules/ZA3003-separate-same-type-declaration-runs.md) `separate-same-type-declaration-runs` | stanza | The type is the annotation as written, and unannotated bindings always match, as `var` does. A class body belongs to `ZA3017`. |
| `ZA0004` Separate invocation runs | [`ZA3004`](../../docs/python/rules/ZA3004-separate-invocation-runs.md) `separate-invocation-runs` | stanza | A call is one helper when its callee path is the same, such as `logger.info`. |
| `ZA0005` Separate assertion runs | [`ZA3005`](../../docs/python/rules/ZA3005-separate-assertion-runs.md) `separate-assertion-runs` | stanza | An `assert` statement, a call that matches `assertion-roots` such as `self.assertEqual`, and a `with pytest.raises(...)` block. Every assertion is one run, whichever pattern matched it. The patterns of `assertion-roots` are globs that match a family of callees such as `assert*`, so no one root names a call, as it does in C# and JS. |
| `ZA0006` Separate await runs | [`ZA3006`](../../docs/python/rules/ZA3006-separate-await-runs.md) `separate-await-runs` | stanza | An await statement is `await call()`; a declaration that awaits belongs to the declaration rule. |
| `ZA0007` Separate yield runs | [`ZA3007`](../../docs/python/rules/ZA3007-separate-yield-runs.md) `separate-yield-runs` | stanza | A yield statement is `yield value`, a bare `yield` or `yield from iterable` on a line of its own; a `yield` that binds a name belongs to the declaration rule. |
| `ZA0008` Separate event subscription runs | [`ZA3008`](../../docs/python/rules/ZA3008-separate-subscription-runs.md) `separate-subscription-runs` | stanza | Python has no event syntax and `ast` has no types, so a subscription is a call whose callee name matches `subscription-roots`, such as `signal.connect(...)`. |
| `ZA0009` Separate assignment runs | [`ZA3009`](../../docs/python/rules/ZA3009-separate-assignment-runs.md) `separate-assignment-runs` | stanza | An assignment to an attribute or an item, or an augmented assignment, such as the `self.x = x` lines of `__init__`. It has no option to split runs by target, as C# has in `stanza_assignment_targets`. The C# default does not split, and the split reads a symbol, which `ast` does not provide. |
| `ZA0010` Separate receiver groups | [`ZA3010`](../../docs/python/rules/ZA3010-separate-receiver-groups.md) `separate-receiver-groups` | opt-in | Separates selected direct operations by written root or owner path; one neighboring group must contain two or more operations. |
| `ZA0012` Separate the guard clauses | [`ZA3012`](../../docs/python/rules/ZA3012-separate-guard-clauses.md) `separate-guard-clauses` | stanza | A guard is an `if` that only jumps, an `assert`, or a call of a helper that `guard-roots` lists. |
| `ZA0013` Separate a jump statement | [`ZA3013`](../../docs/python/rules/ZA3013-separate-jump-statements.md) `separate-jump-statements` | stanza | Judges `return`, `raise`, `break` and `continue`. |
| `ZA0014` Separate the base call | [`ZA3014`](../../docs/python/rules/ZA3014-separate-base-call.md) `separate-base-call` | stanza | A base call is a statement that calls through `super()`. Only function bodies are judged. `base-call-gaps` selects which end to separate. |
| `ZA0016` Separate a commented sibling | [`ZA3016`](../../docs/python/rules/ZA3016-separate-commented-siblings.md) `separate-commented-siblings` | stanza | A tool directive such as `# type: ignore` is not a heading and does not count. The C# key `stanza_commented_sibling_scope`, which can keep the rule out of the delimited lists, has no counterpart. |
| `ZA0017` Separate member groups | [`ZA3017`](../../docs/python/rules/ZA3017-separate-member-groups.md) `separate-member-groups` | stanza | Judges runs of fields and attributes. The formatters own the gaps beside the methods. |
| `ZA0019` Separate the import section | [`ZA3019`](../../docs/python/rules/ZA3019-separate-import-section.md) `separate-import-section` | recommended | Judges every run of imports, in a module or a body, as the formatters do. |
| `ZA0020` Separate the import groups | [`ZA3020`](../../docs/python/rules/ZA3020-separate-import-groups.md) `separate-import-groups` | stanza | The kinds are `from __future__`, `import`, an absolute `from` and a relative `from`, read from the syntax as the C# kinds are. isort and Ruff `I001` remove the line between `import` and `from` unless `lines-between-types` is `1`, so `last-word = "formatter"` turns the rule off. |
| `ZA0022` Separate the file header | [`ZA3022`](../../docs/python/rules/ZA3022-separate-file-header.md) `separate-file-header` | stanza | The header of a Python file is its shebang, its encoding line, the comments that open it, and its module docstring. Above a first statement other than the docstring or an import, the comments end at the last directive that judges the whole file, and a comment below it leads that statement. The C# key `file_header_template`, which gives the exact text of a header, has no counterpart. |
| `ZA0023` Separate a checked stanza | [`ZA3023`](../../docs/python/rules/ZA3023-separate-checked-stanzas.md) `separate-checked-stanzas` | opt-in | Sets a guard chain and the bindings it checks apart. |
| `ZA0024` Separate a narrowing assertion stanza | [`ZA3024`](../../docs/python/rules/ZA3024-separate-narrowing-assertion-stanzas.md) `separate-narrowing-assertion-stanzas` | opt-in | Separates a chain of narrowing assertions and the bindings it checks from the statement above. |
| `ZA0051` Collapse extra blank lines | [`ZA3051`](../../docs/python/rules/ZA3051-collapse-extra-blank-lines.md) `collapse-extra-blank-lines` | minimal | A run keeps one blank line, or two in a gap of the module beside a definition, where Black and `ruff format` write two. The cap has no key, because a cap above the formatters' would fight them. |
| `ZA0052` Gather a run of loose statements | [`ZA3052`](../../docs/python/rules/ZA3052-gather-loose-statements.md) `gather-loose-statements` | stanza | Judges the statements of a module, a function and a block. A jump, an import and a definition are no part of a run. |
| `ZA0053` Gather a run of loose members | [`ZA3053`](../../docs/python/rules/ZA3053-gather-loose-members.md) `gather-loose-members` | stanza | Judges the single-line statements of a class body, because a method is a definition and the formatters own its gaps. |
| `ZA0054` Keep the two units of a container together | [`ZA3054`](../../docs/python/rules/ZA3054-keep-two-units-together.md) `keep-two-units-together` | stanza | Takes priority over `ZA3013` at the gap between the two units. |
| `ZA0055` Keep a run of statements together | [`ZA3055`](../../docs/python/rules/ZA3055-keep-statement-runs-together.md) `keep-statement-runs-together` | opt-in | Judges the runs of the grouping rules that are enabled. |
| `ZA0056` Keep a run of members together | [`ZA3056`](../../docs/python/rules/ZA3056-keep-member-runs-together.md) `keep-member-runs-together` | opt-in | Judges the fields and attributes that `ZA3017` reads as runs. |
| `ZA0057` Keep guard clauses together | [`ZA3057`](../../docs/python/rules/ZA3057-keep-guard-clauses-together.md) `keep-guard-clauses-together` | opt-in | A guard is the guard of `ZA3012`. `ZA3001` separates a guard whose body occupies its own line; a compact `if condition: return` stays single-line. |
| `ZA0058` Keep a guard with its binding | [`ZA3058`](../../docs/python/rules/ZA3058-keep-guard-with-binding.md) `keep-guard-with-binding` | stanza | A binding is an assignment to names rather than a local declaration. A guard is an `if` that jumps or a call that `guard-roots` lists, and an `assert` belongs to `ZA3060`. The rule keeps every binding a guard chain reads, whether `ZA3023` is on or off. |
| `ZA0059` Keep a jump with its binding | [`ZA3059`](../../docs/python/rules/ZA3059-keep-jump-with-binding.md) `keep-jump-with-binding` | opt-in | The jumps are `return` and `raise`, and the jump reads the name in its value, or in the exception or cause of a `raise`. |
| `ZA0060` Keep a narrowing assertion with its binding | [`ZA3060`](../../docs/python/rules/ZA3060-keep-assertion-with-binding.md) `keep-assertion-with-binding` | opt-in | The assertion is an `assert` statement, and `ast` has no flow attributes, so its test narrows by form: the name, `is None`, `is not None`, `isinstance` or their `and`. |
| `ZA0061` Keep dependent bindings together | [`ZA3061`](../../docs/python/rules/ZA3061-keep-dependent-bindings-together.md) `keep-dependent-bindings-together` | opt-in | Plain-name assignments and valued annotations form a chain through immediate initializer value reads; destructuring remains outside. |
| `ZA0062` Keep an initialization with its calls | [`ZA3062`](../../docs/python/rules/ZA3062-keep-initialization-with-calls.md) `keep-initialization-with-calls` | opt-in | A single-name assignment from a call starts its own stanza and joins the call or call chain on that name below it. |
| `ZA0063` Keep an accumulator with its loop | [`ZA3063`](../../docs/python/rules/ZA3063-keep-accumulator-with-loop.md) `keep-accumulator-with-loop` | opt-in | `ast` has no symbols, so a seed reads no name but a callee, or the root of a dotted callee that the file imports. The builders are the methods of the built-in collections, such as `append` and `update`. |
| `ZA0064` Keep a receiver group together | [`ZA3064`](../../docs/python/rules/ZA3064-keep-receiver-groups-together.md) `keep-receiver-groups-together` | opt-in | Keeps selected direct calls and member writes tight while preserving authored sections. |
| `ZA0111` Separate multi-line switch sections | [`ZA3111`](../../docs/python/rules/ZA3111-separate-multi-line-cases.md) `separate-multi-line-cases` | stanza | Judges the `case` clauses of a `match` statement, and the statements around the `match` belong to `ZA3001`. The default half of the [pair](#pairs-and-their-default-halves) with `ZA3112`. |
| `ZA0112` Keep multi-line switch sections together | [`ZA3112`](../../docs/python/rules/ZA3112-keep-multi-line-cases-together.md) `keep-multi-line-cases-together` | opt-in | The tight half of the pair with `ZA3111`. A case that ends in a function or class keeps the blank line Black writes. |
| `ZA0113` Keep single-line switch sections together | [`ZA3113`](../../docs/python/rules/ZA3113-keep-single-line-cases-together.md) `keep-single-line-cases-together` | stanza | The formatters write a case body on its own line, so it matters for a project that runs neither. |
| `ZA0141` Separate multi-line collection elements | [`ZA3141`](../../docs/python/rules/ZA3141-separate-multi-line-collection-elements.md) `separate-multi-line-collection-elements` | stanza | Judges a list, a tuple in parentheses, a set and a dict. Black and `ruff format` remove its blank line, so `last-word = "formatter"` turns it off. The default half of the [pair](#pairs-and-their-default-halves) with `ZA3142`. |
| `ZA0142` Keep multi-line collection elements together | [`ZA3142`](../../docs/python/rules/ZA3142-keep-multi-line-collection-elements-together.md) `keep-multi-line-collection-elements-together` | opt-in | The tight half of the pair with `ZA3141`, which `last-word = "formatter"` turns on at the `stanza` level. |
| `ZA0143` Keep single-line collection elements together | [`ZA3143`](../../docs/python/rules/ZA3143-keep-single-line-collection-elements-together.md) `keep-single-line-collection-elements-together` | minimal | Black and `ruff format` remove the same blank lines, so it matters for a project that runs neither. |
| `ZA0151` Separate multi-line arguments | [`ZA3151`](../../docs/python/rules/ZA3151-separate-multi-line-arguments.md) `separate-multi-line-arguments` | stanza | Judges the arguments of a call and the bases and keywords of a class. Black and `ruff format` remove its blank line, so `last-word = "formatter"` turns it off. The default half of the pair with `ZA3152`. |
| `ZA0152` Keep multi-line arguments together | [`ZA3152`](../../docs/python/rules/ZA3152-keep-multi-line-arguments-together.md) `keep-multi-line-arguments-together` | opt-in | The tight half of the pair with `ZA3151`, which `last-word = "formatter"` turns on at the `stanza` level. |
| `ZA0153` Keep single-line arguments together | [`ZA3153`](../../docs/python/rules/ZA3153-keep-single-line-arguments-together.md) `keep-single-line-arguments-together` | minimal | Black and `ruff format` remove the same blank lines, so it matters for a project that runs neither. |
| `ZA0161` Separate multi-line parameters | [`ZA3161`](../../docs/python/rules/ZA3161-separate-multi-line-parameters.md) `separate-multi-line-parameters` | stanza | Judges the parameters of a function and a lambda, each with its annotation and default. Black and `ruff format` remove its blank line, so `last-word = "formatter"` turns it off. The default half of the pair with `ZA3162`. |
| `ZA0162` Keep multi-line parameters together | [`ZA3162`](../../docs/python/rules/ZA3162-keep-multi-line-parameters-together.md) `keep-multi-line-parameters-together` | opt-in | The tight half of the pair with `ZA3161`, which `last-word = "formatter"` turns on at the `stanza` level. |
| `ZA0163` Keep single-line parameters together | [`ZA3163`](../../docs/python/rules/ZA3163-keep-single-line-parameters-together.md) `keep-single-line-parameters-together` | minimal | Black and `ruff format` remove the same blank lines, so it matters for a project that runs neither. |
| `ZA0201` Separate clause keywords | [`ZA3201`](../../docs/python/rules/ZA3201-separate-clause-keywords.md) `separate-clause-keywords` | opt-in | The keywords are `elif`, `else`, `except` and `finally`, and the block above has no closing brace. |
| `ZA0202` Keep clause keywords adjacent | [`ZA3202`](../../docs/python/rules/ZA3202-keep-clause-keywords-adjacent.md) `keep-clause-keywords-adjacent` | minimal | The default half of the [pair](#pairs-and-their-default-halves) with `ZA3201`. |
| `ZA0203` Remove brace padding | [`ZA3203`](../../docs/python/rules/ZA3203-remove-block-padding.md) `remove-block-padding` | minimal | Judges the gap below a block header, since Python has no closing brace. `ruff format` keeps the blank line under `def`, and Black keeps it under every header. |
| `ZA0401` Separate a region marker | [`ZA3401`](../../docs/python/rules/ZA3401-separate-region-markers.md) `separate-region-markers` | stanza | `region-padding` carries over `stanza_region_padding`. The page of the rule defines a marker. |
| `ZA0403` Separate a suppression block | [`ZA3403`](../../docs/python/rules/ZA3403-separate-suppression-blocks.md) `separate-suppression-blocks` | stanza | A block is a `# fmt: off` and `# fmt: on` pair, or a `# pylint: disable` and the `# pylint: enable` of the same messages. `suppression-block-padding` carries over `stanza_suppression_block_padding`. |
| `ZA0404` Remove directive block padding | [`ZA3404`](../../docs/python/rules/ZA3404-remove-suppression-block-padding.md) `remove-suppression-block-padding` | stanza | Removes the blank lines inside a `tight` suppression block only. A Python region has no directive, and `ZA3401` writes no blank line inside a `tight` region but removes none. |
| `ZA0405` Name the closing region directive | [`ZA3405`](../../docs/python/rules/ZA3405-name-closing-region-marker.md) `name-closing-region-marker` | stanza | Copies the name of the `# region` comment to its `# endregion` comment. |
| `ZA0407` Remove empty regions | [`ZA3407`](../../docs/python/rules/ZA3407-remove-empty-regions.md) `remove-empty-regions` | stanza | Removes a pair of markers with nothing but blank lines or empty regions between them. |
| `ZA0501` Name the arguments of a call | [`ZA3501`](../../docs/python/rules/ZA3501-name-call-arguments.md) `name-call-arguments` | stanza | Names a call only where the callee can be read from source, without importing or running code. A call through a value, a builtin or a callee whose decorator may change its signature stays as written. Python allows no positional argument after a name, so every argument after the first one named takes a name too. |
| `ZA0502` Name the literal arguments of a call | [`ZA3502`](../../docs/python/rules/ZA3502-name-literal-arguments.md) `name-literal-arguments` | stanza | Names `True`, `False` and `None` under the same reading of the callee, and the arguments after the first one it names. Ruff `FBT003` reports a `True` or `False` passed positionally and writes no name. |
| `ZA0701` Keep an attribute with its declaration | [`ZA3701`](../../docs/python/rules/ZA3701-keep-decorator-with-definition.md) `keep-decorator-with-definition` | minimal | Judges the decorators of a function and a class. Black and `ruff format` remove the same blank lines, and pycodestyle `E304` reports one. |
| `ZA0905` Keep a documentation comment with its declaration | [`ZA3905`](../../docs/python/rules/ZA3905-keep-docstring-with-body.md) `keep-docstring-with-body` | recommended | Judges the gap below a function docstring, in every body. The formatters own the gap below a module or class docstring. The default half of the [pair](#pairs-and-their-default-halves) with `ZA3801`. |

The binding rules each pair a binding with one kind of statement that consumes it.
[Relationship rationale](Relationship-rationale.md) says why no rule joins a binding to every statement that reads it,
and which other layouts the relationship rules leave out.

A `pass` statement needs no rule. It meets a gap only when it stands beside another statement,
where it is redundant and Ruff `PIE790` removes it, and it does not jump, so `ZA3013` does not judge it.

## Python only

| Python rule | Level | Why Python alone has it |
| --- | --- | --- |
| [`ZA3801`](../../docs/python/rules/ZA3801-separate-docstring-from-body.md) `separate-docstring-from-body` | opt-in | The separating half of the pair with `ZA3905`. The other languages put a documentation comment above its declaration, so none has a docstring in the body to separate. |
| [`ZA3802`](../../docs/python/rules/ZA3802-separate-class-docstring.md) `separate-class-docstring` | minimal | A class docstring opens the class body, so the blank line goes inside the class. |

## Covered by a rule above or by Python itself

| C# rule | Decision |
| --- | --- |
| `ZA0018` Separate modifier groups | Not needed, because Python has no modifiers; a decorated method is a definition. |
| `ZA0015` Separate a documented sibling | Not needed, because Python has no documentation comment above a unit, as a docstring sits in the body; `ZA3016` keeps counting every comment. |
| `ZA0101` to `ZA0103` accessors | Not needed, because a property is a definition and the formatters own the gaps beside it. |
| `ZA0204` Remove switch label padding | Covered by `ZA3203`, which removes the blank lines between a `case` line and the first line of its body, as it does under every block header. |
| `ZA0121` to `ZA0123`, `ZA0131` to `ZA0133`, `ZA0171` to `ZA0173` | No such construct: Python has no switch expression, object initializer or declarator list. |

## Declined

These rules stay out because a formatter undoes their fix, their trigger has no reliable definition, or their finding has no edit at all.

| C# rule | Reason |
| --- | --- |
| `ZA0199` Remove the trailing comma | Black writes the comma back whenever it splits a collection one item per line, and Ruff keeps the comma a file has, so a removal fights both formatters. |
| JS `separate-test-blocks` | The Python counterpart has no reliable definition of the line that acts in a test. The formatters already separate top-level test functions, and `ZA3005` separates the run of assertions. |
| `ZA1005` Shorten a long condition, `ZA1006` Break up a long else-if chain, `ZA1007` Break up a long ternary chain | The three only count operators or branches and have no fix, and a finding of Python Stanza is always an edit. `check` exits with 1 for a finding, so it would report something `fix` cannot settle. Ruff `PLR0916`, a preview rule, counts the operators of an `if` condition, and `PLR0912` counts the branches of a whole function. No Ruff rule counts a chain of conditional expressions. |

## Not needed

| C# rule | Owner in the Python toolchain |
| --- | --- |
| `ZA0011` Separate local function runs | Black and `ruff format` write a nested `def` over several lines, apart from a `...` stub, so a run of single-line local functions does not occur and the formatters own the gaps around a nested function. |
| `ZA0021` Separate the file-scoped namespace | No such construct: a Python module has no namespace declaration. |
| `ZA0065` Keep a backing field with its property | Python usually sets the attribute in `__init__`, so there is no field declaration beside the property. |
| `ZA0196`, `ZA0197` Trailing pattern comma | Black and `ruff format` own the commas in Python match patterns. |
| `ZA0198` Add a trailing comma | Black and `ruff format` with the magic trailing comma, and Ruff `COM812`. |
| `ZA0205` Empty blocks | No such construct: an empty block is a `pass` statement, so no pair of braces exists to join. |
| `ZA0206`, `ZA0207` Braces | No braces. |
| `ZA0301` to `ZA0307` Member bodies | No expression bodies: a `def` has a block body, and `ruff format` writes a single-line `def` on separate lines, apart from a `...` stub. |
| `ZA0402` and `ZA0406` Directives | No Python counterpart. |
| `ZA0503` Remove a redundant argument name | Removing a keyword makes the argument positional, which fails for a keyword-only parameter and rewrites a name the author chose. `named-argument-match` already lets `ZA3501` leave a leading identifier of its parameter's name unnamed. |
| `ZA0601` Remove the else after a jump | Ruff `RET505`, `RET506`, `RET507` and `RET508`. |
| `ZA0602` Merge nested if statements | Ruff `SIM102`. |
| `ZA0651`, `ZA0652` Null checks | Ruff `E711`, which reports `== None` and `!= None` and asks for `is None`. `E712` checks `True` and `False`, not `None`. |
| `ZA0702`, `ZA0703` Attribute lists | No such construct: each decorator stands on its own, so no list holds several to join or split. |
| `ZA0901` to `ZA0914` Documentation comments, apart from `ZA0905` | Ruff `D` rules and `ruff format` own the layout and punctuation of a docstring; `pydoclint` is not run here. Python docstrings have no XML tags, so `ZA0902`, `ZA0904`, `ZA0906` to `ZA0909` and `ZA0912` to `ZA0914` have no counterpart. |
| `ZA0951`, `ZA0952` Comment markers | pycodestyle `E262`, `E265` and `E266` for `ZA0951`. `ZA0952` has no counterpart, since Python has no `/* */` comment. |
| `ZA0953` Trailing comment | pycodestyle `E261`, and the formatters. |
| `ZA1001` to `ZA1003` Size | Ruff `E501` for the line length, `PLR0915` for the statements of a member and `PLR0913` for the parameters. |
| `ZA1004` Flatten deeply nested code | Ruff `PLR1702`, a preview rule that needs `--preview`, and pylint. |
| `ZA1101` Use a known Stanza key | Python Stanza itself: `config_from_table` refuses an unknown key of `[tool.stanza]`. |
| `ZA1102` Use a valid Stanza value | Python Stanza raises `ConfigError` when `config_from_table` finds an invalid value in `[tool.stanza]`. |
| `ZA1103` Report the survey counts | Only the [C# analyzer](../../docs/csharp/rules/ZA1103-Report-the-survey-counts.md) reports survey counts. |
| `ZA2001` to `ZA2010` Markup | No markup in Python code. |

## One owner per gap

A gap is the space between two neighboring units of a container, such as two statements of a function body.
The call rules own no gap, so the [list for calls](#one-owner-per-call) is separate.
Several rules can ask for a blank line at one gap, so a [shared analysis](Architecture.md#shared-analysis) assigns the gap to the first enabled rule in this order:

1. `ZA3401` `separate-region-markers`
2. `ZA3403` `separate-suppression-blocks`
3. `ZA3022` `separate-file-header`
4. `ZA3019` `separate-import-section`
5. `ZA3020` `separate-import-groups`
6. `ZA3001` `separate-multi-line-constructs`
7. `ZA3111` `separate-multi-line-cases`
8. `ZA3016` `separate-commented-siblings`
9. `ZA3201` `separate-clause-keywords`
10. `ZA3014` `separate-base-call`
11. `ZA3012` `separate-guard-clauses`
12. `ZA3023` `separate-checked-stanzas`
13. `ZA3024` `separate-narrowing-assertion-stanzas`
14. `ZA3013` `separate-jump-statements`
15. `ZA3017` `separate-member-groups`
16. `ZA3802` `separate-class-docstring`
17. `ZA3801` `separate-docstring-from-body`
18. `ZA3002` `separate-declaration-runs`
19. `ZA3003` `separate-same-type-declaration-runs`
20. `ZA3004` `separate-invocation-runs`
21. `ZA3005` `separate-assertion-runs`
22. `ZA3006` `separate-await-runs`
23. `ZA3007` `separate-yield-runs`
24. `ZA3008` `separate-subscription-runs`
25. `ZA3009` `separate-assignment-runs`
26. `ZA3010` `separate-receiver-groups`

`ZA3401` and `ZA3403` own the lines they write beside a marker, not the gap, as [Architecture](Architecture.md#shared-analysis) says,
so another rule still writes its own blank line elsewhere in the gap.

A rule that is off hands its gaps to the next rule that asks for them, as in the C# analyzers.
Only the report moves, because the rules of this list write the same blank line, so the order never changes the fixed text.

`ZA3054` takes priority over the list at the gap between the only two single-line units of a container.
When it is disabled or silenced, only [`ZA3013`](../../docs/python/rules/ZA3013-separate-jump-statements.md#options)
can add a blank line there, before an unrelated value return.

The element rules, `ZA3141` to `ZA3163`, are outside the list too.
They judge the gaps between the elements of a list between brackets, which no rule of a body judges,
so they share no gap with the rules above. Each gap of a list has one of them as its owner:
the tight half of its pair while that half is on, else the separating half, or the single-line rule between two single-line elements.

## Rules that remove a blank line

A rule that removes a blank line owns a gap that holds blank lines and nothing else, and the rules above own the gaps that hold none.
The first enabled rule of this list that asks for a gap reports it, and `ZA3054` comes first:

- `ZA3054` `keep-two-units-together`, `ZA3202` `keep-clause-keywords-adjacent`,
  `ZA3112` `keep-multi-line-cases-together` and `ZA3113` `keep-single-line-cases-together` keep two units together.
  A gap they ask for is no gap a rule above may ask for, so the gap settles on the tight text.
- The keep rules `ZA3060` `keep-assertion-with-binding`, `ZA3057` `keep-guard-clauses-together`,
  `ZA3059` `keep-jump-with-binding`, `ZA3058` `keep-guard-with-binding`, `ZA3063` `keep-accumulator-with-loop`,
  `ZA3062` `keep-initialization-with-calls`, `ZA3064` `keep-receiver-groups-together`
  and `ZA3061` `keep-dependent-bindings-together` keep a group of related statements together.
  They still win a gap over separating rules when `ZA3054` is disabled or silenced.
- `ZA3203` `remove-block-padding` judges the gap below a block header, which is no gap between two statements,
  so no other rule asks for it.
- `ZA3905` `keep-docstring-with-body` judges the gap below a function docstring, which is no gap between two statements,
  so only `ZA3801`, its other half, asks for it, and `ZA3054` leaves it.
- `ZA3055` `keep-statement-runs-together`, `ZA3056` `keep-member-runs-together`,
  `ZA3052` `gather-loose-statements` and `ZA3053` `gather-loose-members` keep a run.
  They yield every gap that a rule above asks for.
- `ZA3142`, `ZA3143`, `ZA3152`, `ZA3153`, `ZA3162` and `ZA3163` judge the gaps between the elements of a list,
  which no other rule asks for, as [One owner per gap](#one-owner-per-gap) says.
- `ZA3701` `keep-decorator-with-definition` judges the gaps below a decorator, which lie inside a definition,
  so no other rule asks for them.
- `ZA3051` `collapse-extra-blank-lines` judges every run of blank lines and never removes the last one,
  so no rule that writes a blank line asks for what it removes.
- `ZA3051` leaves a run that another rule removes or writes into in the same pass to that rule, and the next pass judges what is left.

### Separation a keep rule displaces

A keep rule among `ZA3057` to `ZA3064` wins a gap that a rule above asks to separate.
That blank line moves above the first unit of the kept group instead, so the group stays one stanza apart from the code above it.

- The blank line does not move when the group opens its body, when a comment stands in the gap above the group,
  or when a formatter, another keep rule, `ZA3055` or `ZA3056` holds that gap.
- `ZA3052` and `ZA3053` never gather across a blank line that moved,
  and read a gap a keep rule joins as tight, so no unit of a kept group is a loose unit.
- A `# noqa` that silences the keep rule at a gap, blank or tight, moves nothing and hands the gap on, as a C# pragma does.
  The gap is judged as if the rule were off, so another rule may write or remove its blank line.
- That `# noqa` trails the first line of the statement below the gap. On a single-line statement it is also a comment
  in the gap below, so no rule removes a blank line there.
- A file-wide `# ruff: noqa` or `# flake8: noqa` that names a rule that removes a blank line turns the rule off for the file.
  One that names a rule that adds a blank line or a call rule silences its findings and hands none of its gaps on, as a line `# noqa` does.

## Pairs and their default halves

A pair is two rules that judge one gap in opposite ways, a separating rule and its tight rule, and a gap has one owner.
The default half owns the gap while `enable` names neither half, if the level holds that half.

| Gap | Halves | Default half | Owner when both are enabled |
| --- | --- | --- | --- |
| The blank line before a clause keyword | [`ZA3201`](../../docs/python/rules/ZA3201-separate-clause-keywords.md) and [`ZA3202`](../../docs/python/rules/ZA3202-keep-clause-keywords-adjacent.md) | `ZA3202` | `ZA3202` |
| The blank line below a function docstring | [`ZA3801`](../../docs/python/rules/ZA3801-separate-docstring-from-body.md) and [`ZA3905`](../../docs/python/rules/ZA3905-keep-docstring-with-body.md) | `ZA3905` | `ZA3905` |
| The blank line between two `case` clauses when either spans several lines | [`ZA3111`](../../docs/python/rules/ZA3111-separate-multi-line-cases.md) and [`ZA3112`](../../docs/python/rules/ZA3112-keep-multi-line-cases-together.md) | `ZA3111` | `ZA3112` |
| The blank line between two collection elements when either spans several lines | [`ZA3141`](../../docs/python/rules/ZA3141-separate-multi-line-collection-elements.md) and [`ZA3142`](../../docs/python/rules/ZA3142-keep-multi-line-collection-elements-together.md) | `ZA3141` | `ZA3142` |
| The blank line between two arguments when either spans several lines | [`ZA3151`](../../docs/python/rules/ZA3151-separate-multi-line-arguments.md) and [`ZA3152`](../../docs/python/rules/ZA3152-keep-multi-line-arguments-together.md) | `ZA3151` | `ZA3152` |
| The blank line between two parameters when either spans several lines | [`ZA3161`](../../docs/python/rules/ZA3161-separate-multi-line-parameters.md) and [`ZA3162`](../../docs/python/rules/ZA3162-keep-multi-line-parameters-together.md) | `ZA3161` | `ZA3162` |

- Naming a rule of a pair in `enable` or `--enable` removes the other one from the level,
  so naming `ZA3201` turns `ZA3202` off and naming `ZA3112` turns `ZA3111` off.
- Naming both rules of a pair keeps both, and the tight half owns the gap: the separating half writes nothing there and the file ends up tight.
- The default halves come from the levels: `ZA3202` from `minimal`, `ZA3905` from `recommended`,
  and `ZA3111`, `ZA3141`, `ZA3151` and `ZA3161` from `stanza`, so the `none` level leaves every gap of a pair to no rule.
- `last-word = "formatter"` swaps the default half of the element pairs for the tight half at the `stanza` level,
  as [Working with formatters](../../docs/python/Working-with-formatters.md#who-has-the-last-word) says.
- `disable = ["ZA3111"]` leaves the gaps between two multi-line `case` clauses as written, and `ZA3112` and `ZA3113` keep judging theirs.
- `check`, `fix`, `format` and the flake8 plugin report no conflict when both halves are enabled, because they apply the owner and say nothing else.
- A line `# noqa` that silences the owner hands the gap on, so the other half judges it as if the owner were off.
- `ZA3054` and `ZA3013` form no pair. Enabling `ZA3013` leaves `ZA3054` in force at a level that enables it.
- `ZA3113`, `ZA3143`, `ZA3153`, `ZA3163`, `ZA3701` and `ZA3051` are in no pair:
  no separating rule asks for the gaps they judge.

## One owner per call

A call has one owner, the first enabled call rule that plans names for it.
`ZA3501` `name-call-arguments` comes first and plans the names of a call that passes at least `named-argument-min-arguments` arguments.
`ZA3502` `name-literal-arguments` plans the names from the first literal of a call that `ZA3501` leaves.

- A rule that is off plans nothing, so the next rule can own the call.
- A line `# noqa` that silences the owner leaves the call unnamed, and the other rule does not take it over.
- `named-argument-ignore` removes a call before any rule plans it.
- The call rules write no blank line and own no gap, so they never meet the rules above.
