"""
The names a module, a class body or a function binds, read from the tree without running it.

A namespace records every binding of a module or a class body in statement order,
and marks a binding that a compound statement, such as `if`, `try`, `with` or a loop, may skip.
A scope table maps each call and each class of a module to the scope it runs in,
so a name a function binds is never taken for the module name it shadows.
"""

from __future__ import annotations

import ast

from collections import deque
from collections.abc import Callable, Iterable, Iterator
from dataclasses import dataclass, field
from typing import Literal

from nickelony_stanza.analysis.dynamic import WATCHED_KINDS, WATCHED_NAMES, NamespaceWatch, SignatureWatch

BindingKind = Literal["def", "class", "import", "import_from", "star", "value", "other"]
ScopeKind = Literal["module", "class", "function", "lambda", "comprehension"]

_TryStar: type[ast.AST] = getattr(ast, "TryStar", ast.Try)

_Comprehension = (ast.ListComp, ast.SetComp, ast.GeneratorExp, ast.DictComp)
_FunctionDef = ast.FunctionDef | ast.AsyncFunctionDef
_BODY_HOLDERS = frozenset({ast.FunctionDef, ast.AsyncFunctionDef, ast.Lambda})


@dataclass(frozen=True, eq=False)
class NameBinding:
    """
    One statement that binds a name: a definition, an import, an assignment or a star import.

    `module` and `level` hold an import target as written, so a relative import resolves against the importing module.
    """

    kind: BindingKind
    node: ast.AST
    conditional: bool
    order: int
    module: str | None = None
    level: int = 0
    attribute: str | None = None
    value: ast.expr | None = None

    def unfinished_at(self, read: ast.expr | ast.stmt) -> bool:
        """A definition or import cannot supply a name until its statement finishes."""
        return isinstance(self.node, ast.stmt) and (self.node.end_lineno or 0, self.node.end_col_offset or 0) > (
            read.lineno,
            read.col_offset,
        )


@dataclass
class Namespace:
    """The bindings of a module or a class body, each name with its statements in source order."""

    bindings: dict[str, list[NameBinding]] = field(default_factory=dict)
    stars: list[NameBinding] = field(default_factory=list)
    declared_global: frozenset[str] = frozenset()
    all_names: tuple[str, ...] | None = None
    all_is_literal: bool = False
    dynamic_all: bool = False
    postponed_annotations: bool = False

    def add(self, name: str, binding: NameBinding) -> None:
        """Records a binding of a name."""
        self.bindings.setdefault(name, []).append(binding)


def mangle(name: str, class_name: str | None) -> str:
    """Writes the name the compiler stores for `__name` inside a class, or the name unchanged."""
    if class_name is None or not name.startswith("__") or name.endswith("__"):
        return name

    stripped = class_name.lstrip("_")
    return f"_{stripped}{name}" if stripped else name


def target_names(target: ast.expr) -> Iterator[str]:
    """Lists the names an assignment target binds, through tuples, lists and starred targets."""
    if isinstance(target, ast.Name):
        yield target.id
    elif isinstance(target, ast.Tuple | ast.List):
        for element in target.elts:
            yield from target_names(element)
    elif isinstance(target, ast.Starred):
        yield from target_names(target.value)


def collect_namespace(body: list[ast.stmt], *, is_module: bool) -> Namespace:
    """Collects the bindings of a module or a class body, marking those a compound statement may skip."""
    namespace = Namespace()
    _NamespaceCollector(namespace).collect(body, conditional=False)

    if is_module:
        nodes = [node for statement in body for node in ast.walk(statement)]

        namespace.declared_global = frozenset(
            name for node in nodes if isinstance(node, ast.Global) for name in node.names
        )

        _read_all(namespace, mutated=any(_mutates_all(node) for node in nodes))

    return namespace


def _mutates_all(node: ast.AST) -> bool:
    if isinstance(node, ast.Subscript) and isinstance(node.ctx, ast.Store | ast.Del):
        return isinstance(node.value, ast.Name) and node.value.id == "__all__"

    return (
        isinstance(node, ast.Call)
        and isinstance(node.func, ast.Attribute)
        and isinstance(node.func.value, ast.Name)
        and node.func.value.id == "__all__"
    )


def _read_all(namespace: Namespace, *, mutated: bool) -> None:
    bindings = namespace.bindings.get("__all__", [])

    if not bindings:
        # An imported hook can supply __all__ even when this module never spells it.
        namespace.dynamic_all = any(
            binding.kind != "def"
            or any(isinstance(node, ast.Constant) and node.value == "__all__" for node in ast.walk(binding.node))
            for binding in namespace.bindings.get("__getattr__", ())
        )

        return

    binding = bindings[0]

    if mutated:
        return

    if len(bindings) == 1 and binding.kind == "value" and not binding.conditional and binding.value is not None:
        value = binding.value

        if isinstance(value, ast.List | ast.Tuple) and all(
            isinstance(element, ast.Constant) and isinstance(element.value, str) for element in value.elts
        ):
            namespace.all_names = tuple(
                str(element.value) for element in value.elts if isinstance(element, ast.Constant)
            )

            namespace.all_is_literal = True

            return

    namespace.all_names = None
    namespace.all_is_literal = False


class _NamespaceCollector:
    def __init__(self, namespace: Namespace) -> None:
        self.namespace = namespace
        self.order = 0

    def collect(self, body: list[ast.stmt], *, conditional: bool) -> None:
        for statement in body:
            self.order += 1
            self._collect_statement(statement, conditional)

            self._collect_walrus(statement)

    def _add(
        self,
        name: str,
        kind: BindingKind,
        node: ast.AST,
        conditional: bool,
        *,
        module: str | None = None,
        level: int = 0,
        attribute: str | None = None,
        value: ast.expr | None = None,
    ) -> None:
        binding = NameBinding(kind, node, conditional, self.order, module, level, attribute, value)
        self.namespace.add(name, binding)

    def _collect_statement(self, statement: ast.stmt, conditional: bool) -> None:
        if isinstance(statement, _FunctionDef):
            self._add(statement.name, "def", statement, conditional)
        elif isinstance(statement, ast.ClassDef):
            self._add(statement.name, "class", statement, conditional)
        elif isinstance(statement, ast.Import):
            self._collect_import(statement, conditional)
        elif isinstance(statement, ast.ImportFrom):
            self._collect_import_from(statement, conditional)
        elif isinstance(statement, ast.Assign | ast.AnnAssign | ast.AugAssign):
            self._collect_assignment(statement, conditional)
        elif isinstance(statement, ast.For | ast.AsyncFor | ast.While | ast.If):
            if isinstance(statement, ast.For | ast.AsyncFor):
                self._add_targets(statement.target, statement, True)

            self.collect(statement.body + statement.orelse, conditional=True)
        elif isinstance(statement, ast.With | ast.AsyncWith):
            for item in statement.items:
                if item.optional_vars is not None:
                    self._add_targets(item.optional_vars, statement, True)

            self.collect(statement.body, conditional=True)
        elif isinstance(statement, ast.Try | _TryStar):
            self._collect_try(statement)
        elif isinstance(statement, ast.Match):
            for case in statement.cases:
                for node in ast.walk(case.pattern):
                    self._collect_capture(node, statement)

                self.collect(case.body, conditional=True)
        elif isinstance(statement, ast.Delete):
            for target in statement.targets:
                self._add_targets(target, statement, True)
        elif type(statement).__name__ == "TypeAlias":
            name = getattr(statement, "name", None)

            if isinstance(name, ast.Name):
                self._add(name.id, "other", statement, conditional)

    def _collect_try(self, statement: ast.stmt) -> None:
        body: list[ast.stmt] = getattr(statement, "body", [])
        orelse: list[ast.stmt] = getattr(statement, "orelse", [])
        finalbody: list[ast.stmt] = getattr(statement, "finalbody", [])

        handlers: list[ast.ExceptHandler] = getattr(statement, "handlers", [])

        self.collect(body + orelse + finalbody, conditional=True)

        for handler in handlers:
            if handler.name:
                self._add(handler.name, "other", handler, True)

            self.collect(handler.body, conditional=True)

    def _collect_capture(self, node: ast.AST, statement: ast.stmt) -> None:
        if isinstance(node, ast.MatchAs | ast.MatchStar) and node.name:
            self._add(node.name, "other", statement, True)
        elif isinstance(node, ast.MatchMapping) and node.rest:
            self._add(node.rest, "other", statement, True)

    def _collect_import(self, statement: ast.Import, conditional: bool) -> None:
        for alias in statement.names:
            if alias.asname:
                self._add(alias.asname, "import", statement, conditional, module=alias.name)
            else:
                top = alias.name.split(".")[0]
                self._add(top, "import", statement, conditional, module=top)

    def _collect_import_from(self, statement: ast.ImportFrom, conditional: bool) -> None:
        for alias in statement.names:
            if statement.module == "__future__" and alias.name == "annotations":
                self.namespace.postponed_annotations = True

            if alias.name == "*":
                binding = NameBinding("star", statement, conditional, self.order, statement.module, statement.level)
                self.namespace.stars.append(binding)

                continue

            self._add(
                alias.asname or alias.name,
                "import_from",
                statement,
                conditional,
                module=statement.module,
                level=statement.level,
                attribute=alias.name,
            )

    def _collect_assignment(self, statement: ast.Assign | ast.AnnAssign | ast.AugAssign, conditional: bool) -> None:
        if isinstance(statement, ast.AnnAssign) and statement.value is None:
            return

        targets = statement.targets if isinstance(statement, ast.Assign) else [statement.target]

        for target in targets:
            if isinstance(target, ast.Name) and not isinstance(statement, ast.AugAssign):
                self._add(target.id, "value", statement, conditional, value=statement.value)
            else:
                self._add_targets(target, statement, conditional)

    def _add_targets(self, target: ast.expr, statement: ast.AST, conditional: bool) -> None:
        for name in target_names(target):
            self._add(name, "other", statement, conditional)

    def _collect_walrus(self, statement: ast.stmt) -> None:
        """Records the names a `:=` binds in this scope: those of the statement, and those of a header that runs now."""
        stack: list[ast.AST] = [statement]

        while stack:
            node = stack.pop()

            if isinstance(node, ast.NamedExpr) and isinstance(node.target, ast.Name):
                self._add(node.target.id, "other", node, True)

            if isinstance(node, _FunctionDef | ast.ClassDef | ast.Lambda):
                stack.extend(evaluated_at_definition(node))
            else:
                stack.extend(ast.iter_child_nodes(node))


def evaluated_at_definition(node: ast.FunctionDef | ast.AsyncFunctionDef | ast.ClassDef | ast.Lambda) -> list[ast.AST]:
    """
    Lists the parts of a definition that run where it stands, not the body that runs when it is called or built.

    That is its decorators, the defaults and annotations of its parameters and its result,
    and for a class its bases and keywords. An annotation counts even where the interpreter may defer it,
    because a binding read too eagerly only makes the resolver decline.
    """
    if isinstance(node, ast.ClassDef):
        return [*node.decorator_list, *node.bases, *(keyword.value for keyword in node.keywords)]

    parts: list[ast.AST] = list(_signature_parts(node.args))

    if not isinstance(node, ast.Lambda):
        parts.extend(node.decorator_list)

        if node.returns is not None:
            parts.append(node.returns)

    return parts


@dataclass(eq=False)
class Scope:
    """
    A function, lambda, comprehension or class body, or the module, with the names it binds.

    `class_name` is the class whose name mangles `__name` in the code of this scope, which nested functions inherit.
    """

    kind: ScopeKind
    node: ast.AST
    parent: Scope | None
    class_name: str | None
    parameters: set[str] = field(default_factory=set)
    assigned: set[str] = field(default_factory=set)
    declared_global: set[str] = field(default_factory=set)
    declared_nonlocal: set[str] = field(default_factory=set)

    def binds(self, name: str) -> bool:
        """Tells whether the scope binds a name as its own local, which hides the name from the scopes around it."""
        if name in self.declared_global:
            return False

        return name in self.parameters or name in self.assigned or name in self.declared_nonlocal

    def find_binding_scope(self, name: str) -> Scope | None:
        """Finds the innermost scope that binds a name for code in this scope, or None when it is a module name."""
        current: Scope | None = self
        first = True

        while current is not None and current.kind != "module":
            if name in current.declared_global:
                return None

            if (first or current.kind != "class") and current.binds(name):
                return current

            first = False
            current = current.parent

        return None


@dataclass
class ScopeTable:
    """The scope of each call and each class of a module, keyed by the identity of the node."""

    module: Scope
    class_positions: dict[int, int]
    call_scopes: dict[int, Scope]
    class_scopes: dict[int, Scope]
    own_scopes: dict[int, Scope]

    def scope_of_call(self, call: ast.Call) -> Scope | None:
        """Finds the scope a call runs in, or None for a call of another tree."""
        return self.call_scopes.get(id(call))


def build_scope_table(tree: ast.Module) -> ScopeTable:
    """Reads the scopes of a module in one walk."""
    module = Scope("module", tree, None, None)
    positions = {id(node): index for index, node in enumerate(tree.body) if isinstance(node, ast.ClassDef)}
    table = ScopeTable(module, positions, {}, {}, {})

    stack: list[tuple[ast.AST, Scope]] = [(statement, module) for statement in reversed(tree.body)]

    while stack:
        node, scope = stack.pop()
        stack.extend(reversed(list(_visit(node, scope, table))))

    # A nested write changes the outer receiver even for a call outside the nested function.
    # Resolve it after the walk so a binding later in an enclosing scope still shadows the receiver.
    for inner in table.own_scopes.values():
        for name in inner.declared_nonlocal:
            if name not in inner.assigned:
                continue

            outer = inner.parent

            while outer is not None:
                if outer.kind != "class" and outer.binds(name) and name not in outer.declared_nonlocal:
                    outer.assigned.add(name)
                    break

                outer = outer.parent

    return table


def _new_scope(kind: ScopeKind, node: ast.AST, parent: Scope, table: ScopeTable) -> Scope:
    class_name = node.name if isinstance(node, ast.ClassDef) else parent.class_name
    scope = Scope(kind, node, parent, class_name)

    table.own_scopes[id(node)] = scope
    return scope


def _add_parameters(scope: Scope, arguments: ast.arguments) -> None:
    for argument in (*arguments.posonlyargs, *arguments.args, *arguments.kwonlyargs, arguments.vararg, arguments.kwarg):
        if argument is not None:
            scope.parameters.add(argument.arg)


def _signature_parts(arguments: ast.arguments) -> Iterator[ast.AST]:
    yield from arguments.defaults
    yield from (default for default in arguments.kw_defaults if default is not None)

    for argument in (*arguments.posonlyargs, *arguments.args, *arguments.kwonlyargs, arguments.vararg, arguments.kwarg):
        if argument is not None and argument.annotation is not None:
            yield argument.annotation


# The node types that hold no children and no facts a scan reads: the contexts and the operators.
INERT_KINDS = frozenset(
    kind
    for kind in vars(ast).values()
    if isinstance(kind, type) and issubclass(kind, (ast.expr_context, ast.operator, ast.boolop, ast.unaryop, ast.cmpop))
)

# The nodes the scope table reads nothing from: its walk never stacks them.
_CONTEXT_FREE = INERT_KINDS | {ast.Constant}


def _visit(node: ast.AST, scope: Scope, table: ScopeTable) -> Iterator[tuple[ast.AST, Scope]]:
    if isinstance(node, _FunctionDef):
        scope.assigned.add(node.name)
        yield from ((part, scope) for part in evaluated_at_definition(node))
        inner = _new_scope("function", node, scope, table)
        _add_parameters(inner, node.args)
        yield from ((statement, inner) for statement in node.body)
    elif isinstance(node, ast.Lambda):
        yield from ((part, scope) for part in evaluated_at_definition(node))
        inner = _new_scope("lambda", node, scope, table)
        _add_parameters(inner, node.args)
        yield node.body, inner
    elif isinstance(node, ast.ClassDef):
        scope.assigned.add(node.name)
        table.class_scopes[id(node)] = scope
        yield from ((part, scope) for part in evaluated_at_definition(node))
        inner = _new_scope("class", node, scope, table)
        yield from ((statement, inner) for statement in node.body)
    elif isinstance(node, _Comprehension):
        yield from _visit_comprehension(node, scope, table)
    else:
        _record(node, scope, table)
        yield from ((child, scope) for child in ast.iter_child_nodes(node) if type(child) not in _CONTEXT_FREE)


def _visit_comprehension(node: ast.AST, scope: Scope, table: ScopeTable) -> Iterator[tuple[ast.AST, Scope]]:
    generators: list[ast.comprehension] = getattr(node, "generators", [])
    inner = _new_scope("comprehension", node, scope, table)

    for index, generator in enumerate(generators):
        yield generator.iter, scope if index == 0 else inner
        yield generator.target, inner
        yield from ((condition, inner) for condition in generator.ifs)

    for name in ("elt", "key", "value"):
        part = getattr(node, name, None)

        if isinstance(part, ast.AST):
            yield part, inner


def _record(node: ast.AST, scope: Scope, table: ScopeTable) -> None:
    if isinstance(node, ast.Call):
        table.call_scopes[id(node)] = scope
    elif isinstance(node, ast.Name) and isinstance(node.ctx, ast.Store | ast.Del):
        scope.assigned.add(node.id)
    elif isinstance(node, ast.NamedExpr) and isinstance(node.target, ast.Name):
        _walrus_scope(scope).assigned.add(node.target.id)
    elif isinstance(node, ast.Global):
        scope.declared_global.update(node.names)
    elif isinstance(node, ast.Nonlocal):
        scope.declared_nonlocal.update(node.names)
    elif isinstance(node, ast.Import | ast.ImportFrom):
        scope.assigned.update((alias.asname or alias.name).split(".")[0] for alias in node.names if alias.name != "*")
    elif isinstance(node, ast.ExceptHandler | ast.MatchAs | ast.MatchStar) and node.name:
        scope.assigned.add(node.name)
    elif isinstance(node, ast.MatchMapping) and node.rest:
        scope.assigned.add(node.rest)


def _walrus_scope(scope: Scope) -> Scope:
    current = scope

    while current.kind == "comprehension" and current.parent is not None:
        current = current.parent

    return current


@dataclass(frozen=True)
class ClassSite:
    """A `class` statement of a module, with its qualified name and whether it runs in the scope of the module."""

    node: ast.ClassDef
    qualname: str
    at_module_level: bool


@dataclass(frozen=True)
class ModuleScan:
    """
    What one walk of a module finds: the attributes it stores or patches, its `class` statements,
    and whether it may rewrite its own namespace.
    """

    stored_attributes: frozenset[str]
    patched_attributes: frozenset[str]
    patched_classes: frozenset[str]
    aliases: tuple[tuple[str, str], ...]
    star_writes: tuple[tuple[str, str], ...]
    star_aliases: tuple[tuple[str, str], ...]
    classes: tuple[ClassSite, ...]
    rewrites_namespace: bool
    replaced_signatures: frozenset[str]
    by_node: dict[int, ClassSite] = field(repr=False, compare=False)

    def star_patches(self, exported: Callable[[str], bool]) -> frozenset[str]:
        """Only the resolver knows which names a star import can supply in the caller's search path."""
        roots = {root for root, _ in self.star_writes}
        _add_aliases(roots, ((target, alias) for alias, target in self.star_aliases))
        imported = {root for root in roots if root and exported(root)}
        _add_aliases(imported, self.star_aliases)

        return frozenset(name for root, name in self.star_writes if root in imported)


# The calls that replace an attribute of their first argument by name, read by the last name of their callee,
# such as `setattr`, pytest's `monkeypatch.setattr` and `mock.patch.object`.
_ATTRIBUTE_SETTERS = frozenset({"setattr", "delattr"})
_PATCHERS = frozenset({"patch"})
_MULTIPLE_OPTIONS = frozenset({"target", "spec", "create", "spec_set", "autospec", "new_callable"})
_CLASS_HOOKS = frozenset({"__init__", "__new__", "__class_getitem__"})
_PATCH_METHODS = frozenset({"object", "multiple"})


def scan_module(tree: ast.Module) -> ModuleScan:
    """
    Finds in one walk the attribute names a module assigns or deletes, mangled as the compiler stores them,
    the attribute names it replaces on a module or a class it imports, as a test double does,
    and its `class` statements.

    The replaced names are `lib.name = ...`, `setattr(lib, "name", ...)`, `monkeypatch.setattr(lib, "name", ...)`,
    `patch.object(lib, "name")` and a dotted target such as `patch("pkg.lib.name")`, where an import binds `lib`.
    The classes come in the order `ast.walk` finds them, each with the name the interpreter gives it.
    """
    stored: set[str] = set()
    imported: set[str] = set()

    patchers = set(_PATCHERS)
    methods: list[tuple[str, str, str]] = []

    aliases: list[tuple[str, str]] = []
    assignments: list[tuple[str, str]] = []

    stores: list[ast.Attribute] = []
    calls: list[ast.Call] = []
    sites: list[ClassSite] = []

    watch = NamespaceWatch()
    signatures = SignatureWatch()

    # Each node travels with the class that mangles its attributes, the prefix of qualified names,
    # whether a def or class holds it and whether it stands in the body of a function or lambda.
    queue: deque[tuple[ast.AST, str | None, str, bool, bool]] = deque([(tree, None, "", False, False)])

    while queue:
        node, class_name, prefix, local, in_function = queue.popleft()
        kind = type(node)

        if kind in WATCHED_KINDS or (isinstance(node, ast.Name) and node.id in WATCHED_NAMES):
            watch.visit(node, in_function=in_function)
            signatures.visit(node)

        if isinstance(node, ast.Attribute):
            if isinstance(node.ctx, ast.Store | ast.Del):
                stored.add(mangle(node.attr, class_name))
                stores.append(node)
        elif isinstance(node, ast.Call):
            # An alias can give a patch helper any name, and the walk may encounter the call first.
            if (node.args or node.keywords) and isinstance(node.func, (ast.Name, ast.Attribute)):
                calls.append(node)
        elif isinstance(node, ast.Import | ast.ImportFrom):
            imported.update((alias.asname or alias.name).split(".")[0] for alias in node.names)

            if isinstance(node, ast.ImportFrom):
                for alias in node.names:
                    if alias.asname:
                        aliases.append((alias.asname, alias.name))

                        if alias.name in _PATCHERS:
                            patchers.add(alias.asname)
        elif isinstance(node, ast.Assign | ast.AnnAssign) and isinstance(node.value, ast.Name | ast.Attribute):
            targets = node.targets if isinstance(node, ast.Assign) else [node.target]

            for target in targets:
                if not isinstance(target, ast.Name | ast.Attribute):
                    continue

                name = _read_last_name(target)
                aliases.append((name, _read_last_name(node.value)))

                if isinstance(target, ast.Name):
                    assignments.append((name, _root_name(node.value)))

                if isinstance(node.value, ast.Attribute) and node.value.attr in _PATCH_METHODS:
                    methods.append((name, _read_last_name(node.value.value), node.value.attr))
        elif isinstance(node, ast.ClassDef):
            qualname = prefix + node.name
            sites.append(ClassSite(node, qualname, not local))
            class_name, prefix, local = node.name, f"{qualname}.", True
        elif isinstance(node, _FunctionDef):
            prefix, local = f"{prefix}{node.name}.<locals>.", True

        in_body = in_function or kind in _BODY_HOLDERS

        for name in kind._fields:
            value = getattr(node, name, None)
            inside = in_body if name == "body" else in_function

            if isinstance(value, ast.AST):
                if type(value) not in INERT_KINDS:
                    queue.append((value, class_name, prefix, local, inside))
            elif isinstance(value, list):
                queue.extend(
                    (item, class_name, prefix, local, inside)
                    for item in value
                    if isinstance(item, ast.AST) and type(item) not in INERT_KINDS
                )

    if imported and assignments:
        _add_aliases(imported, assignments)

    patched: set[str] = set()
    star_writes: list[tuple[str, str]] = []

    def record_patch(expression: ast.expr | None, name: str) -> None:
        if expression is None:
            patched.add(name)
            return

        root = _root_name(expression)

        if root in imported:
            patched.add(name)
        elif root and "*" in imported:
            star_writes.append((root, name))

    for store in stores:
        record_patch(store.value, store.attr)

    # A call spells the class name, even when a patch replaces the initializer it inherits.
    owners = {_read_last_name(store.value) for store in stores if store.attr in _CLASS_HOOKS}

    if calls and aliases:
        _add_aliases(patchers, aliases)

    bound = {setter: {setter} for setter in _ATTRIBUTE_SETTERS}

    for patcher in patchers:
        bound.setdefault(patcher, set()).add("patch")

    for helper, receiver, method in methods:
        if receiver in patchers:
            bound.setdefault(helper, set()).add(method)

    for call in calls:
        function = call.func
        name = _read_last_name(function)

        if (
            name in _PATCH_METHODS
            and isinstance(function, ast.Attribute)
            and _read_last_name(function.value) in patchers
        ):
            _record_patches(call, name, record_patch, owners, stored)

        for method in bound.get(name, ()):
            _record_patches(call, method, record_patch, owners, stored)

    classes = tuple(sites)
    by_node = {id(site.node): site for site in classes}

    return ModuleScan(
        frozenset(stored),
        frozenset(patched),
        frozenset(owners - {""}),
        tuple(aliases),
        tuple(star_writes),
        tuple(assignments) if star_writes else (),
        classes,
        watch.finish(),
        signatures.finish(tree),
        by_node,
    )


def _root_name(expression: ast.expr) -> str:
    while isinstance(expression, ast.Attribute | ast.Subscript):
        expression = expression.value

    return expression.id if isinstance(expression, ast.Name) else ""


def _add_aliases(names: set[str], aliases: Iterable[tuple[str, str]]) -> None:
    """A chain of assignments can rename the patch helper or its target."""
    by_target: dict[str, list[str]] = {}

    for alias, target in aliases:
        by_target.setdefault(target, []).append(alias)

    pending = list(names)

    while pending:
        for alias in by_target.get(pending.pop(), ()):
            if alias not in names:
                names.add(alias)
                pending.append(alias)


def _record_patches(
    call: ast.Call, operation: str, record: Callable[[ast.expr | None, str], None], owners: set[str], stored: set[str]
) -> None:
    """Local writes can change an inherited default even when the target is not an import."""
    keywords: dict[str, ast.expr] = {}

    for keyword in call.keywords:
        if keyword.arg is not None:
            keywords[keyword.arg] = keyword.value
        elif isinstance(keyword.value, ast.Dict):
            for key, value in zip(keyword.value.keys, keyword.value.values, strict=True):
                if isinstance(key, ast.Constant) and isinstance(key.value, str):
                    keywords[key.value] = value

    target = call.args[0] if call.args else keywords.get("target")
    if target is None:
        return

    dotted = target.value if isinstance(target, ast.Constant) and isinstance(target.value, str) else None

    if dotted is not None and operation not in _PATCH_METHODS and "." in dotted:
        owner, _, name = dotted.rpartition(".")
        stored.add(name)

        if name in _CLASS_HOOKS:
            owners.add(owner.rpartition(".")[2])

        record(None, name)
        return

    if operation == "multiple":
        attributes = [name for name in keywords if name and name not in _MULTIPLE_OPTIONS]
    elif operation == "object" or operation in _ATTRIBUTE_SETTERS:
        attribute = (
            call.args[1] if len(call.args) > 1 else keywords.get("attribute" if operation == "object" else "name")
        )
        if not isinstance(attribute, ast.Constant) or not isinstance(attribute.value, str):
            return

        attributes = [attribute.value]
    else:
        return

    stored.update(attributes)

    if _CLASS_HOOKS.intersection(attributes):
        owners.add(dotted.rpartition(".")[2] if dotted is not None else _read_last_name(target))

    for attribute_name in attributes:
        record(None if dotted is not None else target, attribute_name)


def _read_last_name(expression: ast.expr) -> str:
    if isinstance(expression, ast.Attribute):
        return expression.attr

    return expression.id if isinstance(expression, ast.Name) else ""
