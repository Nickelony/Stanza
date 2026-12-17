# Rule configurator

A static page that lists each Stanza rule and option, shows the code before and after, and writes the settings you pick.
It is published at <https://nickelony.github.io/Stanza/> by the [Pages workflow](../.github/workflows/pages.yml).
The first deployment needs a one-time setting in the repository: Settings, Pages, Source set to GitHub Actions.

Use the Node.js version in [`.node-version`](.node-version) and start at the repository root.

```text
cd js/eslint-plugin
npm ci
npm run build
cd ../stylelint-config
npm ci
cd ../../site
npm ci
npm run lint
npm run dev
```

The site links the built [JS Stanza plugin](../js/eslint-plugin/README.md) and the [Stylelint config](../js/stylelint-config/README.md).
The JS catalog reads `dist/metadata.json` from the plugin build.
After a change to the plugin, run `npm run build` in `js/eslint-plugin/` before testing or building the site.

The config loads its dependencies from `js/stylelint-config/`, so install them there before linting the site.
oxlint loads the plugin, because typescript-eslint does not yet support the TypeScript 7 of the site.
A test keeps the rules of [`.oxlintrc.json`](.oxlintrc.json) equal to the `stanza` preset and the opt-in rules that keep a run together.

`npm test` runs every test of the site.
On Windows, start it from a directory with an uppercase drive letter, as in `C:`.
Under `c:` Vitest loads its runner twice and every file fails with "reading 'config'", and no setting of `vite.config.ts` makes it load one spelling.
`npm run typecheck` checks the types,
and `npm run build` writes `dist/`, which `npm run preview` serves.

`npm run format` applies Prettier, which also sorts the imports into the groups of [`.prettierrc.json`](.prettierrc.json),
then `oxlint --fix`, so the blank lines JS Stanza asks for stand, round after round until the text settles.
`npm run format:check` runs the same rounds on a copy and fails on code they would change.

`npm run lint` runs oxlint and then `npm run lint:css`.
oxlint requires braces around the body of every `if` and loop, and the blank lines that JS Stanza asks for.
stylelint keeps the properties of [`src/style.css`](src/style.css)
and of the styled templates in [`src/components`](src/components) in SMACSS order,
and the blank lines of both as [`stylelint-config-stanza`](../js/stylelint-config/README.md) sets them.
`npm run lint:fix` applies the fixes of oxlint, the blank lines of JS Stanza among them,
and `npx stylelint --fix "src/**/*.{css,ts,tsx}"` reorders the properties and writes the blank lines.

The [Pages workflow](../.github/workflows/pages.yml) runs `./verify.ps1 -Only site` at the repository root
on a pull request or push to `main` that changes a gate script or a file the build or lint reads.
The gate builds the plugin and installs the packages of the Stylelint config before it checks and builds the site.

No page is a file on disk: [`build/render/pages.ts`](build/render/pages.ts) writes the HTML of each from one template,
with its own title, description, canonical address and `og:url`.
The Content-Security-Policy of every page allows the one inline theme script by the hash of its text,
and `npm test` checks each page against its policy.

## The page

The page is Preact, with [Emotion](https://emotion.sh) styled components that preact/compat answers for React.
A component renders one semantic element, so a button, a link or a heading is never a styled `div`.

[`src/style.css`](src/style.css) holds what the components share:
the color tokens, the reset, the base rules and the layout of the page.
Each component keeps its own rules, its forced-colors rules included, in the template beside its markup,
and the inline script of the template sets the theme before the first paint.

The state of the form lives in [`src/state/store.ts`](src/state/store.ts), which the components read through `useAppState`.
`npm test` runs in Node, and only a test that reaches a browser API asks for happy-dom.

The components read the language they show and its catalog from a context, so none of them names a language.

## Layout

The directories of `src` and `build` group the files by what they do, and `test` mirrors them:

- [`src/state`](src/state) holds the form, what each setting means for a writer, and the text the page shows of it.
- [`src/address`](src/address) encodes and decodes the address hash, and shortens and restores the links of the catalog.
- [`src/writers`](src/writers) writes the output of a page, and colors it for the browser.
- [`src/editorconfig`](src/editorconfig) reads an `.editorconfig` back into the form, lists the conflicts, and reads a survey file into a proposal.
- [`src/languages`](src/languages) holds the descriptor of each language.
- [`src/entries`](src/entries) holds the script each page loads, which renders the components for its language.
- [`src/components`](src/components) draws the page, one directory per component.
- [`src/hooks`](src/hooks) holds the hooks that several components share, and [`src/util`](src/util) holds the small helpers.
- [`build/readers`](build/readers) reads the pages of each product into a catalog.
- [`build/render`](build/render) turns Markdown into HTML, highlights the code and writes the page of each language.

## Languages

The site has one page for each language and one for the markup rules, and the pages share every component:

| Page | Address | Output | The hash holds |
| --- | --- | --- | --- |
| C# | `/Stanza/` | MSBuild and `.editorconfig` | `level`, `formatter`, `severity`, `all`, `markup`, `extensions`, `sel`, `survey` and settings. |
| Markup | `/Stanza/markup/` | The `.editorconfig` | `all`, `markup`, `extensions`, `sel` and settings. |
| JS/TS | `/Stanza/js/` | The `eslint.config.mjs` and the `stylelint.config.mjs` | `level`, `severity`, `css`, `sel`, and a rule name or an option key with a value, where a rule's own option is written `<rule>.<key>`. |
| Python | `/Stanza/py/` | The `[tool.stanza]` table, which downloads as `pyproject-stanza.toml` | `level`, `sel`, and a rule code or a key with a value. |
| Rust | `/Stanza/rust/` | The `[rust]` table of `stanza.toml` | `level`, `sel`, and a rule name or a key with a value. |
| Lua | `/Stanza/lua/` | The `[lua]` table of `stanza.toml` | `level`, `sel`, and a rule name or a key with a value. |

The links of the header switch between the pages and carry the picked level in the hash, which the Markup page ignores.
The link to the page the visitor is on carries the whole hash instead, so a click on it changes nothing.
The Python, Rust and Lua tools report no severity, so their pages offer Enabled and Disabled.

The **Gap** column in the analyzer readme links each rule to its configurator page with only `sel` in the hash.
The page opens on that rule with no filter, whether or not the level enables it.

Only the C# page and the Markup page import an `.editorconfig` and list conflicts.
That code loads as a chunk of its own, which the other pages never fetch.

A language with `levelHints` of `null`, as the Markup page is, has no Level picker, no level hint and no level in the hash.
The level hints of the JS, Python, Rust and Lua pages name what each level adds,
and a test fails a rule of a level that the hint of its level leaves out.

The build reads every language into a catalog of the same shape.
The facts only the C# page and the Markup page hold, such as what CSharpier does to a rule and which tool reads a key,
sit in the `csharp` object of a rule or an option.
The other catalogs leave that object out.

A language is a descriptor of data and a few small functions ([`src/languages/language.ts`](src/languages/language.ts), [`src/languages`](src/languages)):
its pickers, its labels and the blocks of output it writes.
The reader of each language is registered in [`build/catalogs.ts`](build/catalogs.ts),
and the escaping, link compaction and Shiki highlighting run once for all of them.
Each catalog is the module `virtual:stanza-catalog/<language>`, so a page can load its own.

The JS and Python readers take the rules from the rule pages and the levels and summaries from the readme tables.
Each list follows the categories, families and rows under **Rules** in the package readme.
The readers take the keys and defaults from the code that owns them and fail the build when the sources disagree.

The JS and Python packages take a half of a pair out of the level when a file enables its opposite,
so their pages show that half as off.
The Python page writes it in `enable` only when the visitor enables both halves.
The JS page writes the entry as the level gives it, because ESLint keeps the half of the preset and the plugin gives the gap to the tight half.

The pairs of the JS and Python pages change no warning, because only the C# and Markup pages list conflicts.

The Python build fails when the pair table and the `opposite` of the rule modules describe other pairs,
or when the owner of a pair is not the half with the `keep` role.
The JS build fails when a separating rule's declared `opposite` disagrees with the pair table,
or a source declares an opposite without a corresponding pair. Ownership queries do not declare pairs.

Both fail when the default half of a pair is not the one half in a level.

Each catalog records pair membership. Only JS and Python replace a preset half automatically;
the C# analyzer ranks the halves that a file or the preset enables.
A choice that sets both halves survives export and import, even when it matches the preset.

With `last-word = "formatter"`, Python removes the rules the formatter undoes from the chosen level and adds their opposites where they have one.
The preview and the `enable` and `disable` lists use that adjusted level.
For example, enabling `ZA3020` at the Stanza level writes `enable = ["ZA3020"]` when the formatter has the last word.

An opt-in rule needs an explicit choice unless the formatter selects it as an opposite.
The JS reader checks the levels and opt-in rules against the plugin build.
Each JS preset must keep the rules of the preceding level at `error` without options.
Each shared setting needs an example in a Settings section, and each rule option needs a row in the Options table.
For a string option, the effect cell names each choice in double quotes between backticks.

A default written as a whole number makes a bounded number input, with the bounds that the code of the language gives.
A default written as a quoted word makes a dropdown of the values that the code names, and the build fails when the page lists others.

A Python list whose items the code closes to a set of words, such as `named-argument-sources`, takes only those words,
and the build fails the same way.
Python accepts a rule code or name in `report-only` regardless of case.
For an enabled rule on that list, the preview says that `fix` leaves the finding unchanged.
A `receiver-roots` pattern must still have text after a leading `self.` or `cls.` is removed.

A list in JavaScript or TOML also takes `[]`, an explicit empty list.
The form keeps `[]` in the hash and writes an empty array.
A blank box resets the list to its default, and on a list whose default is empty, `[]` is that default and writes no line.

The effect cell of such a key names its values between backticks after its last colon,
and a whole number that the cell gives as `from X to Y` must equal the bounds of the code.

- [`src/writers/eslint-config.ts`](src/writers/eslint-config.ts) writes the `eslint.config.mjs` that loads
  [the parser and preset](../js/eslint-plugin/README.md#install), then the rules and options that differ from the preset and `settings.stanza`.
- [`src/writers/stylelint-config.ts`](src/writers/stylelint-config.ts) writes the `stylelint.config.mjs` of the JS page,
  which the [CSS rules](#the-css-rules-of-the-js-page) section describes.
- [`src/writers/toml.ts`](src/writers/toml.ts) writes the table for `pyproject.toml` or `stanza.toml`.
  It writes the level, the rules to enable or disable by code or name, and the keys that differ from their defaults.

The writers escape the quote and the backslash of a value for their syntax.

## The survey

The C# page, and no other, offers to propose settings from a survey of the visitor's code: a language whose descriptor has a `survey` entry shows it.
The Markup page shares the C# descriptor and leaves the entry out.
The way in is the panel above the pickers, and the summary line of the sticky bar, which shows once the pickers have scrolled out of view.

On the wide layout the left pane scrolls as one,
so the pickers scroll away with the lists and the Rules and Options tabs and the filter row stay pinned at its top.
The line shows once the pickers are out of view, on either layout.

The screens are a mode of the C# page and not routes of their own, because the loaded file lives in the tab and is dropped on reload.
A route is another HTML file, so moving to it would drop the file with the page.

The state holds the screen as `view`, and the hash names it as `survey=run`, `survey=load`, `survey=proposal` or `survey=check`, beside the form.
Each link between the screens is a link to such a hash, so Back returns to the screen the visitor came from.
A hash that differs from the form by its screen alone changes the screen and nothing else, so the filter stays.

A hash that names a screen that reads the file opens the screen that loads it, because a reload has no file.

[`src/editorconfig/survey.ts`](src/editorconfig/survey.ts) reads `stanza-survey.json` and computes the proposal from the catalog:
the pairs and the levels of the rules are the catalog's, and no table of them is kept here.

The page reads format 1 and format 2 of the file and refuses another with one line that names both.
Format 2 adds the counts of each setting that picks a variant, such as `stanza_region_padding`,
and of the rules it changes under each of its values.
A format 1 file holds none, so its proposal sets none of them.
The page refuses a survey with more than 256 line length buckets because the chart draws even the empty ones.

For each such setting the catalog knows, the proposal takes the value whose share of places that follow it reaches the threshold,
and the one with the fewest findings when several do.
A tie goes to the default, and between the others to the value the file lists first.

Once a value is taken, the proposal judges the rules the key changes by their counts under that value and not under the default,
before it judges the pairs and the single rules and picks the level.
Only the rules that report followed places, listed in `CountedRuleIds`, move with the value, so the others keep what the level gives,
and the value is written when one of them is on.

A rule that several keys change takes the counts of the first of them in the file whose value is not the default.
`ZA0404` is such a rule. The survey counts it under each key with the other keys at their defaults,
and the proposal reads those counts once `ZA0404` reports followed places.

A setting that no value reaches stays at its default.
A setting with no places is one the code sets itself, or one whose values never differ, and the proposal writes no line for it,
so the visitor keeps their own line for a key they already set.

The proposal writes a value only when it differs from the default and a rule that reads the key is on, as it does for `stanza_receiver_roots`.
The keys, their values and their defaults are the catalog's, so a new setting of that kind needs a row in `survey.ps1` and nothing here.

[`src/components/survey`](src/components/survey) draws the screens as a chunk that only a visitor who starts a survey fetches.
"Open it in the form" fills the form from the proposal, so each override is a changed rule.
Nothing is uploaded: the file is read in the tab with `File.text()`.

## The Markup page

The markup rules `ZA2001` to `ZA2010` and the six `stanza_markup_*` keys that `stanza-markup` reads have a page of their own.
No level holds a markup rule, so the page has no Level, Severity or formatter picker, and its address holds no level.
The C# page keeps `stanza_markup_literals`, which picks the C# literals the analyzer reads, and each page names the other under its pickers.

The build reads one catalog and splits it in two in [`build/readers/markup.ts`](build/readers/markup.ts).
That file is the one place that names the markup rules.
Each page keeps the groups of its own rules in the order of the analyzer readme.
For example, the Markup page keeps **Layout - Markup rules**.

The Markup page shows each example as the XML a markup file holds, because the reader cuts the C# raw string away.
It fails the build on an example that is not a raw string constant with indented markup.

The readme marks a markup rule `No level`, and the level table has no row for it.
The build fails when a markup rule has a level in either, when a rule that is no markup rule says `No level`, and when a markup rule ships on.
A key whose page says that `stanza-markup` ignores it, as `stanza_markup_literals` does, is the analyzer's alone.

The page writes the same `.editorconfig` as the C# page, with the none level held.

- A rule starts as `stanza-markup` applies it: `ZA2001`, `ZA2006` and `ZA2007` on, and the others off.
  Its dropdown reads `Default (Suggestion)` or `Default (Off)`, because there is no level to follow.
- The `[*.cs]` section holds a `dotnet_diagnostic` line for each rule that is on, because the analyzer enables no markup rule on its own.
- The section of the markup files writes `none` for a rule the tool applies that the visitor turned off,
  and a severity for a rule the tool leaves off that the visitor turned on.
- With **Markup section** clear, disabling a rule the tool applies by default writes `none` under `[*.cs]`.
  The analyzer reads the disable, and the tool keeps its default.
- The tool applies any severity but `none` alike, so a raised severity changes the `[*.cs]` section alone.
- The page writes `ZA2001`, `ZA2006` and `ZA2007` by default, and a file with only those lines imports as no change.
- Every setting writes each rule: one that is on at its severity, one that is off as a comment, and a `none` line where the tool would apply it.
- A pair, such as `ZA2001` and `ZA2002`, shows in the conflict warnings once the file enables both halves, as on the C# page.
- Enabling the other half of a pair turns off the half the tool applies, until the visitor sets that half too.
  The page then writes no line for it in `[*.cs]` and a `none` in the section of the markup files.

## The CSS rules of the JS page

The JS page lists the core rules of Stylelint that [`stylelint-config-stanza`](../js/stylelint-config/README.md) sets,
under **CSS (Stylelint config)**, after the rule families of JS Stanza.
[`build/readers/stylelint.ts`](build/readers/stylelint.ts) reads them into the JS catalog,
with the `stylelint` object of a rule that holds the entry of the config.

- The rules and the entry of each come from the `rules` object of `index.mjs`, in its order.
  The description, the `/* Before */` and `/* After */` examples and the options table come from the rule page,
  and the description is also the summary of the row.
- The build fails when the `js` fence of a page or the first column of its options table differs from the entry.
  It also fails when a page has no entry or an entry no page, and when a rule takes the name of a rule of JS Stanza.
- No level holds such a rule, so a level pick keeps what the visitor set for it.
- Its row offers on and off alone, and the page offers none of its options.
  The options table gives a row for each item of an option, with no default and no values to pick from.
- The **Stylelint config** checkbox in the bar of the `eslint.config.mjs` adds a second block, the `stylelint.config.mjs`.
  It extends `stylelint-config-stanza` and writes `null` for each rule the visitor turns off, and its **Download** button saves it.
- While the box is clear, the page writes the `eslint.config.mjs` alone, which never holds a CSS rule.
  Turning a CSS rule off ticks the box, because only that block writes the change.
  Clearing the box keeps the setting in the form and in the hash.
- In the hash, `css=1` ticks the box, and only the JS page reads it.
- The level hints and the naming test of JS Stanza leave these rules out, and a test of each checks the rules it leaves out.

## What the build reads

The build keeps no list of rules or options. It reads these files and fails with the name of any file it cannot parse:

| File | What the page takes from it |
| --- | --- |
| [`docs/csharp/rules`](../docs/csharp/rules) | The ID, the title, the tier line, the description, each `// Before` and `// After` example, and the bullets. |
| [`docs/markup/rules`](../docs/markup/rules) | The same of each markup rule. |
| [`docs/csharp/options`](../docs/csharp/options) | The key, the default, the value table, the examples, and the rules the page names. |
| [Analyzer readme](../dotnet/src/Nickelony.Stanza.Analyzers/README.md) | The category and family headings, row order, gap text, tier and level of each rule, and the defaults of the keys. |
| [`levels.txt`](../dotnet/src/Nickelony.Stanza.Analyzers.Package/levels.txt) | The level of each rule and its CSharpier mark, from the table the package writes its preset files from; a markup rule and a configuration check have no row. |
| [`docs/markup/Markup-behavior.md`](../docs/markup/Markup-behavior.md) | The names and extensions of the markup profiles. |
| [`MarkupDiagnostics.cs`](../dotnet/src/Nickelony.Stanza.Markup.Core/MarkupDiagnostics.cs) | The rules `stanza-markup` reads. |
| [`docs/csharp/Which-rule-owns-which-gap.md`](../docs/csharp/Which-rule-owns-which-gap.md) | The pairs of the pair table, with their default halves. |
| [`docs/csharp/Working-with-formatters.md`](../docs/csharp/Working-with-formatters.md) | The rules the section on layout that CSharpier undoes links, together with the rule pages that link that section. |
| [`assets/icons/Stanza.png`](../assets/icons/Stanza.png) | The image of the C# page's link preview and home-screen icon. |
| [`assets/icons/Stanza-Mu.png`](../assets/icons/Stanza-Mu.png) | The image of the Markup page's link preview and home-screen icon. |
| [`assets/icons/Stanza-JS.png`](../assets/icons/Stanza-JS.png) | The image of the JS page's link preview and home-screen icon. |
| [`assets/icons/Stanza-Py.png`](../assets/icons/Stanza-Py.png) | The image of the Python page's link preview and home-screen icon. |
| [`assets/icons/Stanza.svg`](../assets/icons/Stanza.svg) | The logo of the C# page, which [`src/icons/csharp.svg`](src/icons/csharp.svg) copies. |
| [`assets/icons/Stanza-Mu.svg`](../assets/icons/Stanza-Mu.svg) | The logo of the Markup page, which [`src/icons/markup.svg`](src/icons/markup.svg) copies. |
| [`assets/icons/Stanza-JS.svg`](../assets/icons/Stanza-JS.svg) | The logo of the JS page, which [`src/icons/js.svg`](src/icons/js.svg) copies. |
| [`assets/icons/Stanza-Py.svg`](../assets/icons/Stanza-Py.svg) | The logo of the Python page, which [`src/icons/python.svg`](src/icons/python.svg) copies. |
| [`assets/icons/Stanza-Rs.png`](../assets/icons/Stanza-Rs.png) | The image of the Rust page's link preview and home-screen icon. |
| [`assets/icons/Stanza-Rs.svg`](../assets/icons/Stanza-Rs.svg) | The logo of the Rust page, which [`src/icons/rust.svg`](src/icons/rust.svg) copies. |
| [`assets/icons/Stanza-Lua.png`](../assets/icons/Stanza-Lua.png) | The link preview and home-screen icon for Lua. |
| [`assets/icons/Stanza-Lua.svg`](../assets/icons/Stanza-Lua.svg) | The logo that [Lua](src/icons/lua.svg) copies. |

### JS Stanza

| File | What the catalog takes from it |
| --- | --- |
| [`docs/js/rules`](../docs/js/rules) | The name, the level line, the description, each `// Before` and `// After` example, the options table and the settings. |
| [JS readme](../js/eslint-plugin/README.md) | The category and family headings, row order, level and summary of each rule. |
| [JS metadata](../js/eslint-plugin/src/metadata.ts) | The presets, opt-in rules, opposites, option schemas, defaults, choices and bounds. |
| [`Rule-map.md`](../js/eslint-plugin/docs/Rule-map.md) | The pair table: the separating half and the tight half of each pair. |
| [`docs/js/stylelint/rules`](../docs/js/stylelint/rules) | The name, the description, the entry, the examples, the options table and the notes of each [CSS rule](#the-css-rules-of-the-js-page). |
| [`index.mjs`](../js/stylelint-config/index.mjs) | The CSS rules of `stylelint-config-stanza` and the entry of each, to check each page against. |

### Python Stanza

| File | What the catalog takes from it |
| --- | --- |
| [`docs/python/rules`](../docs/python/rules) | The code, the name, the level line, the description, each `# Before` and `# After` example, and the options table. |
| [Python readme](../py/README.md) | The category and family headings, row order, level and summary of each rule. |
| [`Configuration.md`](../docs/python/Configuration.md) | The keys of `[tool.stanza]`, their defaults and what they do. |
| [`metadata.json`](../py/metadata.json) | Option defaults and limits, and each rule's name, code, level, pair, role and `formatter_undoes` flag. |
| [`Rule-map.md`](../py/docs/Rule-map.md) | The pair table: the halves of each pair, the default half and the owner when both are enabled. |

`py/metadata.json` is written from the live objects of the tool,
and [CONTRIBUTING.md](../CONTRIBUTING.md#js-and-python) gives the command that writes it and the test that keeps it current.
The build reads the file, never the Python source, so it needs no Python and a refactor of that source cannot break it.

### Stanza for Rust and Lua

| File | What the catalog takes from it |
| --- | --- |
| [`docs/rust/rules`](../docs/rust/rules) | The name, level, description, `// Before` and `// After` examples, notes and options of each Rust rule. |
| [`docs/lua/rules`](../docs/lua/rules) | The same for Lua, with `-- Before` and `-- After`. |
| [Rust and Lua rule map](../rust/docs/Rule-map.md) | The category and family headings, row order, page links and levels under **Mirrored**. |
| [Rust configuration](../docs/rust/Configuration.md) | The keys of `stanza.toml`, their defaults and what they do. |
| [Lua configuration](../docs/lua/Configuration.md) | The formatter choices for Lua. |
| [Rust metadata](../rust/crates/stanza-rust/metadata.json) | The keys, defaults, choices, levels and rule names that `stanza-rs` accepts. |
| [Lua metadata](../rust/crates/stanza-lua/metadata.json) | The same for `stanza-lua`. |

[The reader](build/readers/stanza.ts) follows the headings and rows of the rule map for each language.
It checks the names and levels against the pages and metadata.
[CONTRIBUTING.md](../CONTRIBUTING.md#rust) gives the commands that write the metadata.
Each page downloads only its own table, so copy that table into an existing `stanza.toml` to keep the other one.

A test checks these tables against the files the build reads. It also checks that the Pages workflow watches those files.

The build ships the catalog as a JSON string that the page parses with `JSON.parse`, which V8 parses faster than an object literal.
It keeps each link as its address and each highlighted token as `<t3>text</t>`, and [`src/util/compact.ts`](src/util/compact.ts) writes both back as the page shows them.

The header and the tab of each page show its logo from `src/icons`, a copy of its SVG in `assets/icons/` that a test keeps byte for byte.
Copy it again when a logo changes.

A code fence on a rule or option page opens with triple backticks in the first column, with at most a language after them,
so an example never sits inside a list item.
The build fails on any other fence, and a `Repository` guard fails on it in the C# pages.

A link in a page is an `https://` address or a path of the repository, which the build rewrites to a GitHub address.
The build fails on any other target, on a link with a title or a parenthesis in its address, on an image,
and on bold written with underscores.
A link to a rule or option on the same page selects it in place. A link to a counterpart opens its Markdown file on GitHub.

The first column of an option's value table decides its input:
literal values make a dropdown, `a number from 1 to 64` makes a bounded number, a comma separated list makes text,
and `a profile name` makes a dropdown of the profiles.
Backticks in the list cell name the allowed entries, as on the [keyword page](../docs/csharp/options/stanza_doc_langwords.md).

## The pickers

- The **Level**, **Severity** and **On conflict with CSharpier** pickers set the `StanzaLevel`, `StanzaSeverity`
  and `StanzaFormatter` properties of the package.
  The build reads the level of each rule from `levels.txt` and checks it against the **Level** column of the readme and the tier line of the page.
- A markup rule has no level, so the [Markup page](#the-markup-page) has none of these pickers.
- A configuration check, a rule of `ZA11xx`, is outside the levels: the readme says `Every level`, the level table has no row for it,
  and the form keeps it on at the tier of its page whatever the severity picker says.
- The build fails when a rule that is no configuration check says `Every level`, and when a configuration check ships off or has a level.
- **Stanza wins** is the `stanza-format` formatter, and **CSharpier wins** the `csharpier` one.
- Picking a level fills the form: its rules are on at the picked severity, and the others are off.
  Rules the visitor set against the old level are dropped, after the visitor confirms.
- The `csharpier` formatter changes only the Stanza level, as the package does:
  it turns off the rules marked `csharpier-off` and turns on those marked `csharpier-on`.
- The summary beside the form, such as **Recommended plus 2 changes**, counts overrides and explicit pair choices.
  An [import](#what-it-reads-from-an-editorconfig) can add a reset or suppression that overrides a parent file.

## What it writes

This is the C# page; the Markup page writes the second block alone.

- The first block holds the MSBuild properties, without the ones at their default.
- The second block is the `.editorconfig`.
  The C# section omits a rule that matches the level unless **Every setting** is on,
  the import keeps a scoped line or both halves of a pair are explicit.
  Keeping both halves keeps the owner the analyzer picks.
- A rule the level leaves off is enabled by a `dotnet_diagnostic.<id>.severity` line, as [Terms](../docs/Terms.md) says.
- A key writes a line when its value differs from the default its page or the readme gives. An import can also keep an explicit default.
- A page whose `Default:` line gives the tool another default, such as `stanza_markup_scope`, has no default in the markup section.
  Any value you pick for it goes there.
- `stanza-markup` reads its own section, so a rule it reads and a key it reads also go under the extensions of its profiles.
- The tool reads only the file and never the level, so its section is held against the tool's own default.
  It repeats each rule of the level that the tool reads, and a level never turns off a rule the tool applies by default.
- Clearing **Markup section** leaves that section out.
  A comment flags a change that would appear only there.
  The Markup preview says when the tool's default differs from the analyzer setting.
- A key that picks a profile for each file, such as `stanza_markup_profile`, gets a comment above its line,
  because the profile applies to every file the section matches.
- **Every setting** writes each rule of the level at its severity and each key with a literal default, so the file works without the properties.
  A rule the level leaves off is a comment, unless the package would turn it on, and then the line is `none`.
- **Every setting** adds no default for a key whose page opens with **Experimental.**
  An explicit default in `[*.cs]` survives import and outranks the global config of a survey.
- The **Every setting** tooltip says its `none` lines and comments hold only for a project that sets the same level, or none.
- The page keeps the configuration in the address hash, and the theme and the **Diff marks** choice in local storage.
  Without the marks, the preview shows the code alone, with a blank line as an empty line.
- The **Download** button saves the `.editorconfig` block as a file.
  A browser that drops the leading dot of a download name, such as Chrome and Edge, saves it as `editorconfig`, which you rename.
- In the hash, `all=1` turns on **Every setting**, `markup=0` turns off the **Markup section**,
  `extensions` keeps the imported markup scope, and `sel` holds the ID or key of the rule or option the preview shows.
- A setting uses its rule ID or option key. An imported line can carry the prefix `analyzer.`, `markup.` or `both.` to keep its scope.
  In a hand-edited link, a prefixed value takes precedence over a conflicting value without a prefix.
- If the same rule has the same severity with and without the prefix, the link keeps the choice explicit.
  A prefixed `level` value keeps the line tied to the preset, as in `analyzer.ZA0017=level`.
  A fixed markup severity that coincides with the picker uses `fixed-`, as in `markup.ZA0908=fixed-warning`.
- A hash edited by hand that holds a `sel` selects that row and clears the filter, so the row is not hidden.

## What it reads from an `.editorconfig`

**Import** reads a file, replaces changed settings after confirmation and reports what it skipped.
It keeps the pickers and compares each line with their level.

A severity that matches the level follows the **Severity** picker, even when **Every setting** writes it in both sections.
The file keeps the line because it can enable a rule that a parent file disables.
An explicit choice of both halves of a pair keeps both overrides.

- A file over 1 MB or with a NUL character is refused whole, and the form stays as it was.
- The form holds no settings for individual paths.
  It reads a section for the analyzer if it covers every C# file, and for `stanza-markup` if it covers every file of a markup extension.
  The lines above the first section count as C#, as in a `.globalconfig`.
- The markup section keeps the extensions the file sets, so an import from `[*.xml]` limits later edits to XML files in that section.
- The last value of each setting wins within each extension.
  If the extensions need different settings, the page refuses the file and keeps the form unchanged.
- Opening a survey proposal in the form keeps the imported extensions.
- The default Markup download needs only the analyzer section. Importing it leaves **Markup section** checked or clear as it was.
  An import with changes for the analyzer alone clears that checkbox so the changes stay out of markup files.
- The importer recognizes `*` and `**` with or without an extension, and combines alternatives in braces.
  For example, `[*.cs]`, `[**.cs]`, `[/**.cs]` and `[*.{cs,vb}]` cover C# files at every depth.
- A slash anywhere in a header anchors all its alternatives to the directory of the `.editorconfig`.
  In `[{*.cs,**/*.cs}]`, the first alternative covers that directory alone and the second needs at least one directory below it.
  The importer skips `[**/*.cs]` and `[/*.cs]` on their own.
- The importer keeps the case and spaces inside the brackets, as Roslyn does.
  Neither `[*.CS]` nor `[*.{vb, cs}]` covers the C# files.
- A glob can reach both tools, as `[*]` and `[*.{cs,xml}]` do,
  and then each line goes to the analyzer and, if `stanza-markup` reads it, to the tool too.
- A missing closing bracket ends the markup section. Roslyn keeps reading the preceding C# section.
- If the tools then disagree on a shared setting, the form refuses the file.
  Writing the setting under `[*.cs]` could change what `stanza-markup` reads through an inherited profile.
- A header that needs more than 64 alternatives or 4096 characters to expand is not read as a glob, and its section is skipped with a note.
- A brace or a comma in a `[...]` class, or after a backslash, is a literal in a header, as in the glob matcher of `stanza-markup`.
- The form holds one value per setting. It refuses a file that sets different values for the same rule or key in C# and markup.
- A setting in one section stays there even when you turn on **Every setting** or **Markup section**.
  This includes a key only `stanza-markup` reads.
  For example, `stanza_markup_profile = xml` under `[*.cs]` stays in that section because a profile can override the file extension.
- The form resolves overlapping sections first. It refuses a file if a rule or a non-list option still has the value `unset`.
  It can write `unset` for a list.
- A `none` under `[*.cs]` survives import even when the preset leaves the rule off, because a parent file can enable it.
- The page keeps explicit defaults in either section because they can override a parent file.
  For example, `stanza_markup_enabled = true` under `[*.xml]` enables XML even when a parent disables it.
- Editing a setting replaces its imported line with the usual choice for both tools.
  The opposite rule keeps its own imported scope, even after you turn **Markup section** off and on.
- Enabling a rule in the markup section alone leaves an inherited choice of its opposite in place.
- When both sections enable a rule and only the markup section disables its opposite that the tool applies by default,
  the form treats that suppression as part of the choice. It drops the suppression when you undo the choice.
- A section for a path or another file type, such as `[tests/**/*.cs]`, is skipped, and one entry counts its Stanza lines.
- A line is read as `stanza-markup` and Roslyn read it: `=` or `:` ends the key, and a trailing `#` or `;` comment is cut.
  A `stanza_` value keeps a colon, which only a `csharp_` value drops as its `:severity` suffix.
- The form lists skipped Stanza lines by number.
  It skips an unknown rule or key and, apart from `unset`, an invalid severity or option value.
  A line of another setting, such as `indent_style`, is counted and left alone.
- The report lists the first 200 skipped lines and counts the rest.
- The form reads the five severities, `default` and the alias `refactoring` for `silent`, as Roslyn does.
- A rule or key that the other of the two pages holds is skipped, and its note says to import the file there.
- A `default` line in the C# section restores the rule's shipped setting, even when a preset enables the rule.
  On the C# page, choose **Level** in the rule's row to remove the reset.
  A `default` under markup alone leaves the analyzer at the picked level.
- An imported C# reset or suppression counts as a change unless **Every setting** already supplies the suppression.
  **Reset all**, another import and a level change ask for confirmation before dropping those changes.
- An option at its default counts as unchanged.
  A severity that matches the level does too, unless both halves of the rule pair are explicit.
- A value in the C# section alone is held against the analyzer's default,
  so the `stanza_markup_scope = all` that **Every setting** writes is no change.
  The same value in a markup section too, as in `[*]`, is a change, because the tool has no default for it.
- In a section for markup files alone, a C# rule or key that `stanza-markup` does not read is skipped, and its note says so.

## Conflict warnings

The page lists the rule combinations that fight each other in the output, above the `.editorconfig` code:

- When a file enables both halves of a pair, the warning names the owner. The other half reports nothing there.
- For a shared pair the preview and warning name the owner for each tool.
  The page skips a markup section that is off or disables the tool.
- The build reads the pairs and their default halves from the pair table of `Which-rule-owns-which-gap.md`.
- A file enables a rule by a line of its own or by **Every setting**.
  The analyzer also reads the preset file that the package adds for any pick but the Recommended level at suggestion.
- A half that a line of the file enables owns the gap over a half that only the preset file enables, as in the analyzer.
- The `csharpier` formatter hides the rules CSharpier undoes, apart from one the configuration sets, and warns about one that is enabled.
