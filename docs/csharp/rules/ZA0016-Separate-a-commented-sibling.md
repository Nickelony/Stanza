# ZA0016 - Separate a commented sibling

**Suggestion, off by default.**
Adds a blank line above the plain comment that leads a single-line unit, so the comment stays with the unit it describes.

```csharp
// Before
Prepare();
// Run the step.
Run();

// After
Prepare();

// Run the step.
Run();
```

A commented-out line counts as a comment, because the rule does not guess whether a comment holds code:

```csharp
// Before
var options = new Options
{
	Name = "a",
	// Count = 2,
	Size = 3,
};

// After
var options = new Options
{
	Name = "a",

	// Count = 2,
	Size = 3,
};
```

The example holds with [`ZA0133`](ZA0133-Keep-single-line-initializer-members-together.md) on,
because that rule leaves this one the blank line above `// Count = 2,`.
With [`stanza_commented_sibling_scope`](../options/stanza_commented_sibling_scope.md) set to `blocks`,
this rule leaves the list alone and `ZA0133` keeps it tight.

C# documents only declarations, so a `///` in a list is a plain comment, and this rule parts it as it parts a `//`:

```csharp
// Before
int[] numbers =
[
	1,
	/// <summary>Skip two.</summary>
	2,
];

// After
int[] numbers =
[
	1,

	/// <summary>Skip two.</summary>
	2,
];
```

The comment starts a new group, so the grouping rules end the run of declarations there, as [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap) say, and `int b` stays with `Build(1)`:

```csharp
// Before
int a = 1;
// Build once.
int b = 2;
Build(1);

// After
int a = 1;

// Build once.
int b = 2;
Build(1);
```

- The rule judges the statements of a block or switch section, the members of a type, enum, namespace or file, and the import directives.
- It also judges the elements of a delimited list, unless `stanza_commented_sibling_scope` is `blocks`:
  arguments, parameters, tuple elements, collection elements, initializer members, switch sections and arms, accessors and declarators.
- A plain comment counts, `//` or `/* */`.
  It has to stand on the line directly above the unit, with no blank line between them.
- A `///` or `/** */` comment above a declaration C# documents is [`ZA0015`](ZA0015-Separate-a-documented-sibling.md)'s, which sits at a lower level,
  and so is a run of comments that holds one.
  Anywhere else, such as in a list or above an import directive, it is a plain comment and this rule's.
- The blank line goes above the first line of a run of comment lines, never between the comment and the unit and never below the unit.
- The rule judges only a [gap](../../Terms.md) where both units span one line,
  so a gap beside a multi-line unit stays with [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) and the multi-line pairs.
- The rule stays quiet for the first unit of a container, for a gap that already holds a blank line or a directive,
  and for a comment that trails the previous unit's line.
  A comment on its own line below that trailing comment still fires.
- The grouping and import rules leave a gap that this rule reports to it, so the blank line is reported once;
  [the gap rules](../Which-rule-owns-which-gap.md#gaps-and-owners) list them.
  Where the rule is off, they judge the gap by their own terms.
- In a delimited list, the single-line tight rule leaves this rule the blank line above a comment.
  [`stanza_commented_sibling_scope`](../options/stanza_commented_sibling_scope.md)
  says how the scope and a pragma change that.
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
