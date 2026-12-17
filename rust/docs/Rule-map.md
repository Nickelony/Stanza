# Rule map

Stanza for Rust and Stanza for Lua mirror these C# rules, and this page says which rule maps to which and what differs.
The Rust and Lua rules lay out blank lines, because `rustfmt` and StyLua keep what a file has between statements and add none.

## Naming

A rule takes the name of its [JS rule](../../js/eslint-plugin/docs/Rule-map.md#naming),
and a rule with no JS rule takes its name from the [Python rule](../../py/docs/Rule-map.md#naming).
Some rules take the Rust word for what they read instead:

- `separate-item-groups`, where JS has `separate-member-groups`, because the rule reads the items of a file, a `mod` or an `impl`.
- `separate-visibility-groups`, where JS has `separate-modifier-groups`, because the rule reads `pub` and its kin, which Rust calls visibility.
- `keep-doc-comment-with-item`, where JS has `keep-jsdoc-block-with-declaration`, because Rust documents an item with a doc comment.
- `keep-attribute-with-item`, where JS has `keep-decorator-with-declaration` and Python `keep-decorator-with-definition`,
  because Rust marks an item with an attribute.
- `keep-multi-line-match-arms-together`, which neither JS nor Python has, takes the words of `ZA0122` and the Rust word `match`,
  as its partner `separate-multi-line-match-arms` does.

The list rules use `elements` for the kinds of list they judge together, which JS judges separately.
`keep-member-runs-together` keeps the JS name, because it reads the fields and variants of a type beside its items.

Lua names the doc comment rule `keep-doc-comment-with-declaration`, the JS name with the Lua word "doc comment",
because Lua has no items.
It names the rule for the fields of a table `separate-multi-line-table-fields`,
because `separate-multi-line-arguments` reads the other list that Rust `separate-multi-line-elements` covers.
The Rule column gives the Rust name where Rust has a rule of its own and the Lua name elsewhere.
A cell that starts with "Part of" points to a rule whose own row gives its level.

The Rust and Lua tools are configured and silenced by name, as in `// stanza: ignore remove-block-padding`,
so the name is the identity and no rule has a code.
The pages show the name and the level.

## Mirrored

The Level column gives the first level that enables the rule in Rust and Lua.
`separate-multi-line-tail-expressions` has no C# counterpart and is opt-in, so no level turns it on.
Lua's `separate-multi-line-arguments` is opt-in where `ZA0151` is Stanza, because StyLua removes the line it writes.

`separate-documented-fields-and-variants` sits at Stanza because a team may keep the members of a type tight.
It has no Lua rule, because Lua declares no struct or enum whose fields and variants a doc comment would document.

### Layout

#### Blank lines

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `separate-multi-line-constructs` | stanza | `ZA0001` | [`ZA3001`](../../docs/python/rules/ZA3001-separate-multi-line-constructs.md) | [`separate-multi-line-constructs`](../../docs/js/rules/separate-multi-line-constructs.md) | [`separate-multi-line-constructs`](../../docs/rust/rules/separate-multi-line-constructs.md) | [`separate-multi-line-constructs`](../../docs/lua/rules/separate-multi-line-constructs.md) |
| `separate-multi-line-fields-and-variants` | stanza | `ZA0001` | [`ZA3001`](../../docs/python/rules/ZA3001-separate-multi-line-constructs.md) | [`separate-multi-line-constructs`](../../docs/js/rules/separate-multi-line-constructs.md), [`separate-multi-line-enum-members`](../../docs/js/rules/separate-multi-line-enum-members.md) | [`separate-multi-line-fields-and-variants`](../../docs/rust/rules/separate-multi-line-fields-and-variants.md) | None |
| `separate-guard-clauses` | stanza | `ZA0012` | [`ZA3012`](../../docs/python/rules/ZA3012-separate-guard-clauses.md) | [`separate-guard-clauses`](../../docs/js/rules/separate-guard-clauses.md) | [`separate-guard-clauses`](../../docs/rust/rules/separate-guard-clauses.md) | [`separate-guard-clauses`](../../docs/lua/rules/separate-guard-clauses.md) |
| `separate-checked-stanzas` | opt-in | `ZA0023` | [`ZA3023`](../../docs/python/rules/ZA3023-separate-checked-stanzas.md) | [`separate-checked-stanzas`](../../docs/js/rules/separate-checked-stanzas.md) | [`separate-checked-stanzas`](../../docs/rust/rules/separate-checked-stanzas.md) | [`separate-checked-stanzas`](../../docs/lua/rules/separate-checked-stanzas.md) |
| `separate-jump-statements` | stanza | `ZA0013` | [`ZA3013`](../../docs/python/rules/ZA3013-separate-jump-statements.md) | [`separate-jump-statements`](../../docs/js/rules/separate-jump-statements.md) | [`separate-jump-statements`](../../docs/rust/rules/separate-jump-statements.md) | [`separate-jump-statements`](../../docs/lua/rules/separate-jump-statements.md) |
| `separate-commented-siblings` | stanza | `ZA0016` | [`ZA3016`](../../docs/python/rules/ZA3016-separate-commented-siblings.md) | [`separate-commented-siblings`](../../docs/js/rules/separate-commented-siblings.md) | [`separate-commented-siblings`](../../docs/rust/rules/separate-commented-siblings.md) | [`separate-commented-siblings`](../../docs/lua/rules/separate-commented-siblings.md) |
| `separate-documented-siblings` | stanza | `ZA0015` | None | [`separate-documented-siblings`](../../docs/js/rules/separate-documented-siblings.md) | [`separate-documented-siblings`](../../docs/rust/rules/separate-documented-siblings.md) | [`separate-documented-siblings`](../../docs/lua/rules/separate-documented-siblings.md) |
| `separate-documented-fields-and-variants` | stanza | `ZA0015` | None | [`separate-documented-siblings`](../../docs/js/rules/separate-documented-siblings.md) | [`separate-documented-fields-and-variants`](../../docs/rust/rules/separate-documented-fields-and-variants.md) | None |
| `separate-narrowing-assertion-stanzas` | opt-in | `ZA0024` | [`ZA3024`](../../docs/python/rules/ZA3024-separate-narrowing-assertion-stanzas.md) | [`separate-narrowing-assertion-stanzas`](../../docs/js/rules/separate-narrowing-assertion-stanzas.md) | None | [`separate-narrowing-assertion-stanzas`](../../docs/lua/rules/separate-narrowing-assertion-stanzas.md) |
| `separate-multi-line-tail-expressions` | opt-in | None | None | None | [`separate-multi-line-tail-expressions`](../../docs/rust/rules/separate-multi-line-tail-expressions.md) | None |
| `collapse-extra-blank-lines` | minimal | `ZA0051` | [`ZA3051`](../../docs/python/rules/ZA3051-collapse-extra-blank-lines.md) | [`collapse-extra-blank-lines`](../../docs/js/rules/collapse-extra-blank-lines.md) | [`collapse-extra-blank-lines`](../../docs/rust/rules/collapse-extra-blank-lines.md) | [`collapse-extra-blank-lines`](../../docs/lua/rules/collapse-extra-blank-lines.md) |

#### Runs

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `separate-declaration-runs` | stanza | `ZA0002` | [`ZA3002`](../../docs/python/rules/ZA3002-separate-declaration-runs.md) | [`separate-declaration-runs`](../../docs/js/rules/separate-declaration-runs.md) | [`separate-declaration-runs`](../../docs/rust/rules/separate-declaration-runs.md) | [`separate-declaration-runs`](../../docs/lua/rules/separate-declaration-runs.md) |
| `separate-invocation-runs` | stanza | `ZA0004` | [`ZA3004`](../../docs/python/rules/ZA3004-separate-invocation-runs.md) | [`separate-invocation-runs`](../../docs/js/rules/separate-invocation-runs.md) | [`separate-invocation-runs`](../../docs/rust/rules/separate-invocation-runs.md) | [`separate-invocation-runs`](../../docs/lua/rules/separate-invocation-runs.md) |
| `separate-assertion-runs` | stanza | `ZA0005` | [`ZA3005`](../../docs/python/rules/ZA3005-separate-assertion-runs.md) | [`separate-assertion-runs`](../../docs/js/rules/separate-assertion-runs.md) | [`separate-assertion-runs`](../../docs/rust/rules/separate-assertion-runs.md) | [`separate-assertion-runs`](../../docs/lua/rules/separate-assertion-runs.md) |
| `separate-await-runs` | stanza | `ZA0006` | [`ZA3006`](../../docs/python/rules/ZA3006-separate-await-runs.md) | [`separate-await-runs`](../../docs/js/rules/separate-await-runs.md) | [`separate-await-runs`](../../docs/rust/rules/separate-await-runs.md) | None |
| `separate-assignment-runs` | stanza | `ZA0009` | [`ZA3009`](../../docs/python/rules/ZA3009-separate-assignment-runs.md) | [`separate-assignment-runs`](../../docs/js/rules/separate-assignment-runs.md) | [`separate-assignment-runs`](../../docs/rust/rules/separate-assignment-runs.md) | [`separate-assignment-runs`](../../docs/lua/rules/separate-assignment-runs.md) |
| `separate-receiver-groups` | opt-in | `ZA0010` | [`ZA3010`](../../docs/python/rules/ZA3010-separate-receiver-groups.md) | [`separate-receiver-groups`](../../docs/js/rules/separate-receiver-groups.md) | [`separate-receiver-groups`](../../docs/rust/rules/separate-receiver-groups.md) | [`separate-receiver-groups`](../../docs/lua/rules/separate-receiver-groups.md) |
| `separate-local-function-runs` | stanza | `ZA0011` | None | None | [`separate-local-function-runs`](../../docs/rust/rules/separate-local-function-runs.md) | [`separate-local-function-runs`](../../docs/lua/rules/separate-local-function-runs.md) |
| `separate-item-groups` | stanza | `ZA0017` | [`ZA3017`](../../docs/python/rules/ZA3017-separate-member-groups.md) | [`separate-member-groups`](../../docs/js/rules/separate-member-groups.md) | [`separate-item-groups`](../../docs/rust/rules/separate-item-groups.md) | None |
| `separate-visibility-groups` | stanza | `ZA0018` | None | [`separate-modifier-groups`](../../docs/js/rules/separate-modifier-groups.md) | [`separate-visibility-groups`](../../docs/rust/rules/separate-visibility-groups.md) | None |

#### Imports and headers

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `separate-import-section` | stanza in Rust, recommended in Lua | `ZA0019` | [`ZA3019`](../../docs/python/rules/ZA3019-separate-import-section.md) | [`separate-import-section`](../../docs/js/rules/separate-import-section.md) | [`separate-import-section`](../../docs/rust/rules/separate-import-section.md) | [`separate-import-section`](../../docs/lua/rules/separate-import-section.md) |
| `separate-import-groups` | stanza | `ZA0020` | [`ZA3020`](../../docs/python/rules/ZA3020-separate-import-groups.md) | [`separate-import-groups`](../../docs/js/rules/separate-import-groups.md) | [`separate-import-groups`](../../docs/rust/rules/separate-import-groups.md) | None |
| `separate-file-header` | stanza | `ZA0022` | [`ZA3022`](../../docs/python/rules/ZA3022-separate-file-header.md) | [`separate-file-header`](../../docs/js/rules/separate-file-header.md) | [`separate-file-header`](../../docs/rust/rules/separate-file-header.md) | [`separate-file-header`](../../docs/lua/rules/separate-file-header.md) |

#### Keepers

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `gather-loose-statements` | stanza | `ZA0052` | [`ZA3052`](../../docs/python/rules/ZA3052-gather-loose-statements.md) | [`gather-loose-statements`](../../docs/js/rules/gather-loose-statements.md) | [`gather-loose-statements`](../../docs/rust/rules/gather-loose-statements.md) | [`gather-loose-statements`](../../docs/lua/rules/gather-loose-statements.md) |
| `gather-loose-members` | stanza | `ZA0053` | [`ZA3053`](../../docs/python/rules/ZA3053-gather-loose-members.md) | [`gather-loose-members`](../../docs/js/rules/gather-loose-members.md) | [`gather-loose-members`](../../docs/rust/rules/gather-loose-members.md) | None |
| `keep-two-units-together` | stanza | `ZA0054` | [`ZA3054`](../../docs/python/rules/ZA3054-keep-two-units-together.md) | [`keep-two-units-together`](../../docs/js/rules/keep-two-units-together.md) | [`keep-two-units-together`](../../docs/rust/rules/keep-two-units-together.md) | [`keep-two-units-together`](../../docs/lua/rules/keep-two-units-together.md) |
| `keep-statement-runs-together` | opt-in | `ZA0055` | [`ZA3055`](../../docs/python/rules/ZA3055-keep-statement-runs-together.md) | [`keep-statement-runs-together`](../../docs/js/rules/keep-statement-runs-together.md) | [`keep-statement-runs-together`](../../docs/rust/rules/keep-statement-runs-together.md) | [`keep-statement-runs-together`](../../docs/lua/rules/keep-statement-runs-together.md) |
| `keep-member-runs-together` | opt-in | `ZA0056` | [`ZA3056`](../../docs/python/rules/ZA3056-keep-member-runs-together.md) | [`keep-member-runs-together`](../../docs/js/rules/keep-member-runs-together.md) | [`keep-member-runs-together`](../../docs/rust/rules/keep-member-runs-together.md) | None |
| `keep-guard-clauses-together` | opt-in | `ZA0057` | [`ZA3057`](../../docs/python/rules/ZA3057-keep-guard-clauses-together.md) | [`keep-guard-clauses-together`](../../docs/js/rules/keep-guard-clauses-together.md) | [`keep-guard-clauses-together`](../../docs/rust/rules/keep-guard-clauses-together.md) | [`keep-guard-clauses-together`](../../docs/lua/rules/keep-guard-clauses-together.md) |
| `keep-guard-with-binding` | opt-in | `ZA0058` | [`ZA3058`](../../docs/python/rules/ZA3058-keep-guard-with-binding.md) | [`keep-guard-with-binding`](../../docs/js/rules/keep-guard-with-binding.md) | [`keep-guard-with-binding`](../../docs/rust/rules/keep-guard-with-binding.md) | [`keep-guard-with-binding`](../../docs/lua/rules/keep-guard-with-binding.md) |
| `keep-jump-with-binding` | opt-in | `ZA0059` | [`ZA3059`](../../docs/python/rules/ZA3059-keep-jump-with-binding.md) | [`keep-jump-with-binding`](../../docs/js/rules/keep-jump-with-binding.md) | [`keep-jump-with-binding`](../../docs/rust/rules/keep-jump-with-binding.md) | [`keep-jump-with-binding`](../../docs/lua/rules/keep-jump-with-binding.md) |
| `keep-assertion-with-binding` | opt-in | `ZA0060` | [`ZA3060`](../../docs/python/rules/ZA3060-keep-assertion-with-binding.md) | [`keep-assertion-with-binding`](../../docs/js/rules/keep-assertion-with-binding.md) | None | [`keep-assertion-with-binding`](../../docs/lua/rules/keep-assertion-with-binding.md) |
| `keep-dependent-bindings-together` | opt-in | `ZA0061` | [`ZA3061`](../../docs/python/rules/ZA3061-keep-dependent-bindings-together.md) | [`keep-dependent-bindings-together`](../../docs/js/rules/keep-dependent-bindings-together.md) | [`keep-dependent-bindings-together`](../../docs/rust/rules/keep-dependent-bindings-together.md) | [`keep-dependent-bindings-together`](../../docs/lua/rules/keep-dependent-bindings-together.md) |
| `keep-initialization-with-calls` | opt-in | `ZA0062` | [`ZA3062`](../../docs/python/rules/ZA3062-keep-initialization-with-calls.md) | [`keep-initialization-with-calls`](../../docs/js/rules/keep-initialization-with-calls.md) | [`keep-initialization-with-calls`](../../docs/rust/rules/keep-initialization-with-calls.md) | [`keep-initialization-with-calls`](../../docs/lua/rules/keep-initialization-with-calls.md) |
| `keep-accumulator-with-loop` | opt-in | `ZA0063` | [`ZA3063`](../../docs/python/rules/ZA3063-keep-accumulator-with-loop.md) | [`keep-accumulator-with-loop`](../../docs/js/rules/keep-accumulator-with-loop.md) | [`keep-accumulator-with-loop`](../../docs/rust/rules/keep-accumulator-with-loop.md) | [`keep-accumulator-with-loop`](../../docs/lua/rules/keep-accumulator-with-loop.md) |
| `keep-receiver-groups-together` | opt-in | `ZA0064` | [`ZA3064`](../../docs/python/rules/ZA3064-keep-receiver-groups-together.md) | [`keep-receiver-groups-together`](../../docs/js/rules/keep-receiver-groups-together.md) | [`keep-receiver-groups-together`](../../docs/rust/rules/keep-receiver-groups-together.md) | [`keep-receiver-groups-together`](../../docs/lua/rules/keep-receiver-groups-together.md) |

#### List elements

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `separate-multi-line-match-arms` | stanza | `ZA0121` | None | None | [`separate-multi-line-match-arms`](../../docs/rust/rules/separate-multi-line-match-arms.md) | None |
| `keep-multi-line-match-arms-together` | opt-in | `ZA0122` | None | None | [`keep-multi-line-match-arms-together`](../../docs/rust/rules/keep-multi-line-match-arms-together.md) | None |
| `keep-single-line-match-arms-together` | stanza | `ZA0123` | None | None | [`keep-single-line-match-arms-together`](../../docs/rust/rules/keep-single-line-match-arms-together.md) | None |
| `separate-multi-line-elements` | stanza | `ZA0131`, `ZA0141`, `ZA0151`, `ZA0161` | [`ZA3141`](../../docs/python/rules/ZA3141-separate-multi-line-collection-elements.md), [`ZA3151`](../../docs/python/rules/ZA3151-separate-multi-line-arguments.md), [`ZA3161`](../../docs/python/rules/ZA3161-separate-multi-line-parameters.md) | [`separate-multi-line-object-members`](../../docs/js/rules/separate-multi-line-object-members.md), [`separate-multi-line-array-elements`](../../docs/js/rules/separate-multi-line-array-elements.md), [`separate-multi-line-arguments`](../../docs/js/rules/separate-multi-line-arguments.md), [`separate-multi-line-parameters`](../../docs/js/rules/separate-multi-line-parameters.md) | [`separate-multi-line-elements`](../../docs/rust/rules/separate-multi-line-elements.md) | [`separate-multi-line-table-fields`](../../docs/lua/rules/separate-multi-line-table-fields.md) |
| `keep-single-line-elements-together` | stanza | `ZA0133`, `ZA0143`, `ZA0153`, `ZA0163` | [`ZA3143`](../../docs/python/rules/ZA3143-keep-single-line-collection-elements-together.md), [`ZA3153`](../../docs/python/rules/ZA3153-keep-single-line-arguments-together.md), [`ZA3163`](../../docs/python/rules/ZA3163-keep-single-line-parameters-together.md) | [`keep-single-line-object-members-together`](../../docs/js/rules/keep-single-line-object-members-together.md), [`keep-single-line-array-elements-together`](../../docs/js/rules/keep-single-line-array-elements-together.md), [`keep-single-line-arguments-together`](../../docs/js/rules/keep-single-line-arguments-together.md), [`keep-single-line-parameters-together`](../../docs/js/rules/keep-single-line-parameters-together.md) | [`keep-single-line-elements-together`](../../docs/rust/rules/keep-single-line-elements-together.md) | [`keep-single-line-elements-together`](../../docs/lua/rules/keep-single-line-elements-together.md) |
| `separate-multi-line-arguments` | opt-in | `ZA0151` | [`ZA3151`](../../docs/python/rules/ZA3151-separate-multi-line-arguments.md) | [`separate-multi-line-arguments`](../../docs/js/rules/separate-multi-line-arguments.md) | Part of [`separate-multi-line-elements`](../../docs/rust/rules/separate-multi-line-elements.md) | [`separate-multi-line-arguments`](../../docs/lua/rules/separate-multi-line-arguments.md) |

#### Clauses and blocks

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `separate-clause-keywords` | opt-in | `ZA0201` | [`ZA3201`](../../docs/python/rules/ZA3201-separate-clause-keywords.md) | None | None | [`separate-clause-keywords`](../../docs/lua/rules/separate-clause-keywords.md) |
| `remove-block-padding` | minimal | `ZA0203` | [`ZA3203`](../../docs/python/rules/ZA3203-remove-block-padding.md) | None | [`remove-block-padding`](../../docs/rust/rules/remove-block-padding.md) | [`remove-block-padding`](../../docs/lua/rules/remove-block-padding.md) |

#### Directives

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `separate-region-markers` | stanza | `ZA0401` | [`ZA3401`](../../docs/python/rules/ZA3401-separate-region-markers.md) | [`separate-region-markers`](../../docs/js/rules/separate-region-markers.md) | [`separate-region-markers`](../../docs/rust/rules/separate-region-markers.md) | [`separate-region-markers`](../../docs/lua/rules/separate-region-markers.md) |
| `separate-suppression-blocks` | stanza | `ZA0403` | [`ZA3403`](../../docs/python/rules/ZA3403-separate-suppression-blocks.md) | [`separate-suppression-blocks`](../../docs/js/rules/separate-suppression-blocks.md) | None | [`separate-suppression-blocks`](../../docs/lua/rules/separate-suppression-blocks.md) |
| `remove-suppression-block-padding` | stanza | `ZA0404` | [`ZA3404`](../../docs/python/rules/ZA3404-remove-suppression-block-padding.md) | [`remove-suppression-block-padding`](../../docs/js/rules/remove-suppression-block-padding.md) | None | [`remove-suppression-block-padding`](../../docs/lua/rules/remove-suppression-block-padding.md) |
| `name-closing-region-marker` | stanza | `ZA0405` | [`ZA3405`](../../docs/python/rules/ZA3405-name-closing-region-marker.md) | [`name-closing-region-marker`](../../docs/js/rules/name-closing-region-marker.md) | [`name-closing-region-marker`](../../docs/rust/rules/name-closing-region-marker.md) | [`name-closing-region-marker`](../../docs/lua/rules/name-closing-region-marker.md) |
| `remove-empty-regions` | stanza | `ZA0407` | [`ZA3407`](../../docs/python/rules/ZA3407-remove-empty-regions.md) | [`remove-empty-regions`](../../docs/js/rules/remove-empty-regions.md) | [`remove-empty-regions`](../../docs/rust/rules/remove-empty-regions.md) | [`remove-empty-regions`](../../docs/lua/rules/remove-empty-regions.md) |

#### Attributes and decorators

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `keep-attribute-with-item` | minimal | `ZA0701` | [`ZA3701`](../../docs/python/rules/ZA3701-keep-decorator-with-definition.md) | [`keep-decorator-with-declaration`](../../docs/js/rules/keep-decorator-with-declaration.md) | [`keep-attribute-with-item`](../../docs/rust/rules/keep-attribute-with-item.md) | None |

#### Documentation comments and docstrings

| Rule | Level | C# | Python | JS | Rust | Lua |
| --- | --- | --- | --- | --- | --- | --- |
| `keep-doc-comment-with-item` | minimal | `ZA0905` | None | [`keep-jsdoc-block-with-declaration`](../../docs/js/rules/keep-jsdoc-block-with-declaration.md) | [`keep-doc-comment-with-item`](../../docs/rust/rules/keep-doc-comment-with-item.md) | [`keep-doc-comment-with-declaration`](../../docs/lua/rules/keep-doc-comment-with-declaration.md) |

## Differences

- `separate-multi-line-constructs` leaves a row of `use` declarations together in Rust, because the row is one block of imports.
  It leaves a multi-line value that ends a block below a single-line statement
  to the opt-in `separate-multi-line-tail-expressions`, which only Rust has.
  Lua has no such row.
- A Rust value is one only where something uses it, so the last `match` of a function with no return type stays with `separate-multi-line-constructs`.
- `separate-declaration-runs` judges `let` statements in Rust and `local` statements in Lua.
  In Rust, `let mut` is a kind apart, `let … else` is a guard and `let _ = f();` is a call.
  The C# rule `ZA0003`, which splits runs by type, has no counterpart in either language.
- `remove-block-padding` reads the statements and items inside braces in Rust, and every block with a statement in Lua.
  Lua keeps the blank line above `until`, as StyLua does.
- In a body that holds only comments, Lua removes only the blank lines above the closer, as StyLua does.
  Rust removes the blank lines beside both braces, so the body reads as one with statements does.
- `rustfmt` keeps the line below the opening brace of a `mod` and both padding lines of an `extern` block, and never writes them back.
- In a body that holds only comments, `rustfmt` also keeps the line below the brace of a `fn`, an `if`, a loop, an `unsafe` block or a closure,
  as [Working with rustfmt](../../docs/rust/Working-with-rustfmt.md#gaps-rustfmt-writes) lists.
- Rules judge no gaps inside a Rust macro body, though [the reader](Architecture.md#model) reads names in arguments.
- `keep-doc-comment-with-item` and `keep-attribute-with-item` read the outer doc comments and attributes of a node
  as [the architecture page](Architecture.md#model) says.
- `separate-multi-line-fields-and-variants` takes the fields and variants out of `separate-multi-line-constructs`,
  so a team can keep them tight alone.
- `keep-single-line-elements-together` and Rust `separate-multi-line-elements` each fold the four C# list rules into one,
  and take no option. JS and Python have separate rules for each kind of list.
- `collapse-extra-blank-lines` reads every gap in Lua too, the fields of a table and the arguments of a call included.
- Lua reads a `local` that holds only `require` calls at the top of the file as an import, and a `local` that holds an anonymous function
  as a function, so neither is part of a run of `separate-declaration-runs`. A `local` with `<close>` is a run kind of its own.
- `separate-invocation-runs` reads the path of the callee in both languages, with arguments and indexes left out, and Lua tells `obj.m` from `obj:m`.
  `separate-assertion-runs` reads every call whose callee starts with `assert` as an assertion, busted's `assert.are.equal` included.
- A Lua doc comment is a run of `---` lines, and a `---@cast`, `---@diagnostic` or `---@meta` line documents nothing.
- A Lua run that defines a type, with `---@class`, `---@alias` or `---@enum`, stands on its own below a blank line, as LuaLS binds it to nothing.
  So `keep-doc-comment-with-declaration` leaves that blank line.
- Lua reads `--#region` markers, with the `#`, where Rust also takes a marker without it.
- The Lua suppression block is a `-- stylua: ignore start` and `-- stylua: ignore end` pair.
  `separate-suppression-blocks` writes no blank line inside it, so Lua has no padding setting, and the block is always tight.
- The gather rules count a run against a limit of three, the C# default, which no key changes.
  A jump is no part of a run, as in Python, because gathering the stanza above it can make `separate-jump-statements` ask for a blank line.
- A Lua assignment sets a name, a field or an index, several at once included, and a Luau compound assignment is one too.
- A Lua local function is a `local function` or a `local` whose one value is a `function`. A `function M.f()` statement sets a field.
- A Lua guard ends with a `return`, `break`, `goto` or `continue`, or with an `error(...)` call, as a Rust guard may end with `panic!`.
  `separate-jump-statements` reads `return`, `break`, `goto` and `continue` as jumps, and an `error(...)` call as none.
- Lua `separate-multi-line-table-fields` is the half of `separate-multi-line-elements` that reads the fields of a table.
  The arguments of a call go to the opt-in `separate-multi-line-arguments`, because StyLua removes the blank lines between them,
  so `stylua --check` would report such a call. No Lua rule reads parameters.
- `name-closing-region-marker` keeps the spelling of a Lua marker up to `#endregion`, where Rust rewrites it as `// #endregion`.
- `gather-loose-members` reads the fields of a `struct` and the variants of an `enum` too, as C# reads the members of a type and an enum.
- For `keep-two-units-together`, a region marker is a unit in Rust, so a body that holds a region is no pair, where a C# `#region` changes no count.
- Lua's `keep-two-units-together` judges blocks and the file.
  It skips a block that holds an import, a region, a suppression block or a local function, as Rust skips a nested `fn`.
- `separate-documented-siblings` and `separate-commented-siblings` judge the siblings of a block, a file or a body,
  not the fields and variants of a type, which C# reads as members.
  A run of comments that holds a doc comment belongs to the documented rule, as in JS.
- A Rust doc comment documents an item, a field or a variant, as a C# one documents a declaration,
  so above a statement it is a plain comment, where the C# compiler warns with `CS1587`.
- Lua and JS judge documented statements too, because a `---@type` line or a JSDoc block above a local documents the binding.
- `separate-documented-fields-and-variants` judges the doc comments of fields and variants,
  and their plain comments stay tight.
- C# splits a run between a declaration that writes `var` and one that writes a type, and sets `const` and `using` apart.
  Every `let` shares one key in Rust, as every `let mut` does, whether or not it writes a type.
- A Rust run crosses two gaps C# ends a run at: a blank line already there, and a gap the commented siblings rule keeps.
- A statement that shares its line with another joins no receiver group, as C#'s `FindKey` gives it no key,
  but it keeps its run key, as `GetDeclarationRunKey` keeps it. C# splits such a line where `ZA0001` asks, and Rust leaves the line as written.
- `keep-dependent-bindings-together` reads no name inside a closure or a nested `fn`, as `ZA0061` skips anonymous and local functions,
  while `keep-guard-with-binding` reads a closure's captures, as `ZA0058` does.
  Lua's reads no name inside a nested function, while its guard rule counts one.
- `separate-receiver-groups` sets a group of two operations or more apart from any statement beside it, as `ZA0010` and `ZA3010` do.
  It leaves the gap above a jump to `separate-jump-statements` only where that rule is on and asks for it, as `ZA0010` leaves it to `ZA0013`.
- In Lua an operation is a method call with `:`, or a write to one field or index, a compound assignment included.
  A call with a dot, as `M.f()`, calls a function of a module, so it is no operation on `M`.
- In Lua a narrowing `assert` can join a guard chain, as in C#.
  `separate-narrowing-assertion-stanzas` adds only the upper blank line when the chain holds no guard.
  A Rust assertion narrows nothing, so Rust has no counterpart.
- `separate-invocation-runs` compares the whole path of a callee, as Python and JS do, where `ZA0004` compares the method name,
  so `a.log(1); b.log(2);` is one run in C#.
- With receiver roots set, `ZA0004` also sets a lone declaration apart above a run of calls on one receiver,
  unless its calls are of one callee.
  `separate-invocation-runs` reads no receiver, so above a receiver group only the blank line below the `let` appears.
- The receiver rules read `receiver-roots` and `receiver-comparison`, as the C# rules read their two keys,
  but `separate-invocation-runs` reads no receiver. An unknown `receiver-comparison` word is an error,
  where C# reads an unknown value of its key as the default.
- `keep-initialization-with-calls` joins a chain of method calls to the name it starts from, as `ZA0062` does,
  which keeps a chain apart when a link names an assertion or guard root.
  In Rust and Lua, an assertion or a guard in the chain does not keep it apart from the initialization.
- `keep-jump-with-binding` counts the expression that ends a block as a jump, because Rust returns that value.
  Lua's reads only a `return`, because a `break`, a `continue` and a `goto` carry no value.
- `keep-member-runs-together` reads the fields of a `struct` and the variants of an `enum` as one run
  while `separate-multi-line-fields-and-variants` is on, as C# reads the fields of a type as a run of `ZA0002`.

## One owner per gap

Where two rules ask for one gap, the first in the owner order reports it.
[The architecture page](Architecture.md#how-a-rule-plugs-in) says in which order the roles are asked and how a rule claims a gap.

Within a role, the order is that of `ALL_RULES` in `rules/mod.rs` of each tool, and the `rules` command prints it.
In Lua a few pairs decide which rule reports a gap or what the file ends up with:

- `separate-region-markers` comes before the run rules, so a gap beside a marker reports as the marker's gap.
- `separate-jump-statements` comes before `separate-checked-stanzas` and `separate-receiver-groups`,
  so the gap above a jump reports as a jump's gap.
- `separate-checked-stanzas` owns a gap that also starts a stanza of `separate-narrowing-assertion-stanzas`.
- `remove-block-padding` is a `Keep` rule, so it outranks the `Separate` rule `separate-clause-keywords`,
  and the gap above `elseif` and `else` stays tight while both are on.

In Lua, [`separate-commented-siblings`](../../docs/lua/rules/separate-commented-siblings.md) excludes any run that includes a doc comment,
even when `separate-documented-siblings` is off. The order of these rules makes no difference.

## How a run ends

The run rules, the `separate-…-runs` rules that set a run of one kind apart, read a run alike.

- A run ends, as in C#, at a gap that `separate-multi-line-constructs`, `separate-checked-stanzas`
  or `separate-narrowing-assertion-stanzas` asks for,
  or that a line moved above a kept group fills.
  So, while `separate-multi-line-constructs` is on, a statement that spans several lines parts a run.
- A `let`, or a `local` in Lua, on its own directly above a run is set apart from the statement above it too, as C# sets a lone declaration apart.
- That holds while the gap below the `let` has no blank line, another rule keeps its blank line, a keeper joins it, or a gather rule asks for it.
- A keeper that joins the `let` to the statement above, or a comment below that a comment rule sets apart, stops it.

## The boundary of a kept group

A kept group is the statements that a rule of `GROUP_KEEPERS` in `runs.rs` of `stanza-core` holds together,
as C# reads its [kept groups](../../docs/Terms.md) of statements. A chain of overlapping pairs is one group.
Rust and Lua have no properties, so neither has a counterpart to [ZA0065](../../docs/csharp/rules/ZA0065-Keep-a-backing-field-with-its-property.md).

A separating rule that asks for a blank line inside a kept group asks for it above the first statement of the group instead, as in C#.
The finding names that rule, and the keeper still removes the blank lines inside the group, in the same pass.

- No blank line is written when the group opens its block, when a comment stands in the gap above it, a trailing one included,
  or when a `Keep` rule takes that gap.
- A `Gather` rule leaves that gap blank, as it leaves every gap a separating rule asks for.
- The rules read the gaps inside the group as they read the text before the move, so the text settles in one pass.
- The rules that set runs apart read the gap above the group as the blank line it becomes, so a run ends there, as in C#.

## Left out

C# rules missing from [Mirrored](#mirrored) have no Rust or Lua counterpart.
The [C# rule pages](../../docs/csharp/rules) hold the whole catalog.

Lua has no counterpart of the rules that read Rust constructs: match arms, the fields and variants of a type, items, visibility,
attributes and the value that ends a block. A Lua table constructor holds fields, which the list rules read.

Nor has Lua a counterpart of `separate-await-runs`, as Lua has no `await`,
or of `gather-loose-members`, which reads members, not the fields of a table.
`separate-import-groups` has none either: a `require` names a module by a string, with no crate or package root to group by.
The list rules leave the parameters of a function out, `ZA0161` and `ZA0163`, because a Lua parameter is a name that fits on one line.

Rust has no counterpart of [`ZA0060 - Keep a narrowing assertion with its binding`](../../docs/csharp/rules/ZA0060-Keep-a-narrowing-assertion-with-its-binding.md), as [Differences](#differences) says.
Lua's `keep-assertion-with-binding` reads `assert(x)`, `assert(x ~= nil)` and `assert(type(x) == "string")`, after which LuaLS and Luau narrow `x`.
Like `ZA0060`, it leaves an assertion that has another assertion directly below it, which leads an assert phase,
unless the run holds narrowing assertions alone, and it joins every binding of the checked stanza that such an assertion leads.
