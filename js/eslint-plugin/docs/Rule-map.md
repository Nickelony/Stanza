# Rule map

Each C# rule of Stanza is mirrored, adapted or left out of JS Stanza, and this page says which and why.

The JS rules lay out blank lines, because Prettier keeps at most one blank line between statements and adds none,
except the import groups that `@ianvs/prettier-plugin-sort-imports` adds.
It also keeps a blank line the author wrote between statements, members and the elements of a list, and removes the blank lines between declarators.

A formatter decides the level of a rule, not whether it exists, so the rules whose fix Prettier undoes or repeats are mirrored too,
and [Relation to Prettier](../../../docs/js/Relation-to-Prettier.md#who-has-the-last-word) says who has the last word.

Everything else in the C# families is layout, a size limit or a code rewrite, and Prettier or ESLint core owns most of it;
the rows below name the gaps.

## Naming

A rule has no number, and its page names its C# counterpart.
The plugin registers the rules as `stanza/<rule-name>`.

A rule's name is the C# title of its counterpart in kebab case, with the verb first, after these steps:

1. The articles `a`, `an` and `the` and the word `its` are dropped:
   `ZA0012 - Separate the guard clauses` is `separate-guard-clauses`.
2. A noun with `of` turns around, so the noun after `of` leads in the singular:
   `a run of statements` is `statement-runs`.
3. The object of the verb becomes plural where the title brings it in with `a` or `an`,
   because the title names one instance and the rule judges every instance:
   `ZA0013 - Separate a jump statement` is `separate-jump-statements`.
4. A title that keeps one unit with another names one pair, so its nouns keep the number of the title:
   `ZA0058 - Keep a guard with its binding` is `keep-guard-with-binding`,
   and `ZA0062 - Keep an initialization with its calls` is `keep-initialization-with-calls`.
5. A construct takes its JS name.
   `switch-cases` names switch sections and `directives` the file-scoped namespace.
   `jsx-children` names markup elements, `jsx-element` one markup element, `marker` a region directive,
   `suppression-block` a directive block, `jsdoc-block` a documentation comment and `decorator` an attribute.
   `object-members` names initializer members and `array-elements` names collection elements.
6. A rule that folds several C# rules takes the name of the first.
   For example, `separate-declaration-runs` covers `ZA0003`.

These names break the steps:

- `gather-loose-statements` and `gather-loose-members` drop `a run of`,
  because a gather rule judges nothing but runs.
- `keep-two-units-together` drops `of a container`, because every unit is one of a container.
- `keep-assertion-with-binding` drops `narrowing`,
  because the rule reads only an assertion that narrows the binding.
- `keep-stacked-case-labels-together` names the one gap of `ZA0204 - Remove switch label padding`
  that it judges, between two stacked case labels, because Prettier removes the other.
- `separate-multi-line-enum-members` and `keep-single-line-enum-members-together` have no C# counterpart.
- `separate-test-blocks` has no C# counterpart, and takes the form of the other names.

## Mirrored and adapted

| C# rule | JS rule | Level | Difference |
| --- | --- | --- | --- |
| `ZA0001` Separate multi-line constructs | [`separate-multi-line-constructs`](../../../docs/js/rules/separate-multi-line-constructs.md) | stanza | Judges the statements of a block and the members of a type, and leaves the cases of a `switch` statement to the switch case rules. |
| `ZA0002` Separate declaration runs, `ZA0003` Separate same-type declaration runs | [`separate-declaration-runs`](../../../docs/js/rules/separate-declaration-runs.md) | stanza | The kinds are `const`, `let`, `var`, `using`, `await using` and `type`, and always split a run. `declarationShapes` splits array patterns, object patterns and plain names three ways unless set to `merge`. `ZA0003` is folded in, because the rule reads the keyword and no declared type. The C# option `stanza_declaration_typing` splits `var` from explicitly typed declarations; JS has no counterpart, because a TypeScript annotation makes no kind. |
| `ZA0004` Separate invocation runs, `ZA0008` Separate event subscription runs | [`separate-invocation-runs`](../../../docs/js/rules/separate-invocation-runs.md) | stanza | A call is one helper when its callee path is the same, such as `console.log`. `receiverRoots` can group direct calls on one receiver across `await`. `ZA0008` is folded in, because `addEventListener(...)` and `emitter.on(...)` runs are runs of one callee path. |
| `ZA0005` Separate assertion runs | [`separate-assertion-runs`](../../../docs/js/rules/separate-assertion-runs.md) | stanza | `settings.stanza.assertionRoots` lists the roots, such as `expect`, `assert` and `t`. |
| `ZA0006` Separate await runs | [`separate-await-runs`](../../../docs/js/rules/separate-await-runs.md) | stanza | An await statement is `await call();`; a declaration or assignment that awaits belongs to its own rule. |
| `ZA0007` Separate yield runs | [`separate-yield-runs`](../../../docs/js/rules/separate-yield-runs.md) | stanza | A yield statement is `yield value;`, `yield* values;` or a bare `yield;`; a declaration or assignment that yields belongs to its own rule. |
| `ZA0009` Separate assignment runs | [`separate-assignment-runs`](../../../docs/js/rules/separate-assignment-runs.md) | stanza | An assignment is `=`, a compound operator, an increment or a decrement. It has no option to split runs by target, because the C# default does not split and the split reads a symbol. |
| `ZA0010` Separate receiver groups | [`separate-receiver-groups`](../../../docs/js/rules/separate-receiver-groups.md) | opt-in | Adds outer boundaries where a selected receiver group has two or more operations; root/path comparison is shared with invocation grouping. |
| `ZA0012` Separate the guard clauses | [`separate-guard-clauses`](../../../docs/js/rules/separate-guard-clauses.md) | stanza | A guard also includes a call of a helper that `settings.stanza.guardRoots` lists, such as `invariant(...)`, which `separate-base-call` reads too. |
| `ZA0013` Separate a jump statement | [`separate-jump-statements`](../../../docs/js/rules/separate-jump-statements.md) | stanza | Judges `return`, `throw`, `break` and `continue`; the `break` that closes a case is left alone. |
| `ZA0014` Separate the base call | [`separate-base-call`](../../../docs/js/rules/separate-base-call.md) | stanza | The base call is a `super(...)` or `super.method(...)` statement that opens or closes the body of a constructor, a method, an accessor or an object method. `baseCallGaps` selects which end to separate. |
| `ZA0015` Separate a documented sibling | [`separate-documented-siblings`](../../../docs/js/rules/separate-documented-siblings.md) | stanza | A JSDoc block, `/**` but no `/***` banner, is the documentation comment. A run of comments that holds one belongs to this rule, and `separate-commented-siblings` keeps the plain comments. The C# rule judges only declarations, while this rule takes a JSDoc block above any statement, as one above a `const`, `let` or `function` documents the binding. |
| `ZA0016` Separate a commented sibling | [`separate-commented-siblings`](../../../docs/js/rules/separate-commented-siblings.md) | stanza | A tool directive such as `// @ts-expect-error` is not a heading and does not count, and a JSDoc block is left to `separate-documented-siblings`. The C# key `stanza_commented_sibling_scope`, which can keep the rule out of the delimited lists, has no counterpart. |
| `ZA0017` Separate member groups | [`separate-member-groups`](../../../docs/js/rules/separate-member-groups.md) | stanza | Also judges interface bodies and type literals. |
| `ZA0018` Separate modifier groups | [`separate-modifier-groups`](../../../docs/js/rules/separate-modifier-groups.md) | stanza | Groups by access, `static` and `readonly`; a `#name` member is private. It needs no option for the order, because a fix never moves a member. |
| `ZA0019` Separate the import section | [`separate-import-section`](../../../docs/js/rules/separate-import-section.md) | recommended | The section is the leading `import` statements. |
| `ZA0020` Separate the import groups | [`separate-import-groups`](../../../docs/js/rules/separate-import-groups.md) | stanza | The kinds are the value import, the side-effect import and, with the `typeImports` option, the type import. The option is off, because `@ianvs/prettier-plugin-sort-imports` removes the blank line unless `importOrder` holds a `<TYPES>` group. |
| `ZA0021` Separate the file-scoped namespace | [`separate-directives`](../../../docs/js/rules/separate-directives.md) | stanza | The unit is the shebang and the directive prologue of a JS file. |
| `ZA0022` Separate the file header | [`separate-file-header`](../../../docs/js/rules/separate-file-header.md) | recommended | The header is the run of comments above the first statement. Plain comments count above an import, a re-export or a directive. A `/*!` banner, a directive for the whole file such as `@ts-nocheck` or a block `eslint-disable`, and a comment with a file-level tag such as `@license` count above any statement. A JSDoc block of a declaration and a tool directive for the next line stay with the statement. The C# key `file_header_template`, which gives the exact text of a header, has no counterpart. |
| `ZA0023` Separate a checked stanza | [`separate-checked-stanzas`](../../../docs/js/rules/separate-checked-stanzas.md) | opt-in | Sets a guard chain and the contiguous bindings it checks apart. It judges blocks, switch cases and the top level, as the C# rule does. |
| `ZA0024` Separate a narrowing assertion stanza | [`separate-narrowing-assertion-stanzas`](../../../docs/js/rules/separate-narrowing-assertion-stanzas.md) | opt-in | Separates a chain of narrowing assertions and the bindings it checks from the statement above. |
| `ZA0051` Collapse extra blank lines, `ZA2006` Collapse extra blank lines between markup elements | [`collapse-extra-blank-lines`](../../../docs/js/rules/collapse-extra-blank-lines.md) | minimal | Keeps one blank line of a run, the cap that Prettier keeps, and has no option for another cap. `ZA2006` is folded in, because a run between JSX children is a run like any other. |
| `ZA0052` Gather a run of loose statements | [`gather-loose-statements`](../../../docs/js/rules/gather-loose-statements.md) | stanza | Judges the statements of a block, a switch case, a static block, a module block and a file. The limit is `settings.stanza.maxLooseRunSize`, which `gather-loose-members` reads too. A directive that silences the rule ends a run at that gap, as a `#pragma` does in the C# rule, and no fix removes its blank line. A directive that silences only other rules does not, so a run does not depend on whether ESLint deletes it, which a `#pragma` never suffers. |
| `ZA0053` Gather a run of loose members | [`gather-loose-members`](../../../docs/js/rules/gather-loose-members.md) | stanza | Judges the members of a class, an interface and a type literal. |
| `ZA0054` Keep the two units of a container together | [`keep-two-units-together`](../../../docs/js/rules/keep-two-units-together.md) | stanza | Removes a blank line from a container of two single-line units. While it is disabled, most rules still leave such a container as written, where the C# rules judge it; its page names the exceptions. |
| `ZA0055` Keep a run of statements together | [`keep-statement-runs-together`](../../../docs/js/rules/keep-statement-runs-together.md) | opt-in | Judges the runs of the statement rules that are enabled. Like the C# rule, it belongs to no preset. |
| `ZA0056` Keep a run of members together | [`keep-member-runs-together`](../../../docs/js/rules/keep-member-runs-together.md) | opt-in | Judges the runs of the member rules that are enabled. Like the C# rule, it belongs to no preset. |
| `ZA0057` Keep guard clauses together | [`keep-guard-clauses-together`](../../../docs/js/rules/keep-guard-clauses-together.md) | opt-in | A guard is what `separate-guard-clauses` reads as one, `guardRoots` calls included. Like the C# rule, it belongs to no preset. |
| `ZA0058` Keep a guard with its binding | [`keep-guard-with-binding`](../../../docs/js/rules/keep-guard-with-binding.md) | opt-in | The binding is a declaration or an assignment statement, destructuring included, and the guard an `if` whose condition reads a bound name. Like the C# rule, it belongs to no preset. |
| `ZA0059` Keep a jump with its binding | [`keep-jump-with-binding`](../../../docs/js/rules/keep-jump-with-binding.md) | opt-in | The binding stands alone and both statements span one line; the jump is a `return` or a `throw` whose value reads a bound name. Like the C# rule, it belongs to no preset. |
| `ZA0060` Keep a narrowing assertion with its binding | [`keep-assertion-with-binding`](../../../docs/js/rules/keep-assertion-with-binding.md) | opt-in | The assertion is a call of a `guardRoots` or `assertionRoots` root, directly or through `ok`, whose first argument narrows a bound name; the C# rule reads the narrowing from flow attributes instead, which JS lacks. Like the C# rule, it belongs to no preset. |
| `ZA0061` Keep dependent bindings together | [`keep-dependent-bindings-together`](../../../docs/js/rules/keep-dependent-bindings-together.md) | opt-in | Keeps adjacent single-name bindings together when each initializer reads the preceding value; destructuring is excluded. |
| `ZA0062` Keep an initialization with its calls | [`keep-initialization-with-calls`](../../../docs/js/rules/keep-initialization-with-calls.md) | opt-in | Keeps one initialized local that opens a stanza with its first single-line call or call chain on that local. |
| `ZA0063` Keep an accumulator with its loop | [`keep-accumulator-with-loop`](../../../docs/js/rules/keep-accumulator-with-loop.md) | opt-in | The builders are `push`, `unshift`, `add`, `set` and `splice`, plus assignments and `++` and `--`. A seed reads no variable, a name being allowed only as a callee, and a run of seeds the loop builds joins it. Like the C# rule, it belongs to no preset. |
| `ZA0064` Keep a receiver group together | [`keep-receiver-groups-together`](../../../docs/js/rules/keep-receiver-groups-together.md) | opt-in | Keeps eligible inner gaps of calls and member writes on a selected receiver; complementary to ZA0010. |
| `ZA0065` Keep a backing field with its property | [`keep-backing-field-with-property`](../../../docs/js/rules/keep-backing-field-with-property.md) | opt-in | Keeps a `#field` or a TypeScript `private` field with the adjacent getter or setter, including both when both use it. |
| `ZA0111` Separate multi-line switch sections | [`separate-multi-line-switch-cases`](../../../docs/js/rules/separate-multi-line-switch-cases.md) | stanza | The separating half of the [pair](#pairs-and-their-tight-halves) with `ZA0112`. An empty `case` that falls through stays with the next one. |
| `ZA0112` Keep multi-line switch sections together | [`keep-multi-line-switch-cases-together`](../../../docs/js/rules/keep-multi-line-switch-cases-together.md) | opt-in | The tight half of the pair with `ZA0111`. Like the C# rule, it belongs to no preset. |
| `ZA0113` Keep single-line switch sections together | [`keep-single-line-switch-cases-together`](../../../docs/js/rules/keep-single-line-switch-cases-together.md) | stanza | Prettier writes the body of a case on its own line, so the rule matters for a project that runs no formatter. |
| `ZA0131` Separate multi-line initializer members | [`separate-multi-line-object-members`](../../../docs/js/rules/separate-multi-line-object-members.md) | stanza | Judges the members of an object literal. |
| `ZA0141` Separate multi-line collection elements | [`separate-multi-line-array-elements`](../../../docs/js/rules/separate-multi-line-array-elements.md) | stanza | Judges the elements of an array literal. |
| none | [`separate-multi-line-enum-members`](../../../docs/js/rules/separate-multi-line-enum-members.md) | stanza | Judges the members of a TypeScript enum. |
| `ZA0151` Separate multi-line arguments | [`separate-multi-line-arguments`](../../../docs/js/rules/separate-multi-line-arguments.md) | stanza | Judges the arguments of a call or a `new` expression. |
| `ZA0161` Separate multi-line parameters | [`separate-multi-line-parameters`](../../../docs/js/rules/separate-multi-line-parameters.md) | stanza | Judges the parameters of a function, method, constructor or function type. |
| `ZA0133` Keep single-line initializer members together | [`keep-single-line-object-members-together`](../../../docs/js/rules/keep-single-line-object-members-together.md) | stanza | Judges the members of an object literal. |
| `ZA0143` Keep single-line collection elements together | [`keep-single-line-array-elements-together`](../../../docs/js/rules/keep-single-line-array-elements-together.md) | stanza | Judges the elements of an array literal. |
| none | [`keep-single-line-enum-members-together`](../../../docs/js/rules/keep-single-line-enum-members-together.md) | stanza | Judges the members of a TypeScript enum. |
| `ZA0153` Keep single-line arguments together | [`keep-single-line-arguments-together`](../../../docs/js/rules/keep-single-line-arguments-together.md) | stanza | Judges the arguments of a call or a `new` expression. |
| `ZA0163` Keep single-line parameters together | [`keep-single-line-parameters-together`](../../../docs/js/rules/keep-single-line-parameters-together.md) | stanza | Judges the parameters of a function, method, constructor or function type. |
| `ZA0171` Separate multi-line declarators | [`separate-multi-line-declarators`](../../../docs/js/rules/separate-multi-line-declarators.md) | stanza | Judges the declarators of a `const`, `let`, `var` or `using` declaration. Prettier removes the blank line it writes, so the [`prettier` config](../../../docs/js/Relation-to-Prettier.md#who-has-the-last-word) turns it off. The separating half of the [pair](#pairs-and-their-tight-halves) with `ZA0172`. |
| `ZA0172` Keep multi-line declarators together | [`keep-multi-line-declarators-together`](../../../docs/js/rules/keep-multi-line-declarators-together.md) | opt-in | The tight half of the pair with `ZA0171`, which the `prettier` config turns on. Like the C# rule, it belongs to no preset. |
| `ZA0173` Keep single-line declarators together | [`keep-single-line-declarators-together`](../../../docs/js/rules/keep-single-line-declarators-together.md) | minimal | Prettier removes the same blank lines, so the rule matters for a project that runs no formatter. |
| `ZA0204` Remove switch label padding | [`keep-stacked-case-labels-together`](../../../docs/js/rules/keep-stacked-case-labels-together.md) | minimal | Removes the blank line between two stacked case labels. Prettier removes the blank line between the last label and the first statement of a case, so the rule leaves that half to it. |
| `ZA0401` Separate a region marker | [`separate-region-markers`](../../../docs/js/rules/separate-region-markers.md) | stanza | `regionPadding` carries over `stanza_region_padding`. The page of the rule defines a marker. |
| `ZA0403` Separate a suppression block | [`separate-suppression-blocks`](../../../docs/js/rules/separate-suppression-blocks.md) | stanza | Reads an `/* eslint-disable */` and `/* eslint-enable */` pair of the same rules. The shared `suppressionBlockPadding` setting carries over `stanza_suppression_block_padding`. |
| `ZA0404` Remove directive block padding | [`remove-suppression-block-padding`](../../../docs/js/rules/remove-suppression-block-padding.md) | stanza | Removes the blank lines inside a suppression block only, and none inside a region. |
| `ZA0405` Name the closing region directive | [`name-closing-region-marker`](../../../docs/js/rules/name-closing-region-marker.md) | stanza | Copies the name of the `// #region` comment to its `// #endregion` comment. |
| `ZA0407` Remove empty regions | [`remove-empty-regions`](../../../docs/js/rules/remove-empty-regions.md) | stanza | Removes a pair of markers with nothing but blank lines or empty regions between them. |
| `ZA0701` Keep an attribute with its declaration | [`keep-decorator-with-declaration`](../../../docs/js/rules/keep-decorator-with-declaration.md) | minimal | Judges the decorators of a class, a member, an accessor and a parameter. Prettier removes the same blank lines. It owns the blank lines inside a unit, so it stands outside the owner order. |
| `ZA0905` Keep a documentation comment with its declaration | [`keep-jsdoc-block-with-declaration`](../../../docs/js/rules/keep-jsdoc-block-with-declaration.md) | minimal | A JSDoc block is a `/**` comment. The rule judges the declarations, members and object properties that can carry one, and leaves a block that carries a file-level tag, such as `@license`, alone. [`separate-file-header`](../../../docs/js/rules/separate-file-header.md) reads such a block at the top of a file as the header. It owns the blank lines inside a gap, below the block, so it stands outside the owner order. |
| `ZA2001` Separate multi-line markup elements | [`separate-multi-line-jsx-children`](../../../docs/js/rules/separate-multi-line-jsx-children.md) | stanza | Judges the children of a JSX element, and leaves an element with text or a `{' '}` among its children as written, because Prettier removes its blank lines. The separating half of the [pair](#pairs-and-their-tight-halves) with `ZA2002`. |
| `ZA2002` Keep multi-line markup elements together | [`keep-multi-line-jsx-children-together`](../../../docs/js/rules/keep-multi-line-jsx-children-together.md) | opt-in | The tight half of the pair with `ZA2001`. Like the C# rule, it belongs to no preset. |
| `ZA2003` Keep single-line markup elements together | [`keep-single-line-jsx-children-together`](../../../docs/js/rules/keep-single-line-jsx-children-together.md) | stanza | Prettier keeps a blank line the author wrote between the children of an element without text. A comment above a child keeps the blank line above it, where the C# rule removes it. |
| `ZA2004` Separate a commented markup element | [`separate-commented-jsx-children`](../../../docs/js/rules/separate-commented-jsx-children.md) | stanza | A `{/* note */}` comment leads the child below it. It never meets `ZA2003`, which leaves the blank line above a comment alone. |
| `ZA2005` Remove markup element padding | [`remove-jsx-element-padding`](../../../docs/js/rules/remove-jsx-element-padding.md) | opt-in | Judges an element without text among its children. Prettier removes the same blank lines. Like the C# rule, it belongs to no preset. |
| none | [`separate-test-blocks`](../../../docs/js/rules/separate-test-blocks.md) | stanza | Separates the `describe`, `it`, `test` and hook calls of a test file. |

## Left to ESLint core

Each row names the rule that does the work and what it leaves uncovered.
The gap rules change only whitespace. The [region rules](Quirks.md#one-owner-per-gap) can also edit comments.

| C# rule | Owner and what stays uncovered |
| --- | --- |
| `ZA0132`, `ZA0142`, `ZA0152`, `ZA0162` Keep multi-line elements together | JS Stanza has no rule that removes blank lines beside multi-line list elements. Disable the separating rule of a list to leave those gaps as written. |
| `ZA0205` Collapse empty blocks | Declined. Prettier prints an empty `if`, `else`, `try`, `finally`, labeled, bare and `case` block on two lines, and joins the braces of an empty function, class, loop, object and `catch` body. A fix that joined the first kind would be expanded again by every format and never settle, and Prettier already joins the second. `no-empty` reports an empty block and writes no fix. |
| `ZA0206`, `ZA0207` Braces | ESLint `curly`, whose option picks the direction. `['error', 'multi-line', 'consistent']` braces every branch of a chain when one branch is braced or spans several lines, and a loop body that spans several lines, as `ZA0206` does. `['error', 'multi-or-nest', 'consistent']` removes the braces of a body that holds one single-line statement, as `ZA0207` does, and keeps those around a declaration and around an `if` that an `else` could join. `curly` reads one direction for a whole project, so it cannot do both rules at once, and its fix writes `{b();}` and leaves the layout to Prettier. |
| `ZA0301`, `ZA0302` Member bodies | Declined. `arrow-body-style` covers arrow functions only: `always` braces every arrow, and `as-needed` turns a one-return block into an expression body even when the expression wraps. A method, a function and a constructor have no expression body in JS, so there is nothing to convert, and both rewrites change tokens. |
| `ZA0601` Remove the else after a jump | `no-else-return` removes the `else` after a `return`, and reports nothing after a `throw`, `break` or `continue`. Those three stay uncovered, because moving the statements of an `else` out of it changes tokens, not whitespace. |
| `ZA0602` Merge nested if statements | `no-lonely-if` turns an `if` that is the only statement of an `else` block into `else if`. The merge of `if (a) { if (b) {} }` into one condition is uncovered, because no core rule reports it and the merge changes tokens. `sonarjs/no-collapsible-if` reports it, and it is not installed in `js/eslint-plugin/node_modules`. |
| `ZA1005` to `ZA1007` Size and depth | Report-only counts, with no edit to write. `complexity` counts every branch of a function, so it sets no limit per condition, per `else if` chain or per ternary chain, and `no-nested-ternary` reports any nested ternary where `ZA1007` counts the `?` operators. |
| `ZA2007` Separate a markup comment marker from its text | JSX has no `<!-- -->`. `spaced-comment` with `block: { balanced: true }` writes the space after the opening `/*` and before the closing `*/` of `{/* note */}`, and without `balanced` it writes only the first. Comment text is not whitespace between units, so Stanza leaves it. |
| `ZA2008`, `ZA2009` The slash of a self-closing markup element | `@stylistic/jsx-tag-spacing` of `@stylistic/eslint-plugin`, whose `beforeSelfClosing` option picks `always` for `ZA2008` or `never` for `ZA2009`, and which is not installed in `js/eslint-plugin/node_modules`. The space sits inside a tag and not between two units, and Prettier writes `<A />`, so `never` fights Prettier as `ZA2009` fights CSharpier. |
| `ZA2010` Write an empty markup element as a self-closing tag | `react/self-closing-comp` of `eslint-plugin-react`, which is not installed in `js/eslint-plugin/node_modules`. Prettier keeps `<div></div>` as written, and the rewrite changes tokens. |

## Not needed

| C# rule | Owner in the JS toolchain |
| --- | --- |
| `ZA0011` Separate local function runs | Prettier, which expands a nested function that has a body onto several lines, so [`separate-multi-line-constructs`](../../../docs/js/rules/separate-multi-line-constructs.md) already sets it apart. An empty `function f() {}` stays on one line, and the rule leaves it as written. |
| `ZA0101` to `ZA0103` Accessors | No JS counterpart. A JS getter and its setter are two members of a class or an object, not an accessor list, so the member rules judge them like any member, and a getter stays with its setter, as the [quirks](Quirks.md#gaps-where-no-rule-inserts-a-blank-line) say. |
| `ZA0121` to `ZA0123` Switch expression arms | No JS counterpart. JS has no switch expression, and the cases of a `switch` statement have the rules of `ZA0111` to `ZA0113`. |
| `ZA0196`, `ZA0197` Trailing pattern comma | JS has no C# property or list pattern. Prettier owns trailing commas in destructuring. |
| `ZA0198`, `ZA0199` Trailing comma | Prettier `trailingComma`. |
| `ZA0201`, `ZA0202` Clause keywords, `ZA0203` Brace padding | Prettier. |
| `ZA0303`, `ZA0304` Getter bodies, `ZA0307` Arrow placement | No JS counterpart. Getters always have a block body, and espree rejects a line break before `=>`. |
| `ZA0305`, `ZA0306` Break and join an arrow body | Prettier, which breaks after a long `=>` and joins a line break before `=>`. |
| `ZA0402` and `ZA0406` Directives | No JS counterpart. |
| `ZA0501` to `ZA0503` Named arguments | No JS counterpart. |
| `ZA0651`, `ZA0652` Null checks | `eqeqeq` with `{ "null": "ignore" }` keeps `== null`, which also matches `undefined`. Without `ignore`, it reports a null check and writes no fix. |
| `ZA0702`, `ZA0703` Attribute lists | No JS counterpart. Each decorator stands on its own, so no list holds several to join or split. |
| `ZA0901` to `ZA0904` and `ZA0906` to `ZA0914` Documentation comments | `eslint-plugin-jsdoc` and `eslint-plugin-tsdoc`. |
| `ZA0951`, `ZA0952` Comment markers | ESLint `spaced-comment` or `@stylistic/spaced-comment`. By default it rewrites `///Text` as `// /Text`, changes banners such as `//-----` and writes no space before `*/`; the `markers`, `exceptions` and `balanced` options fix those. |
| `ZA0953` Trailing comment | Prettier. |
| `ZA1001` to `ZA1004` Size and depth | ESLint `max-len` (ZA1001), `max-statements` (ZA1002), `max-params` (ZA1003) and `max-depth` (ZA1004). `max-len` also reports a long string unless `ignoreStrings` is set, and `max-statements` counts statements as ZA1002 does, where `max-lines-per-function` counts lines. |
| `ZA1101` Use a known Stanza key | ESLint, which validates the options of each rule against its schema, so a misspelled option is an error. |
| `ZA1102` Use a valid Stanza value | ESLint rejects an option value that the rule's schema does not allow. |
| `ZA1103` Report the survey counts | Only the [C# analyzer](../../../docs/csharp/rules/ZA1103-Report-the-survey-counts.md) reports survey counts. |

## Pairs and their tight halves

A pair is a rule that adds a blank line beside a multi-line unit and its tight rule, which removes it.
A preset enables the separating half, and the tight half belongs to no preset.

| Gap | Separating half | Tight half |
| --- | --- | --- |
| Two cases of a `switch` statement, when either spans several lines | `separate-multi-line-switch-cases` | `keep-multi-line-switch-cases-together` |
| Two children of a JSX element, when either spans several lines | `separate-multi-line-jsx-children` | `keep-multi-line-jsx-children-together` |
| Two declarators of one declaration, when either spans several lines | `separate-multi-line-declarators` | `keep-multi-line-declarators-together` |

- An entry that enables the tight half over a preset makes it the owner of the gaps it judges, and the separating half asks for none of them.
  Setting the separating half to `'off'` gives the same text.
- ESLint cannot tell an entry of a preset from an entry of the project, so enabling both halves gives the tight half.
  The C# analyzers give the default half when both lines come from one source.
- The list rules have no pair, as the `ZA0132` row says.
- Prettier removes the blank line of the declarator pair, so the `prettier` config enables its tight half and turns the separating half off.

## One owner per gap

A gap is the space between two neighboring units of a container, such as two statements of a block.
Several rules can ask for a blank line at one gap, so a [shared analysis](Quirks.md#one-owner-per-gap) assigns the gap to the first enabled rule in this order:

1. `separate-region-markers`
2. `separate-suppression-blocks`
3. `separate-directives`
4. `separate-file-header`
5. `separate-import-section`
6. `separate-import-groups`
7. `separate-multi-line-constructs`
8. `separate-multi-line-switch-cases`
9. `separate-multi-line-jsx-children`
10. `separate-multi-line-object-members`
11. `separate-multi-line-array-elements`
12. `separate-multi-line-enum-members`
13. `separate-multi-line-arguments`
14. `separate-multi-line-parameters`
15. `separate-multi-line-declarators`
16. `separate-commented-siblings`
17. `separate-documented-siblings`
18. `separate-commented-jsx-children`
19. `separate-test-blocks`
20. `separate-base-call`
21. `separate-guard-clauses`
22. `separate-checked-stanzas`
23. `separate-narrowing-assertion-stanzas`
24. `separate-jump-statements`
25. `separate-member-groups`
26. `separate-modifier-groups`
27. `separate-declaration-runs`
28. `separate-invocation-runs`
29. `separate-assertion-runs`
30. `separate-await-runs`
31. `separate-yield-runs`
32. `separate-assignment-runs`
33. `separate-receiver-groups`

`separate-region-markers` and `separate-suppression-blocks` ask for no gap: the lines they write beside a marker count as written for their gap,
so another rule still writes its own blank line elsewhere in the gap.

A rule that is off hands its gaps to the next rule that asks for them, as in the C# analyzers, and the run rules follow the order of their C# IDs.
Only the report moves, because the rules of this list write the same blank line, so the order never changes the fixed text.

`keep-two-units-together` is outside the list, and owns a container it judges while enabled.
While it is disabled, most rules of the list still ask for nothing in such a container, as its [page](../../../docs/js/rules/keep-two-units-together.md) says.

`collapse-extra-blank-lines`, `keep-decorator-with-declaration` and `remove-jsx-element-padding` are outside the list and the analysis.
The first removes only the blank lines of a run past the first, which no rule asks for,
and the other two remove blank lines inside a unit, not between two units.
Where another enabled rule removes every line of a run in its own fix, `collapse-extra-blank-lines` leaves the run to it,
so the gap gets one report, as in the Python port.

`keep-jsdoc-block-with-declaration` is outside the list too,
because the blank lines it removes lie below a JSDoc block, inside a gap and not between two units.
While it is enabled, the other rules read that block as leading its declaration,
so a rule of the list asks for its blank line above the block.
One pass then writes both, in any order, as the [quirks](Quirks.md#comments) say.

## Rules that keep a pair together

The keep rules keep neighboring statements or members together and win the gap between them, in the order
`keep-guard-clauses-together`, `keep-guard-with-binding`, `keep-accumulator-with-loop`,
`keep-jump-with-binding`, `keep-assertion-with-binding`, `keep-initialization-with-calls`,
`keep-receiver-groups-together`, `keep-dependent-bindings-together`, `keep-backing-field-with-property`.
Each removes the blank line of a gap it judges, and no rule of the [owner order](#one-owner-per-gap) asks for that gap while the keep rule is enabled,
so a braced guard or a loop stays tight with its binding.

A guard or assertion keeper reports a gap it shares with
[`keep-dependent-bindings-together`](../../../docs/js/rules/keep-dependent-bindings-together.md).
The chain fix covers that gap even when only the first report carries the fix.

A separation that a rule of the owner order asks for inside a kept group moves to the gap above the group.
It is dropped when the group opens the container, when that gap holds a comment or two units on one line,
or when `keep-statement-runs-together` holds that gap inside a run.

The move writes no blank line below the group, as in the C# analyzers; the rules judge that gap on their own.
Loose gathering reads the moved border afterward, so it cannot erase a boundary a separator requires.

A keep rule that a disable directive silences at a gap hands the gap back,
and a rule that removes the blank lines of runs ends its run there, as the [quirks](Quirks.md#one-owner-per-gap) say.
`separate-jump-statements` reads a kept gap as tight, so the stanza above a jump is the one the fixed text holds.
The rules below never remove a blank line a keep rule has reported, so each gap has one owner.

## Rules that remove a gap

The rules that remove a blank line are outside the list, because they never ask for a gap.
They remove a blank line only where no enabled rule of the list asks for one,
so the two kinds of rule never write and remove the same gap.

The first of these rules reports a blank line that several of them remove, in the order
`keep-single-line-object-members-together`, `keep-single-line-array-elements-together`,
`keep-single-line-enum-members-together`, `keep-single-line-arguments-together`,
`keep-single-line-parameters-together`,
`keep-single-line-declarators-together`, `keep-multi-line-declarators-together`,
`keep-single-line-jsx-children-together`, `keep-multi-line-jsx-children-together`,
`keep-single-line-switch-cases-together`, `keep-multi-line-switch-cases-together`,
`keep-stacked-case-labels-together`, `keep-statement-runs-together`,
`keep-member-runs-together`, `gather-loose-statements`, `gather-loose-members`.
The statement rule and the member rule of a pair judge different containers, so a gap meets at most one rule of each pair.
The gather and keep rules of a run remove the blank lines of the whole run in one fix.
