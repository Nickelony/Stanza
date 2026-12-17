# stanza_doc_lowercase_words

Controls the words [`ZA0910`](../rules/ZA0910-Capitalize-the-documentation-text.md) leaves in lowercase when one opens a documentation text.
Default: `none`.
Read by [`ZA0910`](../rules/ZA0910-Capitalize-the-documentation-text.md) and the stanza-markup [reprint](../../Terms.md).

| Value                                     | Effect                                                        |
| ----------------------------------------- | ------------------------------------------------------------- |
| a comma separated list of words           | a text that opens on a listed word keeps its lowercase letter |
| `none`, empty, absent, or only separators | nothing: the rule capitalizes every lowercase first letter    |

The same text settles two ways:

```csharp
// Before
/// <summary>npm restores the packages of the site.</summary>

// After - at the default
/// <summary>Npm restores the packages of the site.</summary>

// Unchanged - with npm listed
/// <summary>npm restores the packages of the site.</summary>
```

- The whole value `none` in any case lists no word. Write `none,` to list the lowercase word itself.
- A word matches as written, so the entry `npm` leaves `npm` alone, and `Npm` or `NPM` needs no entry because the rule never judges a capital.
- The first word of the text is read up to its first character that is no letter, digit or underscore, so `npm,`, `npm:` and `npm's` match `npm`.
  `npm-based` is another word that the entry does not name, as `null-terminated` is for [`stanza_doc_langwords`](stanza_doc_langwords.md).
- An entry holds letters, digits and underscores only, and opens on a lowercase letter, because the rule never judges any other start.
  The rule skips an entry that breaks this, and stanza-markup reports the first one as a warning.
- The words of [`stanza_doc_langwords`](stanza_doc_langwords.md) stay left alone too, so listing a keyword that key names is never needed.
  A keyword it leaves out, such as `null` under `true, false`, is capitalized unless this key lists it.
- The key has no built-in word list, so add the brands that read wrong in capitals to the `.editorconfig` of the files.
