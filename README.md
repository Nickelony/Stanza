<p>
  <img src="assets/icons/Stanza.svg" width="64" height="64" alt="C#" />
  <img src="assets/icons/Stanza-Mu.svg" width="64" height="64" alt="Markup" />
  <img src="assets/icons/Stanza-JS.svg" width="64" height="64" alt="JS" />
  <img src="assets/icons/Stanza-Py.svg" width="64" height="64" alt="Python" />
</p>

# Stanza

*Where code becomes poetry.*

Stanza lays out the blank lines of source files, and each product below sets the [stanzas](docs/Terms.md) of one kind of file apart.

## What it does

The fixes add or remove blank lines between neighboring units, as the C# rule [`ZA0004`](https://nickelony.github.io/Stanza/#sel=ZA0004) does here:

```csharp
// Before
var options = BuildOptions();
logger.LogInformation("Bound {Count} options.", options.Count);
logger.LogInformation("Starting the host.");
return options;

// After
var options = BuildOptions();

logger.LogInformation("Bound {Count} options.", options.Count);
logger.LogInformation("Starting the host.");

return options;
```

## Products

The JS and Python packages are not published yet.

| | Product | Install | Docs | Configurator |
| - | ------- | ------- | ---- | ------------ |
| <img src="assets/icons/Stanza.svg" width="24" height="24" alt="" /> | [C# analyzers](dotnet/src/Nickelony.Stanza.Analyzers/README.md), `Nickelony.Stanza.Analyzers` | `dotnet add package Nickelony.Stanza.Analyzers` | [`docs/csharp`](docs/csharp) | [C# page](https://nickelony.github.io/Stanza/) |
| <img src="assets/icons/Stanza.svg" width="24" height="24" alt="" /> | [`stanza-format`](dotnet/src/Nickelony.Stanza.Format/README.md), `Nickelony.Stanza.Format` | `dotnet tool install --global Nickelony.Stanza.Format` | [`docs/csharp`](docs/csharp) | [C# page](https://nickelony.github.io/Stanza/) |
| <img src="assets/icons/Stanza-Mu.svg" width="24" height="24" alt="" /> | [`stanza-markup`](dotnet/src/Nickelony.Stanza.Markup/README.md), `Nickelony.Stanza.Markup` | `dotnet tool install --global Nickelony.Stanza.Markup` | [`docs/markup`](docs/markup) | [Markup page](https://nickelony.github.io/Stanza/markup/) |
| <img src="assets/icons/Stanza-JS.svg" width="24" height="24" alt="" /> | [JS Stanza](js/eslint-plugin/README.md), `eslint-plugin-stanza` | [Built from a checkout](js/eslint-plugin/README.md#install) | [`docs/js`](docs/js) | [JS/TS page](https://nickelony.github.io/Stanza/js/) |
| <img src="assets/icons/Stanza-JS.svg" width="24" height="24" alt="" /> | [Stylelint config Stanza](js/stylelint-config/README.md), `stylelint-config-stanza` | [Packed from a checkout](js/stylelint-config/README.md#install) | [`docs/js/stylelint`](docs/js/stylelint) | [JS/TS page](https://nickelony.github.io/Stanza/js/) |
| <img src="assets/icons/Stanza-Py.svg" width="24" height="24" alt="" /> | [Python Stanza](py/README.md), `nickelony-stanza` | `pip install "nickelony-stanza @ git+https://github.com/Nickelony/Stanza.git#subdirectory=py"` | [`docs/python`](docs/python) | [Python page](https://nickelony.github.io/Stanza/py/) |

## See also

- [Documentation index](docs/README.md) lists the guides of each product.
- [CONTRIBUTING.md](CONTRIBUTING.md) has the build, test and formatting steps.
- [Changelog](CHANGELOG.md) records each change a user can see.
- [Security policy](SECURITY.md) says how to report a vulnerability.
- [License](LICENSE) gives the MIT terms that every package ships under.
