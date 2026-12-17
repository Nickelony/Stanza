"""Collects the names a project can rebind and the classes that can change a method call."""

from __future__ import annotations

from collections.abc import Iterable, Iterator, Sequence
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path
from typing import TYPE_CHECKING

from nickelony_stanza.analysis.classes import ClassInfo, Entry, Opaque
from nickelony_stanza.analysis.shapes import Skipped, Source

if TYPE_CHECKING:
    from nickelony_stanza.analysis.module_index import ModuleInfo
    from nickelony_stanza.analysis.resolver import Resolver


@dataclass(frozen=True)
class Hierarchy:
    """
    The project classes as a dispatched call reads them, for one choice of sources.

    `heirs` indexes the orders of the project classes by each class they inherit.
    The classes an order with an opaque project base or no order at all may hide an heir behind
    are split by what they define, so a check reads only the classes that can answer it:
    `by_name` holds those that bind a name in their body,
    and `generating` those that a decorator or a base generates members for, which any name may reach.
    """

    heirs: dict[tuple[str, int, int], list[tuple[Entry, ...]]]
    by_name: dict[str, tuple[ClassInfo, ...]]
    generating: tuple[ClassInfo, ...]

    def find_definers(self, name: str) -> Iterator[ClassInfo]:
        """Lists the hidden classes that may define a name."""
        yield from self.by_name.get(name, ())
        yield from self.generating


def _patched_classes(modules: tuple[ModuleInfo, ...]) -> frozenset[str]:
    """A patch through an alias changes the same class even for calls through its original name."""
    names = {name for module in modules for name in module.scan.patched_classes}
    if not names:
        return frozenset()

    aliases: dict[str, list[str]] = {}

    for module in modules:
        for alias, original in module.scan.aliases:
            aliases.setdefault(alias, []).append(original)

    pending = list(names)

    while pending:
        for original in aliases.get(pending.pop(), ()):
            if original not in names:
                names.add(original)
                pending.append(original)

    return frozenset(names)


class ProjectFacts:
    """Shares one scan across callers of the same roots, keeping the classes lazy until a call needs dispatch."""

    def __init__(self, modules: tuple[ModuleInfo, ...]) -> None:
        self._modules = modules
        self._paths: set[Path | None] = set()
        self._replaced: set[str] = set()
        self._star_writers: dict[str, set[ModuleInfo]] = {}
        self._classes: Sequence[ClassInfo] | None = None
        self._outside_classes: dict[ModuleInfo, frozenset[str]] = {}
        self._hierarchies: dict[tuple[frozenset[Source], str], Hierarchy] = {}

        for module in modules:
            self._paths.add(module.path)
            self._replaced.update(module.replaced_signatures)

            for _, name in module.scan.star_writes:
                self._star_writers.setdefault(name, set()).add(module)

    @cached_property
    def _patched(self) -> frozenset[str]:
        return frozenset(name for module in self._modules for name in module.patched_attributes)

    @cached_property
    def _classes_with_patches(self) -> frozenset[str]:
        return _patched_classes(self._modules)

    @cached_property
    def stored(self) -> frozenset[str]:
        """An inherited default can change even when no method call needs the project classes."""
        return frozenset(name for module in self._modules for name in module.stored_attributes)

    def patches(self, resolver: Resolver, name: str | None) -> bool:
        if name is None:
            return False

        if name in self._patched:
            return True

        module = resolver.module
        if module.path not in self._paths and (
            name in module.patched_attributes or (module.scan.star_writes and name in resolver.star_patches(module))
        ):
            return True

        return any(name in resolver.star_patches(writer) for writer in self._star_writers.get(name, ()))

    def patches_class(self, module: ModuleInfo, name: str) -> bool:
        """Checks the class and its aliases without making one outside caller's patches visible to another."""
        if module.path in self._paths or not module.scan.patched_classes:
            return name in self._classes_with_patches

        if module not in self._outside_classes:
            self._outside_classes[module] = _patched_classes((*self._modules, module))

        return name in self._outside_classes[module]

    def replaces(self, module: ModuleInfo, name: str) -> bool:
        return name in self._replaced or (module.path not in self._paths and name in module.replaced_signatures)

    def caller_key(self, module: ModuleInfo) -> str:
        """An outside caller has its own patches and subclasses, which can change a cached base or method."""
        return "" if module.path in self._paths else str(module.path)

    def hierarchy(self, resolver: Resolver) -> Hierarchy:
        """A caller outside the scan can add subclasses that only its own dispatch checks should see."""
        module = resolver.module
        included = module.path in self._paths
        key = (resolver.options.sources, self.caller_key(module))
        cached = self._hierarchies.get(key)
        if cached is not None:
            return cached

        if self._classes is None:
            self._classes = [
                resolver.class_info(item, site.node) for item in self._modules for site in item.class_sites
            ]

        classes: Iterable[ClassInfo] = self._classes

        if not included:
            classes = (*classes, *(resolver.class_info(module, site.node) for site in module.class_sites))

        result = _read_hierarchy(classes, resolver)
        self._hierarchies[key] = result

        return result


def _read_hierarchy(classes: Iterable[ClassInfo], resolver: Resolver) -> Hierarchy:
    heirs: dict[tuple[str, int, int], list[tuple[Entry, ...]]] = {}
    unknown: list[ClassInfo] = []

    for subclass in classes:
        order = resolver.order(subclass)

        if isinstance(order, Skipped):
            unknown.append(subclass)
            continue

        if any(isinstance(entry, Opaque) and not entry.external for entry in order):
            unknown.extend(entry for entry in order if isinstance(entry, ClassInfo))

        for entry in order:
            if isinstance(entry, ClassInfo):
                heirs.setdefault(entry.key, []).append(order)

    by_name: dict[str, list[ClassInfo]] = {}
    generating: list[ClassInfo] = []

    # `class_member` answers from the bindings of the body, except for the members a decorator or a base generates.
    for info in dict.fromkeys(unknown):
        facts = resolver.facts(info)

        if facts.is_namedtuple or facts.dataclass is not None or facts.total_ordering:
            generating.append(info)
            continue

        for name, bindings in info.namespace.bindings.items():
            if bindings:
                by_name.setdefault(name, []).append(info)

    return Hierarchy(heirs, {name: tuple(infos) for name, infos in by_name.items()}, tuple(generating))
