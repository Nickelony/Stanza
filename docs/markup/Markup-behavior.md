# Markup behavior

`stanza-markup` lays out each file under one profile, and the profile decides which elements the rules see.
Outside a [reprinted](../Terms.md) `<member>` body, the tool changes only whitespace and the tags of an empty element.
It changes the [gaps](../Terms.md) between elements, the blank lines inside an element,
the space before the slash of a self-closing tag, and the space between a comment marker and its text.

The [Markup encoding](Markup-encoding.md) page covers how a file's encoding is chosen,
and the [Markup](Markup.md) page opens the rest of the tool's pages.

## Profiles

A profile is the whole per-file-type policy.

- `--profile` forces one for the whole run.
- Otherwise a valid `stanza_markup_profile` entry decides, and the extension mapping is the last resort.
- A profile lays out well formed XML only.
  A document with no root element is accepted only when it holds nothing but comments, processing instructions and whitespace,
  and its comment markers are still laid out.

| Profile | Extensions | What it lays out |
| --- | --- | --- |
| `xml` | `.xml`, `.config` | a gap between two neighboring element children whenever either of them is multi-line |
| `msbuild` | `.csproj`, `.vbproj`, `.fsproj`, `.vcxproj`, `.props`, `.targets`, `.proj`, `.projitems`, `.shproj` | container elements only |
| `slnx` | `.slnx` | container elements only |
| `xaml` | `.xaml`, `.axaml` | container elements only, and never inside a property element |

- *Container elements only* keeps a project file quiet:
  a `PackageReference` whose *attributes* merely wrapped over two lines is a [leaf](../Terms.md),
  so it can never trigger a blank line.
- A `.slnx` project entry is a leaf: `<Project Path="..." />` is self-closing,
  so it never triggers a blank line.
- A `<Folder>` that holds projects is a container, and gets blank lines like any other element.
- The `xml` profile counts a wrapped leaf as *multi-line*, so it separates that leaf from its neighbors.
- No profile claims `.resx`, so a directory scan leaves it out.

To count a wrapped leaf as multi-line under a profile that lays out container elements only,
see [Making the scope uniform](#making-the-scope-uniform).

### Making the scope uniform

Beyond the extensions they claim, the profiles differ in these policies:

- The scope decides which elements count as multi-line.
- Only `xaml` skips property elements.
- Only `xml` shields an HTML element that needs an end tag from [the empty-element rule](#what-it-changes).

Override the scope per file type:

```ini
[*.{csproj,vbproj,fsproj,vcxproj,props,targets,proj,projitems,shproj,slnx,xaml,axaml}]
stanza_markup_scope = all
```

Overriding the scope changes only how a wrapped leaf counts;
`xaml` still skips property elements, and `xml` still keeps HTML end tags.
A valid [`stanza_markup_scope`](../csharp/options/stanza_markup_scope.md) overrides the profile's scope
whether `--profile`, [`stanza_markup_profile`](../csharp/options/stanza_markup_profile.md) or the extension picks the profile.

## What it changes

The tool applies the markup rules `ZA2001` to `ZA2010`, which the C# analyzers share, and has no C# levels.
A `dotnet_diagnostic.<id>.severity` line enables or disables a rule in the tool and in the analyzer alike,
and the tool reads no other key for that.

Each rule below says whether the tool applies it unless a file disables it or only where a file enables it.
A severity of `default` asks for the rule's setting in the tool, so it keeps on a rule the tool applies unless a file disables it.

The analyzer applies the rules to multi-line raw string literals that a C# file marks as XML only,
with `[StringSyntax("xml")]` on the target or a `// language=xml` comment above the literal,
and the option [`stanza_markup_literals`](../csharp/options/stanza_markup_literals.md) changes that.
The tool ignores that key.
Only the tool reports [`ZA2901`](tool/ZA2901-Report-a-file-that-could-not-be-read-or-parsed.md)
and [`ZA2902`](tool/ZA2902-Reprint-the-body-of-a-documentation-member.md).

- The [separating rule](../Terms.md), [`ZA2001`](rules/ZA2001-Separate-multi-line-markup-elements.md),
  and its [tight rule](../Terms.md), [`ZA2002`](rules/ZA2002-Keep-multi-line-markup-elements-together.md), are a pair;
  [the pair table](../csharp/Which-rule-owns-which-gap.md#pairs-and-their-default-halves) says which half a file gets.
  A file that enables both from one source gets `ZA2001`.
- The single-line tight rule, [`ZA2003`](rules/ZA2003-Keep-single-line-markup-elements-together.md), applies only where a file enables it.
- Where a file enables [`ZA2004`](rules/ZA2004-Separate-a-commented-markup-element.md), it adds a blank line above a leading comment
  or processing instruction between single-line elements, even with `ZA2003` on.
- The padding rule, [`ZA2005`](rules/ZA2005-Remove-markup-element-padding.md),
  removes the blank lines beside the tags of an element and applies only where a file enables it.
- The blank-line cap, [`ZA2006`](rules/ZA2006-Collapse-extra-blank-lines-between-markup-elements.md), applies unless a file disables it.
- The comment-marker space, [`ZA2007`](rules/ZA2007-Separate-a-markup-comment-marker-from-its-text.md), applies unless a file disables it.
- The slash [pair](../Terms.md), [`ZA2008`](rules/ZA2008-Separate-the-slash-of-a-self-closing-markup-element.md) and [`ZA2009`](rules/ZA2009-Keep-the-slash-of-a-self-closing-markup-element-tight.md),
  applies neither half unless a file enables one. A file that enables both from one source gets `ZA2008`.
- The empty-element rule, [`ZA2010`](rules/ZA2010-Write-an-empty-markup-element-as-a-self-closing-tag.md), applies only where a file enables it, and takes the slash shape of the pair above.
- `xml:space="preserve"` does not stop the empty-element rule, because the element holds no whitespace.
- In the `xml` profile, the empty-element rule leaves a lowercase HTML element that needs an end tag as written,
  such as `div`, `span` or `script`.
- A reprint also applies the documentation clean-ups, those of [`ZA0903`](../csharp/rules/ZA0903-Remove-documentation-padding.md) and [`ZA0907`](../csharp/rules/ZA0907-Separate-the-slash-of-a-self-closing-tag.md) to [`ZA0914`](../csharp/rules/ZA0914-Order-the-elements-of-a-documentation-list.md).
  [`stanza_markup_doc_reprint`](../csharp/options/stanza_markup_doc_reprint.md) decides whether the member bodies are rewritten,
  and whether each clean-up applies only where its rule is enabled or as at the `stanza` level.
- At the `stanza` level a clean-up applies unless its own line sets it to `none` or `default`.
- While a reprint is on, no gap, padding, slash or empty-element edit lands inside any `<member>`, even if the reprint leaves its body as written.

## What it never touches

Outside a reprinted `<member>` body, attributes, quoting, entities, namespaces,
the text after a comment marker and the byte order mark survive byte for byte,
because the tool never re-serializes the document.
A new blank line takes the line ending of the line below it, so a file keeps its own convention.

A [reprint](../csharp/options/stanza_markup_doc_reprint.md) rewrites only what sits between the tags of a `<member>`,
the documentation clean-ups included.
It fills the text as [`ZA0901`](../csharp/rules/ZA0901-Lay-out-a-documentation-comment.md) does,
so it changes more than the line breaks:

- A word made of marks alone keeps its space and stays on the line of its neighbor, so `a ? b : c` and `( see above )` in prose are unchanged;
  [`ZA0901`](../csharp/rules/ZA0901-Lay-out-a-documentation-comment.md) says which marks bind to which word.
- A `<c>` element keeps its marks apart, but the spaces between its words collapse to one.
- A backtick code span keeps its marks and its spaces, so an expression whose spacing matters belongs in one.
- A tag that spans lines is written on one line,
  and each line break inside a quoted attribute value becomes one space, as an XML reader reads it, so the value stays the same.

## What it leaves alone

- **Mixed content and preserved space.** The blank line rules skip a container with text of its own;
  `xml:space="preserve"` disables them, and the slash pair, for a subtree until `xml:space="default"`.
  The tool follows the XML reader even when the value has leading or trailing spaces.
- **Preformatted XHTML.** In the XHTML namespace (`http://www.w3.org/1999/xhtml`), a `<pre>` element preserves whitespace throughout its contents.
  Even under `xml:space="default"`, the tool and the C# analyzer leave blank lines, comment markers and slash spacing alone.
- **Links.** A file that is a symlink is skipped with the warning "is a link and was left alone",
  because a write would replace the link.
  Only a link to a file that a profile claims and `.editorconfig` enables is reported, named or found by a scan.
- **Cloud placeholders.** A file that a sync client such as OneDrive keeps online only is not a link, so it is read like any other file.
- **Skipped directories.** A scan does not enter a linked directory, and it does not report one.
  It also skips the [directories the command reference lists](Markup-command-reference.md#paths-and-globs).
  A linked directory named on the command line is scanned.
- **Large documents.** A document over 64 Mi characters of decoded text, or with more than 1 Mi elements, is refused rather than read.
- **Files without a length.** A file that states a length of 0, as an empty file, a pipe or a device does, is read as empty without being opened,
  because opening a pipe blocks until a writer does. An `.editorconfig` that states no length is skipped the same way.
- **Layout.** Outside a [reprinted](../csharp/options/stanza_markup_doc_reprint.md) `<member>` body,
  the tool never splits a line; two elements that share a line are left to a formatter.
- **Anything that is not whitespace.** A gap is collapsed only when it holds nothing else:
  a comment inside it, a non-breaking space or a Unicode separator leaves it as it is.
  A form feed is not legal XML, so the file is refused.
- **The first child.** Nothing is ever inserted before the first element of a container.
- **Comments and PIs.**
  A comment or processing instruction directly above an element belongs to it,
  so the blank line goes above that comment; one already separated by a blank line stays as a section marker.
  [`ZA2001`](rules/ZA2001-Separate-multi-line-markup-elements.md) and [`ZA2004`](rules/ZA2004-Separate-a-commented-markup-element.md) write it.
- **A document it cannot read.** A file that is not well formed is reported, not rewritten;
  an external entity is never resolved, and an internal-DTD entity is expanded only up to 1 Mi characters.

## Bodies a reprint leaves as written

A [reprint](../csharp/options/stanza_markup_doc_reprint.md) leaves a member body as written when one of these holds:

- The body holds `&`, a CDATA section, a comment or a processing instruction.
- Its own text, outside every child, is [Markdown whose lines carry meaning](../csharp/Limitations.md), such as a list.
- The member or an element inside it preserves whitespace through `xml:space="preserve"` or an [XHTML `<pre>`](#what-it-leaves-alone).
- Under the `xaml` [profile](#profiles), the member sits inside a property element or contains one.
- A nonblank line of a [child copied as written](#bodies-a-reprint-leaves-as-written) stands left of the body's indentation.
- The start tag does not end its line, or the end tag does not stand on a line of its own.
- An element sits 32 levels or more below the member.
- A blank line sits inside a nested element other than a `<para>` or a child copied as written.
- Flattening a nested `<para>` would drop an attribute or a namespace prefix.
- A split would take text out of the scope of an `xml:` attribute or a default namespace,
  or move an element outside a paragraph that declares a namespace prefix.
- The document type can supply attributes through an attribute list or a parameter entity.
- An inline element that is a direct child of the member holds a list or more than one paragraph,
  or a `<para>` holds a list.
- A `<list>` holds text outside its items, an empty item, a `<para>` inside an item, or a blank line inside an item.
- An element has no columns left for its text.
- The body is empty.
- The file breaks its lines with a bare carriage return and no line feed.

The reprint copies a direct child that holds `<code>`, `<include>`, `<inheritdoc>`
or [Markdown whose lines carry meaning](../csharp/Limitations.md) as written,
including whitespace on blank lines and the line endings inside the child.
It lays out the children beside it.
The keyword clean-up skips such a child as well.

When the reprint leaves a member as written, it still checks nested members outside those copied children.
It never enters a copied child to reprint a member inside it.

## Writing back

Before writing a file with a reprinted member, the tool parses the proposed XML under the same limits as the original.
If the parse fails, the tool reports an error and leaves the whole file alone.

A write goes through a sibling temp file that replaces the original,
so an interrupted run cannot leave half a document behind.
That needs write access to the *directory*, not only to the file.
On Windows the replace keeps the original's access list and alternate streams.

Before replacing a file, the tool checks its length, last write time and bytes against what it read.
It [reports a failure](#failures-and-warnings) if they differ or the file is read-only.
Another program can still save between the final check and the replacement, and that save can be lost.

A hard kill between the write and the replace leaves the temp file beside the original, with the extension `.stanza-tmp`.
No profile claims that extension, so a scan passes it by unless a profile key, or a glob given with `--profile`, claims it.

A replace that fails after the original is gone moves the temp file into its place, so the new text is never lost.
If that move fails too, the error names the temp file, which keeps the new text.

The replace creates a new file, so another hard link to the original keeps the old text.
On Unix the new file keeps the original's mode but not its owner: it belongs to the user who ran the tool.

## Failures and warnings

The [command reference](Markup-command-reference.md#exit-codes) lists the exit codes; this section lists the problems that fail a run.
A warning leaves the run passing, and `--strict` makes each warning below an error, which fails it.

- A file the run cannot read or parse is a warning.
  Under `--format msbuild` it is reported as [`ZA2901`](tool/ZA2901-Report-a-file-that-could-not-be-read-or-parsed.md).
- A file that `format` has changes for but will not write back in the encoding it declares is a warning, and is left as it was;
  [Markup encoding](Markup-encoding.md) says which declarations those are.
- A directory scan that collects no file, or a glob whose matches are all excluded, disabled or claimed by no profile, is a warning.
- A file that is a symlink is skipped with a warning; a directory that is a symlink or a junction is skipped without one.
- A directory the scan cannot list is a warning, and one scan reports all of them as a single line:
  it names the first and counts the rest, so a glob rooted at a drive stays readable.
- An `.editorconfig` that cannot be read, or that sets a `stanza_markup_*` or documentation key to a value the tool cannot read, is a warning.
- A glob or a directory scan skips a file that `.editorconfig` disables silently, unless nothing is left to inspect,
  and then it is a warning.

A file given by name that `--exclude` covers, that `.editorconfig` disables, or that no profile claims, is skipped with a `note:` line,
even when it is a link. `--strict` never makes a note an error, so a hook that passes the list of changed files keeps passing.

These problems fail the run in every mode:

- A path that does not exist, and a command-line glob that matches no file or that the dialect refuses.
  An `--exclude` the dialect refuses fails the run too, before any file is read or written,
  as the [command reference](Markup-command-reference.md#paths-and-globs) says.
  [Markup globs](Markup-globs.md) lists what the dialect refuses.
- A defect of the tool, a layout it would write broken, is an error in every mode, and the file is left as it was.
- A file whose write fails with an I/O error fails the run in every mode.
  The error is a plain `error: <path>: could not be written: <reason>` line that carries no code,
  because `--format msbuild` applies only to checks, which never write.

