# ZA3501 - name-call-arguments

**Level: stanza.**
Writes the name of the bound parameter before the positional arguments of a call that passes at least `named-argument-min-arguments` arguments,
from the first argument that needs a name to the last.

```python
# Before
def draw(width, height, smooth, path): ...


draw(640, 480, True, "image.png")

# After
def draw(width, height, smooth, path): ...


draw(width=640, height=480, smooth=True, path="image.png")
```

```python
# Before
def draw(width, height, smooth, path): ...


def frame(width, height):
    draw(width, height, True, "frame.png")

# After
def draw(width, height, smooth, path): ...


def frame(width, height):
    draw(width, height, smooth=True, path="frame.png")
```

- The count covers every argument the call writes, a named one included, and `0` turns the rule off.
- Python allows no positional argument after a named one, so the rule names every argument after the first one it names.
- Under `named-argument-match = "allow"`, the leading arguments that are an identifier of their parameter's name stay unnamed,
  as `width` and `height` do above. Under `"require"` they take the name too.
- An argument that already has a name is left as it is.
- An argument that fills a positional-only parameter, a mangled one such as `__key`,
  or the receiver of a method read from its class, as `Canvas.line(canvas, 0, 1)`, stays positional.
  A call where such an argument comes after one that needs a name is left alone, because no fix can finish it.
- The rule reports once per call, at the `(` of its argument list.
  A `# noqa: ZA3501` on that line, on the line where the call starts or on the first line of its statement silences it.
- [`ZA3502`](ZA3502-name-literal-arguments.md) names the literals of a call this rule leaves alone,
  and never takes a call this rule reports, a silenced one included.
- The fix moves each named argument into a keyword of the same call,
  and the tool refuses to write a file whose syntax tree changed in any other way.

## What it names

The rule names a call only when its callee resolves from source to one definition, read without importing or running any code:

- A function, a class, a dataclass or a named tuple of the file, of the project, of the standard library or of an installed package.
- A method called through `self`, `cls` or `super()`, when no class of the project that inherits it reaches another definition.
- A method or a class read from a class or from an imported module, such as `Canvas.line` or `shapes.draw`.

The rule leaves these calls alone, because it cannot tell which parameter each argument fills:

- A builtin or a function of a compiled module, such as `print` or `math.floor`, because it has no source.
- A call through a value: a local name or parameter that hides the callee, a method of a local variable or an attribute,
  a call result or a name assigned a value such as a lambda.
- A call through a subscript such as `items[0]`. The rule can follow a generic class such as `Box[int]`
  unless a custom `__class_getitem__` could return another callable.
- A name bound more than once, bound inside an `if`, `try`, `with`, loop or `match`, declared `global` elsewhere,
  or bound by no statement the rule reads.
- A name read at module level before its binding statement finishes, including a read in a default argument or a class body.
  A builtin or an earlier star import could supply a different function.
- A name rebound by a `:=`, even one in a default, a decorator, an annotation or a class base.
- A name of a project module that writes `globals()`, as in `globals()["f"] = g` or `globals().update(...)`,
  or hands it to code the rule cannot follow.
  A read is no write: `globals()["f"]`, `globals().get("f")`, `"f" in globals()`, a loop over it,
  or passing it to `__import__`, `dir`, `sorted`, `list`, `dict`, `set`, `len` or `iter`.
- A name a star import can replace. A project module that writes its namespace can export a name it never declares.
  So can a module that defines or imports `__getattr__` and builds an `__all__` the rule cannot read.
- A name of a project module that runs `exec` in its own namespace,
  or a module-level `eval` of a text that is not a constant or holds `:=`.
- A name of a project module that reaches `exec`, `eval`, `locals`, `vars` or `globals` by an alias,
  by `getattr` on `builtins` or `__builtins__`, or by a `builtins` that an `import` binds.
  The standard library and installed packages are not checked, because `typing` and `dataclasses` write their own namespaces.
- A callee wrapped by a decorator the rule does not see through, such as `functools.lru_cache` or a decorator of the project,
  because the wrapper may take other arguments.
- A module that is missing, compiled, sourceless, unparsable or shadowed, or that a `.pyi` stub stands beside.
- Competing modules in detected roots or beside the script. A script and a module launch can search different directories first.
  Set `source-roots` in search order when the launch environment is known.
- A class whose constructor or metaclass the rule does not model,
  such as a dataclass or a named tuple whose body touches `__annotations__`,
  or reads `exec`, `eval`, `vars`, `locals` or `__builtins__` by a name, an attribute or `getattr`.
- A call that constructs an exception, because `BaseException` records its positional arguments before `__init__` runs.
- A dataclass constructor when a helper, an alias or an inherited default could hide a field with a different position in `__init__`.
  The rule reads `field(init=False)` and `field(kw_only=True)` directly on a dataclass.
- A dataclass constructor when a conditional annotation or an unresolved type alias could stand for `ClassVar` or `KW_ONLY`.
- A dataclass constructor when Unicode NFKC normalization changes a trimmed string annotation without `from __future__ import annotations`.
  With that import, a quoted marker such as `'ClassVar[int]'` describes a field.
- A dataclass constructor when a string annotation hides a marker behind parentheses,
  at the start of a union or behind a module that re-exports it.
- A method that a subclass in the project overrides or a dataclass field can hide on the instance.
  A slot can hide a method even from `super()`.
- A call through a receiver that a nested function reassigns with `nonlocal`, or through `super(C, self)` when a local name hides `C`.
- A callee that a project module replaces with a test double, as in `lib.f = other`, `setattr(lib, "f", fake)`,
  `monkeypatch.setattr(lib, "f", fake)`, `monkeypatch.setattr("lib.f", fake)`, `mock.patch("lib.f")` or `mock.patch.object(C, "m")`,
  because the double may take other names.
  The rule follows aliases along `from` imports and direct assignments such as `alias = lib` before `alias.f = fake`.
- A callee a module can replace through a star import.
  After `from bridge import *` and `alias = lib`, a write to `alias.f` counts if the import may supply `lib`.
  If the rule cannot read the exports, it assumes the import may supply that name.
- A method reached through a replaced class, as in `models.Group.draw(7, False)` inside `with patch("models.Group"):`.
  A mock can tell a positional argument from a keyword argument.
- A constructor when a project module replaces `__init__`, `__new__` or `__class_getitem__` on the class or a base,
  as in `Entry.__init__ = replacement`, `patch("models.Entry.__init__")` or `patch.object(Entry, "__init__")`.
  The rule recognizes `patch.multiple`, a literal `target=` and aliases such as `p = patch`.
- A callee whose `__code__` a project module assigns or deletes, as in `f.__code__ = g.__code__`,
  or copies with `functools.update_wrapper(f, g, assigned=("__code__",))`.
  The rule matches the last name of the callee, as for a double,
  when the write is to a `def` or `class` the module binds or to a method of such a class.
- Every call in the project, when a module writes a `__code__` it cannot tie to such a `def` or `class`:
  a subscript, a parameter, a loop variable, an alias or a computed `assigned`.
- Every call in the project, when the write is to a `def` that a decorator other than `staticmethod` or `classmethod` wraps,
  or to a name that another statement rebinds, as `K.f = target` does.
- Every call in the project, when the write is to a method whose name the module sets or deletes on any object, as `cls.f = target` does,
  or when the module calls `setattr` with a computed name.
- Every callee with the same last name as a double. The rule matches the names any project module patches.
  For a patched class hook, it also follows simple assignments and import aliases, so it can skip an unrelated class of the same name.
- A call through a module or class with the same name as a double.
  For example, `patch("x.mail")` keeps calls such as `mail.send(...)` positional even in other files.
- `typing.cast`, `NewType`, `TypeVar`, `ParamSpec`, `TypeVarTuple`, `TypeAliasType`, `NamedTuple` and `TypedDict`, also from `typing_extensions`,
  and `collections.namedtuple`, because a type checker reads their arguments positionally.
- A dunder method other than `__init__`, `__new__`, `__call__`, `__post_init__` and `__init_subclass__`, such as `self.__eq__(a)`,
  because the rule reads its parameters as positional-only, as a type checker does, so its arguments stay positional.
- A call that unpacks `*args` or `**kwargs`, or that passes more positional arguments than the callee takes.
- A call whose first line or any proposed insertion falls inside a `# fmt: off` region.
- A call with a trailing `# fmt: skip` on any line of the call or on the last line of its simple statement.
- A call inside an f-string before Python 3.12, or inside a self-documenting field such as `f"{call(1)=}"` whose text a name would change.
- A call inside a template string (`t"..."`, Python 3.14 and later).
- A call with an argument that is a generator or a `:=` expression without parentheses of its own.
- Any call, when the project holds more than 20,000 files or 64 MB of source,
  or when the scan fails to read a project directory or source file or to decode the file.
  The checks for test doubles and subclasses need every module.

With `from __future__ import annotations`, naming an argument can change the text stored in `__annotations__`.
For example, in `Annotated[int, option(1, True)]`, `ZA3502` can write `option(1, visible=True)`.
Code that compares the strings can see the difference even when the argument values agree.

These stay named: `exec(code, namespace)` with a namespace of its own, a constant `eval("1 + 1")`, a variable named `builtins`,
and a callee whose `__defaults__`, `__kwdefaults__` or `__signature__` a module sets, because only a code object renames a parameter.

The rule does not see a rewrite through a frame (`sys._getframe(...).f_globals` or `f_locals`), through the `__globals__` of a function,
through `object.__setattr__`, through `sys.modules[__name__]`,
as in `sys.modules[__name__].__dict__[...] = ...` or `exec(..., sys.modules[__name__].__dict__)`,
or through an alias of `__import__("builtins")`, as in `b = __import__("builtins"); b.exec(...)`.

The rule recognizes direct assignments such as `p = patch.object` and `p = patch.multiple` in the module that calls `p`.
For `patch.multiple(Entry, **{"__init__": replacement})` it reads the literal keys in the outer dictionary.
A second alias such as `q = p`, a computed alias or a helper passed through another module can hide a patch.
So can a nested or computed mapping such as `**changes`.
The rule also misses `patch.dict` and writes through a module dictionary such as `lib.__dict__["f"] = fake`.

The rule can miss a computed target such as `patch(f"{MOD}.mail")`.
It can also miss `monkeypatch.setattr(svc, "mail", fake)` when a fixture supplies the module `svc`.

The rule assumes `self` is an instance of the defining class or a subclass.
An unrelated class can break that assumption by borrowing a method with `run = Group.run` or calling it as `Group.run(other)`.

The rule can miss a subclass built at run time or a method hidden by a computed `setattr`,
a write through a descriptor, an update to `self.__dict__` or a change to `__annotations__`.
For such code, set `named-argument-methods = "none"`.

The resolver assumes function bodies run after module initialization.
It cannot predict calls during a circular import, changes to `sys.path` or writes through an alias of `__all__`.
It can miss a module that supplies `__all__` through a local `__getattr__` without the literal `"__all__"` in the function.

A project that relies on such behavior should disable `ZA3501` and `ZA3502` for that code.

The first call this rule resolves makes a run read the whole project up front, so a run at `stanza` pays that cost before it names a call.

For standard input, [`--stdin-filename`](../Configuration.md#command-line) gives the path for project detection.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `named-argument-min-arguments` | `4` | The fewest arguments a call writes before the rule names them, from 0, which turns the rule off, to 1000. |
| `named-argument-match` | `"allow"` | `"allow"` keeps a leading identifier of its parameter's name unnamed, and `"require"` names it too. |
| `named-argument-sources` | `["project", "stdlib", "installed"]` | Where a callee may be defined for its call to be named: the project, the standard library or an installed package. |
| `named-argument-methods` | `"all"` | The methods a call through `self`, `cls` or `super()` may name: `"all"`, the `"private"` ones that start with `_` and are no dunder, or `"none"`. |
| `named-argument-ignore` | `[]` | Shell-style globs of callees left alone, matched against the callee as written and its resolved dotted name, such as `"log.*"`. |
| `source-roots` | `[]` | The directories read as the project, relative to the configuration file, each as a whole tree. Empty detects them from each file. A filesystem root, a drive root or the home directory is a configuration error. |

`named-argument-ignore` takes a call away from both call rules before either judges it, while `# noqa` silences only the rule that owns it.

## C# counterpart

[ZA0501 - Name the arguments of a call](../../csharp/rules/ZA0501-Name-the-arguments-of-a-call.md),
whose options are [`stanza_named_argument_min_arguments`](../../csharp/options/stanza_named_argument_min_arguments.md)
and [`stanza_named_argument_match`](../../csharp/options/stanza_named_argument_match.md).
Python compares names case-sensitively, so it has no counterpart of
[`stanza_named_argument_case`](../../csharp/options/stanza_named_argument_case.md).

## JS counterpart

None.
