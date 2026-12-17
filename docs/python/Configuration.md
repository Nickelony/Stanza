# Configuration

The `check`, `fix` and `format` commands read `[tool.stanza]` from the nearest `pyproject.toml` that has the table,
searching from the working directory upward.
`--config <file>` names a file instead. `--level` and `--last-word` replace their keys for that run,
and `--enable` and `--disable` add to the `enable` and `disable` keys.
A rule that both name stays off, because `disable` applies last.

```toml
[tool.stanza]
level = "stanza"
enable = ["ZA3016"]
disable = ["separate-guard-clauses"]
exclude = ["migrations/**", "build/"]
report-only = ["ZA3002"]
formatter = "ruff"
assertion-roots = ["assert*", "expect", "pytest.raises"]
guard-roots = ["check_argument"]
subscription-roots = ["connect", "subscribe"]
max-loose-run-size = 3
named-argument-min-arguments = 3
named-argument-ignore = ["log.*"]
```

A key the table does not know is an error, and so is a value of the wrong type,
a number out of its bounds, a word the key does not list and a source that `named-argument-sources` does not know.
Each stops the run with an error that names the key, and the command exits with code 2.

A `source-roots` entry must name an existing directory, read from the configuration file's directory.
A missing path, a file and `~`, which is not expanded, are errors that read
`'source-roots' in [tool.stanza] names <path>, which is not a directory.`

An entry that is a filesystem root, a drive root or the home directory is an error too, and it reads
`'source-roots' in [tool.stanza] names <path>, a filesystem root or the home directory.`
The [`ZA3501` page](rules/ZA3501-name-call-arguments.md#options) owns the effect of the call keys.

Leave `source-roots` empty unless the [detected roots](rules/ZA3501-name-call-arguments.md#options) are wrong.
When you set it, name every directory whose code imports, patches or overrides yours, so `["src", "tests"]` and not `["src"]` alone.
`ZA3501` and `ZA3502` leave a call that a test patches as written, and they see only the patches under the named roots.
A name they add to a call a test patches elsewhere can make an assertion such as `assert_called_once_with("alice", True)` fail.

## Keys

| Key | Default | Effect |
| --- | --- | --- |
| `level` | `"recommended"` | The preset to start from: `none`, `minimal`, `recommended` or `stanza`. |
| `enable` | `[]` | Rules to add to the preset, each by code or by name. An opt-in rule is in no preset, so it needs this key or `--enable`, apart from the tight halves that `last-word = "formatter"` turns on. |
| `disable` | `[]` | Rules to remove from the preset, each by code or by name. |
| `exclude` | `[]` | Globs for the paths the [command line](#command-line) skips, read from the working directory. `**` crosses directories and `dir/**` skips a tree. |
| `report-only` | `[]` | Rules whose fixes `fix` and `format` never apply, each by code or by name. |
| `formatter` | `"auto"` | The formatter that `stanza-py format` runs first: `auto` detects it, and `ruff`, `black` or `none` name it. The other commands ignore it. |
| `last-word` | `"stanza"` | Who keeps the blank lines a formatter removes and a `stanza` rule writes. [Working with formatters](Working-with-formatters.md#who-has-the-last-word) says what each value does: `stanza` or `formatter`. |
| `assertion-roots` | see below | The patterns that make a call an assertion. |
| `receiver-roots` | `[]` | The patterns that select the receivers whose direct operations form groups, as [Receiver groups](#receiver-groups) says. |
| `receiver-comparison` | `"root"` | What an owner is compared by: `root` for its first name or `path` for the whole owner. |
| `region-padding` | `"padded"` | Whether `ZA3401` also writes a blank line inside a region, below `# region` and above `# endregion`: `padded` or `tight`. |
| `suppression-block-padding` | `"tight"` | Whether `ZA3403` writes a blank line inside a suppression block, below its opening comment and above its closing one, or `ZA3404` removes the lines there: `padded` or `tight`. |
| `declaration-shapes` | `"split"` | Whether tuple and list unpacking share the ordinary declaration runs: `merge` or `split`. |
| `return-gaps` | `"multiline"` | When [`ZA3013`](rules/ZA3013-separate-jump-statements.md#options) sets a value return apart: `multiline`, `multiline-or-unrelated` or `unrelated`. |
| `base-call-gaps` | `"both"` | Which calls [`ZA3014`](rules/ZA3014-separate-base-call.md#options) sets apart: `both`, `opening` or `closing`. |
| `guard-roots` | `[]` | The patterns that make a bare call a guard, for `ZA3012` and for the guards `ZA3014` skips. |
| `subscription-roots` | see below | The patterns that make a call a subscription. |
| `max-loose-run-size` | `3` | The most statements or members a loose run holds before `ZA3052` and `ZA3053` join it. `0` turns both off. |
| `named-argument-min-arguments` | `4` | The fewest arguments a call writes before `ZA3501` names them, from 0 to 1000. `0` turns the rule off. |
| `named-argument-match` | `"allow"` | Whether `ZA3501` leaves a leading identifier of its parameter's name unnamed: `allow` or `require`. |
| `named-argument-literals` | `"keywords"` | The literals that start the names `ZA3502` writes: `keywords` for `True`, `False` and `None`, or `bool` for the first two. |
| `named-argument-sources` | `["project", "stdlib", "installed"]` | Where a callee may be defined for the call rules to name its call: `project`, `stdlib` or `installed`. |
| `named-argument-methods` | `"all"` | The methods a call through `self`, `cls` or `super()` may name: `all`, `private` or `none`. |
| `named-argument-ignore` | `[]` | Globs of callees that neither call rule names, matched against the callee as written and as resolved. |
| `source-roots` | `[]` | The directories read as the project, each relative to the configuration file and read as a whole tree. Empty detects them from each file. |

## Patterns

A pattern is a shell-style glob, and it matches a call when it matches the dotted path of the callee or any single name along it.
The path of `self.assertEqual(a, b)` is `self.assertEqual`, so `assert*` and `self.assert*` both match it.
[`ZA3062`](rules/ZA3062-keep-initialization-with-calls.md) tests a chain differently, as its page says.

The default `assertion-roots` are `assert*`, `expect`, `pytest.raises`, `pytest.warns` and `pytest.deprecated_call`.
An `assert` statement is an assertion whatever the list says, and a `with` block is one when all its items are calls that match.
The rules that group calls read the same list, so they agree on which statements are assertions.

The default `subscription-roots` are `connect`, `disconnect`, `subscribe`, `unsubscribe`, `add_listener`, `remove_listener` and `add_done_callback`.
A call that matches `assertion-roots` is an assertion before it is a subscription.

The default `guard-roots` list is empty, so only an `if` that jumps and an `assert` are guards.
`ZA3012` reads the list for the guards that open a block, and `ZA3014` for the guards it skips before it judges a base call.

The roots of the C# analyzers and JS Stanza are exact names, but these are globs on the dotted path or on any name along it.
Python test frameworks name assertions by family, such as `assertEqual`, `assert_called_once` and `pytest.raises`.

An explicit empty list means no roots,
so `assertion-roots = []` makes no call an assertion and `subscription-roots = []` makes no call a subscription.
The C# analyzers read an empty value as the defaults and spell no roots as `none`. A key left out keeps its default.

## Receiver groups

`receiver-roots` selects the receivers whose direct operations form groups for `ZA3004`, `ZA3010` and `ZA3064`.
A pattern is a case-sensitive glob, matched against the dotted owner of an operation or against any one name of it.
`"*"` selects every receiver, an empty list selects none, and a pattern that is blank, or blank once `self.` or `cls.` is dropped, is refused.

- A leading `self` or `cls` is dropped from the owner and from a pattern, so `"db"` and `"self.db"` select `self.db`.
- `"*.db"` selects `object.db` but not `self.db`, whose owner is `db` once `self` is dropped.
- `"self"` selects only a member named `self`, such as `object.self`.
- An operation is a single-line call, awaited or not, or a write to a member, an augmented one included.
  Its owner is its written path without the method or the member,
  so `object.child.save()` and `object.child.name = name` share `object.child`.
- Only a written path of names has an owner. An indexed, computed or call-produced receiver, `super()`,
  and a call directly on `self` or `cls` have none.
- `receiver-comparison = "root"` compares the first name of the owner, so `db.items.add(x)` and `db.flush()` share `db`.
  `"path"` compares the whole owner, so they form two groups.
- An operation that shares a line with another statement joins no receiver group,
  so in `start(); db.load()` the call to `db.load()` cannot group with `db.save()` on the next line.
- A multi-line operation, a comment, a directive or a gap a formatter owns ends a group. A class body has no groups.
- An assertion and a guard helper are no operations. A subscription call on the receiver joins its group,
  and the other grouping rules still read it as a subscription.
- The calls on a selected receiver form one run for `ZA3004`, awaited or not, only while `ZA3004`, `ZA3010` or `ZA3064`
  is enabled. Otherwise `ZA3006` reads an awaited call as it reads any other.

## Declaration shapes

With `declaration-shapes = "split"`, `ZA3002`, `ZA3003` and `ZA3055` group tuple and list unpacking together, apart from ordinary bindings.
`merge` lets an unpacking assignment share a run with an ordinary one.

## Opt-in rules

A rule whose level is opt-in belongs to no preset, so `enable` or `--enable` turns it on.
At the `stanza` level, `last-word = "formatter"` also turns on `ZA3142`, `ZA3152` and `ZA3162`.
The rules of a pair do opposite things at one gap, so naming one half replaces the other at the level.

[The pair table](../../py/docs/Rule-map.md#pairs-and-their-default-halves) says which half owns the gap when both are named.
The rules that keep a run, `ZA3055` and `ZA3056`, judge the runs of the grouping rules that are enabled.

## Command line

```text
stanza-py check [paths] [--config FILE] [--level L] [--last-word W] [--enable RULES] [--disable RULES]
                [--exclude GLOB] [--stdin-filename PATH] [--diff]
stanza-py fix   [paths] [--config FILE] [--level L] [--last-word W] [--enable RULES] [--disable RULES]
                [--exclude GLOB] [--stdin-filename PATH]
stanza-py format [paths] [--config FILE] [--level L] [--last-word W] [--enable RULES] [--disable RULES]
                 [--exclude GLOB] [--stdin-filename PATH] [--formatter F] [--check] [--reset]
stanza-py rules
```

- A path is a file or a directory, and `-` reads standard input.
  `fix -` and `format -` without `--check` write the fixed text to standard output, and `check -` prints its findings.
  When `fix` or `format` takes both `-` and files, it writes file status messages to standard error.
- `--stdin-filename` gives the path for project detection and for the formatter. It does not select the configuration.
  Without it, the call rules use the text itself, `source-roots`, the standard library and installed packages.
- Without a path, `check`, `fix` and `format` read the working directory.
- A directory scan skips `.git`, `.hg`, `.svn`, `.venv`, `venv`, `__pycache__`, `node_modules`, `.tox`, `.nox`, `.mypy_cache`, `.ruff_cache`,
  `.pytest_cache`, `build`, `dist`, `.eggs` and every `*.egg-info` directory, and it skips every `.pyi` stub.
- A directory scan skips symbolic links to directories and Windows directory junctions.
  The command follows them when you name the linked directory or a file under it.
- The CLI skips a `.pyi` file passed as a path. A name given to `--stdin-filename` leaves standard input in scope,
  so `stanza-py check --stdin-filename test.pyi -` checks the text.
- The command skips files and directory trees that match `exclude` or `--exclude`.
  Within the working directory, a glob can match a link by its own name or its target.
  The [call rules](rules/ZA3501-name-call-arguments.md#what-it-names) can still read excluded modules
  to check signatures, overrides and test doubles.
- `generated/**` skips `generated` at any depth. Use `./generated/**` to skip only the one in the working directory.
  Use `../generated` for a sibling of the working directory.
- For an absolute pattern, the command also tries the path with links and short names resolved
  up to the first segment that contains `*` or `?`.
- On Windows, `\` also separates path segments.
  Absolute patterns and those starting with `./` or `../` ignore case, even in case-sensitive directories.
- Repeat `--exclude` for separate globs. Each flag excludes the whole glob and each comma-separated part.
  For example, `--exclude "sample,rev.py"` skips `sample,rev.py`, `sample` and `rev.py`.
  To skip only `sample,rev.py`, set `exclude = ["sample,rev.py"]` in `[tool.stanza]`.
- `check` exits with 1 for any unsilenced finding of an enabled rule, including an [empty region](rules/ZA3407-remove-empty-regions.md),
  and with 0 when there are none.
- On a missing path or an unreadable configuration, `check`, `fix` and `format` exit with 2 before handling any file.
- A file that does not parse and a directory that cannot be opened also end a command with 2, after it has handled the other files.
  The command names each such file and directory on stderr.
- `fix` and `format` check the proposed bytes before writing a file or standard output. `format --check` runs the same check.
  If a moved encoding declaration changes how Python decodes them, the command skips that file and exits with 2.
- Before replacing a file, `fix` and `format` check its identity and bytes against the original.
  On a mismatch, the command leaves the file alone and exits with 2.
  A save between the check and replacement can still be lost.
- `--enable` and `--disable` take rule codes or names, separated by commas, and may repeat.
- `format` formats each file with the `formatter`, fixes the result, and runs the two again to check that the result settles,
  ending with the rules under `last-word = "stanza"` and with the formatter under `"formatter"`,
  as the [formatter page](Working-with-formatters.md#the-format-command) says.
  `--formatter` replaces the `formatter` key for the run, and `--check` writes nothing.
- `--reset` runs the [reset](../Terms.md#reset) over each file first, as the [formatter page](Working-with-formatters.md#reset) says.
- `format` exits with 1 when `--check` finds a file it would change, or when a file has not settled after the last round.
  It exits with 2 when no formatter is found, a formatter is not installed or refuses a file, or `--reset` comes with `--check`.
- `fix` and `format` skip the fixes of `report-only` rules. Other rules and the formatter can still change the text.
  Both commands list the remaining findings of these rules on stderr, `format --check` included, and do not count them toward exit code 1.
- `check` still reports a rule that `report-only` lists, and exits with 1 for it.
- `stanza-py rules` lists the codes, levels and names without reading the configuration.

## Silencing

- `# noqa` on the first line of the statement below a gap silences every finding there, and `# noqa: ZA3001, ZA3005` names the codes.
  A code prefix such as `ZA3` silences the family.
- A call finding takes its `# noqa` on the first line of the call's statement, on the line where the call starts or on the line of its `(`.
  `named-argument-ignore` takes a call away from both call rules, while a `# noqa` silences only the rule that owns the call.
- `# ruff: noqa: ZA3001` and `# flake8: noqa` on a line of their own silence the named codes, or every code, for the file.
- A rule that removes a blank line hands its gaps on, as a C# pragma does.
  A line `# noqa` leaves its gap judged as if the rule were off there, so another rule may write or remove its blank line.
- A file-wide `# noqa` that names such a rule turns it off, so the other rules judge the file as they do without it.
- A silenced finding of a rule that adds a blank line or names a call is not handed on: the gap or the call stays as written.

## flake8 and pre-commit

Installing Python Stanza leaves the flake8 plugin off.
To enable it, run `flake8 --enable-extensions=ZA3 src` or add `--enable-extensions=ZA3` to your editor's flake8 arguments.
To show only Stanza findings, run `flake8 --enable-extensions=ZA3 --select ZA3 src`.
`--select ZA3` alone leaves the plugin off.

To enable Stanza for the project, put these settings in `.flake8`.

```ini
[flake8]
enable-extensions = ZA3
stanza-level = recommended
```

`--stanza-level` overrides `stanza-level`, which overrides the level in `[tool.stanza]`.
The plugin reads the rules and options from `[tool.stanza]`.
flake8 selects the files and the plugin reports findings without formatting, so `exclude` and `formatter` have no effect there.

Ruff has no plugin system, so an editor that runs Ruff shows these findings through flake8 or through `stanza-py check`.

- The plugin takes the filename flake8 passes as the path of the file, so the call rules resolve its calls against its project.
  It skips `.pyi` files, including standard input named with `--stdin-display-name test.pyi`.
- Pass `--stdin-display-name path/to/file.py` to resolve calls from standard input against the file's project.
  Without a path, flake8 names the text `stdin`, and the plugin looks for installed modules on `sys.path`.
  `python -m flake8` can find modules in the working directory this way, while `flake8.exe` may miss them.

The file `.pre-commit-hooks.yaml` defines the hooks `stanza-py-check`, `stanza-py-fix` and `stanza-py-format`.
It sits in `py/`, and pre-commit reads it from the root of a repository,
so a project that installs the package from this repository declares them as local hooks:

```yaml
repos:
  - repo: local
    hooks:
      - id: stanza-py
        name: stanza-py
        language: python
        entry: stanza-py fix
        args: ['--']
        types: [python]
        additional_dependencies: ["nickelony-stanza @ git+https://github.com/Nickelony/Stanza.git#subdirectory=py"]
```

The `--` ends the options so the command treats a name such as `-hello.py` as a path.
If you set `args`, you replace the hook's defaults, so end your list with `--`, as in `args: ['--enable', 'ZA3407', '--']`.

Run the `fix` hook after the formatter, as the [formatter page](Working-with-formatters.md#run-order) says, or use the `stanza-py-format` hook alone.

- Under the default `last-word = "stanza"`, run the formatter, `fix`, the formatter and `fix` again while a call rule is enabled,
  so a call that a name widened gets wrapped. The chain ends with `fix` and runs no formatter check,
  because the formatter would undo the element and import rules.
- Under `last-word = "formatter"`, run the formatter again after `fix` while a call rule is enabled.

The `stanza-py-format` hook runs the formatter itself, in an environment that holds only what `additional_dependencies` lists.
Add the formatter the project configures, as in `["nickelony-stanza @ git+...", "ruff"]`,
because `auto` finds a configured formatter that is missing from that environment and fails with exit code 2.
