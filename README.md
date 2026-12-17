<p>
  <img src="assets/icons/Stanza.svg" width="64" height="64" alt="C#" />
  <img src="assets/icons/Stanza-Mu.svg" width="64" height="64" alt="Markup" />
  <img src="assets/icons/Stanza-JS.svg" width="64" height="64" alt="JS" />
  <img src="assets/icons/Stanza-Py.svg" width="64" height="64" alt="Python" />
  <img src="assets/icons/Stanza-Rs.svg" width="64" height="64" alt="Rust" />
  <img src="assets/icons/Stanza-Lua.svg" width="64" height="64" alt="Lua" />
</p>

# Stanza

*Where code becomes poetry.*

Stanza lays out the blank lines of source files, and each product below sets the [stanzas](docs/Terms.md) of one kind of file apart.

## What it does

At the [Stanza level](docs/csharp/Presets.md#which-level), [`ZA0004`](https://nickelony.github.io/Stanza/#sel=ZA0004) sets repeated C# calls apart.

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

For .NET, replace the example `1.0.0-rc.1` with the full version published on NuGet, including any prerelease suffix.
Once a stable release is available, omit `--version 1.0.0-rc.1` to get the latest stable release.

The JS and Python packages and the [Rust and Lua tools](rust/) have no release yet.

| | Product | Install | Docs | Configurator |
| - | ------- | ------- | ---- | ------------ |
| <img src="assets/icons/Stanza.svg" width="24" height="24" alt="" /> | [C# analyzers](dotnet/src/Nickelony.Stanza.Analyzers/README.md), `Nickelony.Stanza.Analyzers` | `dotnet add package Nickelony.Stanza.Analyzers --version 1.0.0-rc.1` | [`docs/csharp`](docs/csharp) | [C# page](https://nickelony.github.io/Stanza/) |
| <img src="assets/icons/Stanza.svg" width="24" height="24" alt="" /> | [`stanza-format`](dotnet/src/Nickelony.Stanza.Format/README.md), `Nickelony.Stanza.Format` | `dotnet tool install --global Nickelony.Stanza.Format --version 1.0.0-rc.1` | [`docs/csharp`](docs/csharp) | [C# page](https://nickelony.github.io/Stanza/) |
| <img src="assets/icons/Stanza-Mu.svg" width="24" height="24" alt="" /> | [`stanza-markup`](dotnet/src/Nickelony.Stanza.Markup/README.md), `Nickelony.Stanza.Markup` | `dotnet tool install --global Nickelony.Stanza.Markup --version 1.0.0-rc.1` | [`docs/markup`](docs/markup) | [Markup page](https://nickelony.github.io/Stanza/markup/) |
| <img src="assets/icons/Stanza-JS.svg" width="24" height="24" alt="" /> | [JS Stanza](js/eslint-plugin/README.md), `eslint-plugin-stanza` | [Built from a checkout](js/eslint-plugin/README.md#install) | [`docs/js`](docs/js) | [JS/TS page](https://nickelony.github.io/Stanza/js/) |
| <img src="assets/icons/Stanza-JS.svg" width="24" height="24" alt="" /> | [Stylelint config Stanza](js/stylelint-config/README.md), `stylelint-config-stanza` | [Packed from a checkout](js/stylelint-config/README.md#install) | [`docs/js/stylelint`](docs/js/stylelint) | [JS/TS page](https://nickelony.github.io/Stanza/js/) |
| <img src="assets/icons/Stanza-Py.svg" width="24" height="24" alt="" /> | [Python Stanza](py/README.md), `nickelony-stanza` | `pip install "nickelony-stanza @ git+https://github.com/Nickelony/Stanza.git#subdirectory=py"` | [`docs/python`](docs/python) | [Python page](https://nickelony.github.io/Stanza/py/) |
| <img src="assets/icons/Stanza-Rs.svg" width="24" height="24" alt="" /> | Stanza for Rust, `stanza-rs` | [Build from a checkout](docs/rust/Editor-and-CI.md) | [`docs/rust`](docs/rust/Configuration.md) | [Rust page](https://nickelony.github.io/Stanza/rust/) |
| <img src="assets/icons/Stanza-Lua.svg" width="24" height="24" alt="" /> | Stanza for Lua, `stanza-lua` | [Build from a checkout](docs/lua/Editor-and-CI.md) | [`docs/lua`](docs/lua/Configuration.md) | [Lua page](https://nickelony.github.io/Stanza/lua/) |

## See also

- [Documentation index](docs/README.md) lists the guides of each product.
- [CONTRIBUTING.md](CONTRIBUTING.md) has the build, test and formatting steps.
- [Changelog](CHANGELOG.md) records user-visible changes to the C# packages.
  [JS](js/CHANGELOG.md), [Python](py/CHANGELOG.md), [Rust](rust/crates/stanza-rust/CHANGELOG.md) and [Lua](rust/crates/stanza-lua/CHANGELOG.md) have their own.
- [Security policy](SECURITY.md) says how to report a vulnerability.
- [License](LICENSE) gives the MIT terms that every package ships under.
