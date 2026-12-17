# Security policy

Report a vulnerability privately through [GitHub's private vulnerability reporting](https://github.com/Nickelony/Stanza/security/advisories/new),
not in a public issue.
Include a minimal reproduction if you have one.
Identify the affected package version, the commit you built from or the configurator page URL.

## Supported versions

Security fixes go to the latest released version of each package.
See the [product table](README.md#products) for tools and packages that have no release yet.

## What counts

Report a vulnerability privately if untrusted input makes a [Stanza product](README.md#products)
or the [configurator](site/README.md) hang, crash, corrupt a file or run code it should not.
The input could be a source file from someone else or a configuration file you import into the configurator.
Report other crashes as bugs in public issues.

## What a run trusts

- `stanza-format` runs the code a repository configures:
  the imports and targets of its MSBuild projects, the analyzers and source generators they reference,
  and the tools its tool manifest lists.
  The search for that manifest also reads the manifests above the repository, as `dotnet` does.
- Run it only on a repository you trust, as you would build one.
  Code a repository runs this way is no vulnerability of the package.
