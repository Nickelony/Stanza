"""One case for each behavior of each rule: the text before, the text after, and the clean texts."""

from __future__ import annotations

import sys

import pytest

from nickelony_stanza import Options
from nickelony_stanza.analysis.source import SourceFile, is_next_line_directive
from tests.helpers import Case, case, check_case, findings_with, fix_with

CASES = [
    # ZA3022 separate-file-header
    case(
        "header: the shebang, the cookie and the docstring",
        "ZA3022",
        '#!/usr/bin/env python\n# -*- coding: utf-8 -*-\n"""Doc."""\nimport os\n',
        '#!/usr/bin/env python\n# -*- coding: utf-8 -*-\n\n"""Doc."""\n\nimport os\n',
    ),

    case(
        "header: a cookie above code",
        "ZA3022",
        "# -*- coding: utf-8 -*-\nimport os\n",
        "# -*- coding: utf-8 -*-\n\nimport os\n",
    ),

    case(
        "header: a cookie on the second line",
        "ZA3022",
        "# header\n# coding: latin-1\nx = 1\n",
        "# header\n# coding: latin-1\n\nx = 1\n",
    ),

    case(
        "header: a license comment above the docstring",
        "ZA3022",
        '# Copyright\n"""Doc."""\nx = 1\n',
        '# Copyright\n\n"""Doc."""\n\nx = 1\n',
    ),

    case(
        "header: a license comment above the first import",
        "ZA3022",
        "# Copyright\n# License\nimport os\n",
        "# Copyright\n# License\n\nimport os\n",
    ),

    case(
        "header: a comment that a blank line sets apart leads the import",
        "ZA3022",
        "# Copyright\n\n# More\nfrom os import path\n",
    ),

    case(
        "header: the first run of comments after leading blank lines",
        "ZA3022",
        "\n# Copyright\nimport os\n",
        "\n# Copyright\n\nimport os\n",
    ),

    case(
        "header: a comment under the shebang gets a blank line on both sides",
        "ZA3022",
        "#!/usr/bin/env python\n# Copyright\nimport os\n",
        "#!/usr/bin/env python\n\n# Copyright\n\nimport os\n",
    ),

    case(
        "header: a comment under the cookie and the shebang",
        "ZA3022",
        '#!/usr/bin/env python\n# -*- coding: utf-8 -*-\n# Copyright\n"""Doc."""\n',
        '#!/usr/bin/env python\n# -*- coding: utf-8 -*-\n\n# Copyright\n\n"""Doc."""\n',
    ),

    case(
        "header: a directive for the next line stays with that line",
        "ZA3022",
        "# Copyright\n# pylint: disable-next=unused-import\nimport os\n",
        "# Copyright\n\n# pylint: disable-next=unused-import\nimport os\n",
    ),

    case(
        "header: a directive for the next line alone is no header",
        "ZA3022",
        "# pylint: disable-next=unused-import\nimport os\n",
    ),

    case(
        "header: a directive for the next line above a docstring stays with it",
        "ZA3022",
        '# Copyright\n# pylint: disable-next=missing-docstring\n"""Doc."""\n',
        '# Copyright\n\n# pylint: disable-next=missing-docstring\n"""Doc."""\n',
    ),

    *[
        case(
            f"header: the region directive {directive} stays with the line below it",
            "ZA3022",
            f"# Copyright\n{directive}\nimport os\n",
            f"# Copyright\n\n{directive}\nimport os\n",
        )
        for directive in ("# fmt: off", "# isort: off")
    ],

    *[
        case(
            f"header: the line directive {directive} is a comment of the header",
            "ZA3022",
            f"# Copyright\n{directive}\nimport os\n",
            f"# Copyright\n{directive}\n\nimport os\n",
        )
        for directive in ("# noqa", "# noqa: E501", "# nosec", "# pragma: no cover", "# fmt: skip")
    ],

    case(
        "header: a bare noqa above a docstring is a comment of the header",
        "ZA3022",
        '# Copyright\n# noqa\n"""Doc."""\nx = 1\n',
        '# Copyright\n# noqa\n\n"""Doc."""\n\nx = 1\n',
    ),

    *[
        case(
            f"header: the file directive {directive} belongs to the header",
            "ZA3022",
            f"{directive}\nimport os\n",
            f"{directive}\n\nimport os\n",
        )
        for directive in (
            "# type: ignore",
            "# mypy: ignore-errors",
            "# pylint: disable=wildcard-import",
            "# pylint: enable=wildcard-import",
            "# pylint: skip-file",
            "# ruff: noqa: E501",
            "# ruff: isort: skip_file",
            "# flake8: noqa: E501",
            "# isort: skip_file",
            "# pyright: basic",
            "# pytype: skip-file",
            "# pyre-strict",
        )
    ],

    *[
        case(
            f"header: the spelling {directive} looks forward",
            "ZA3022",
            f"# Copyright\n{directive}\nimport os\n",
            f"# Copyright\n\n{directive}\nimport os\n",
        )
        for directive in ("# fmt:off", "# fmt: off # reason", "# fmt: off; reason", "# reason # fmt: off")
    ],

    *[
        case(
            f"header: the spelling {directive} is a comment of the header",
            "ZA3022",
            f"# Copyright\n{directive}\nimport os\n",
            f"# Copyright\n{directive}\n\nimport os\n",
        )
        for directive in ("# FMT: OFF", "# PYLINT: DISABLE-NEXT=x", "# Isort: Off")
    ],

    case(
        "header: a region that opens in the gap leaves the header its blank line",
        "ZA3022",
        "# Copyright\n# fmt: off\n# pylint: disable-next=x\nimport os\n",
        "# Copyright\n\n# fmt: off\n# pylint: disable-next=x\nimport os\n",
    ),

    case(
        "header: a fmt off with a trailing word is an ordinary comment of the header",
        "ZA3022",
        "# Copyright\n# fmt: off because\nimport os\n",
        "# Copyright\n# fmt: off because\n\nimport os\n",
    ),

    *[
        case(
            f"header: the spelling {directive} is no fmt directive of Black",
            "ZA3022",
            f"# Copyright\n{directive}\nimport os\n",
            f"# Copyright\n{directive}\n\nimport os\n",
        )
        for directive in ("# fmt:  off", "# x #fmt: off")
    ],

    *[
        case(
            f"header: the spelling {directive} is no directive that looks forward, so it stays in the header",
            "ZA3022",
            f"# Copyright\n{directive}\nimport os\n",
            f"# Copyright\n{directive}\n\nimport os\n",
        )
        for directive in ("# isort:off", "# noqa # isort: off", "# fmt: off # fmt: skip")
    ],

    case("header: a CRLF file", "ZA3022", "# Copyright\r\nimport os\r\n", "# Copyright\r\n\r\nimport os\r\n"),
    case("header: a comment above another statement leads it", "ZA3022", "# About x\nx = 1\n"),
    case("header: a comment above a function leads it", "ZA3022", "# About f\ndef f():\n    pass\n"),
    case("header: comments that already have their blank line", "ZA3022", "# Copyright\n\nimport os\n"),
    case("header: comments and nothing else", "ZA3022", "# Copyright\n"),
    case("header: comments above a docstring that has its blank line", "ZA3022", '# Copyright\n\n"""Doc."""\n'),

    case(
        "header: the docstring above a comment",
        "ZA3022",
        '"""Doc."""\n# note\nx = 1\n',
        '"""Doc."""\n\n# note\nx = 1\n',
    ),

    case("header: a docstring that already has its blank line", "ZA3022", '"""Doc."""\n\nx = 1\n'),

    case(
        "header: a string below the first statement is no docstring",
        "ZA3022",
        'x = 1\n"""About x."""\ny = 2\n',
    ),

    case("header: a docstring and nothing else", "ZA3022", '"""Doc."""\n'),
    case("header: a shebang that stands alone", "ZA3022", "#!/usr/bin/env python\n"),

    # ZA3019 separate-import-section
    case(
        "imports: the section above code",
        "ZA3019",
        "import os\nimport sys\nx = 1\n",
        "import os\nimport sys\n\nx = 1\n",
    ),

    case(
        "imports: a section in a function",
        "ZA3019",
        "def f():\n    import os\n    return os\n",
        "def f():\n    import os\n\n    return os\n",
    ),

    case(
        "imports: a comment below the section",
        "ZA3019",
        "import os\n# note\nx = 1\n",
        "import os\n\n# note\nx = 1\n",
    ),

    case(
        "imports: a section in the middle of a file",
        "ZA3019",
        "x = 1\nimport os\ny = 2\n",
        "x = 1\nimport os\n\ny = 2\n",
    ),

    case("imports: a section above a function", "ZA3019", "import os\ndef f():\n    pass\n"),
    case("imports: a section that already has its blank line", "ZA3019", "import os\n\nx = 1\n"),
    case("imports: only imports", "ZA3019", "import os\nfrom sys import path\n"),

    # ZA3001 separate-multi-line-constructs
    case(
        "multi-line: a block between two statements",
        "ZA3001",
        "a = 1\nif a:\n    b()\nc = 2\n",
        "a = 1\n\nif a:\n    b()\n\nc = 2\n",
    ),

    case(
        "multi-line: a call that spans lines",
        "ZA3001",
        "x = foo(\n    1,\n)\ny = 2\n",
        "x = foo(\n    1,\n)\n\ny = 2\n",
    ),

    case(
        "multi-line: two multi-line imports stay together",
        "ZA3001",
        "from a import (\n    b,\n)\nfrom c import (\n    d,\n)\n",
    ),

    case("multi-line: a function neighbor belongs to the formatter", "ZA3001", "x = 1\ndef f():\n    pass\n"),

    case(
        "multi-line: a class body",
        "ZA3001",
        "class A:\n    x = foo(\n        1\n    )\n    y = 2\n",
        "class A:\n    x = foo(\n        1\n    )\n\n    y = 2\n",
    ),

    case(
        "multi-line: the cases of a match belong to the case rule",
        "ZA3001",
        "match v:\n    case 1:\n        a()\n    case 2:\n        b()\n",
    ),

    case("multi-line: statements that share a line", "ZA3001", "a = 1; b = foo(\n    2\n)\n"),

    case(
        "multi-line: a string statement",
        "ZA3001",
        'x = 1\ny = """\ntext\n"""\nz = 2\n',
        'x = 1\n\ny = """\ntext\n"""\n\nz = 2\n',
    ),

    case("multi-line: single-line neighbors", "ZA3001", "a = 1\nb = 2\n"),

    case(
        "multi-line: a try statement",
        "ZA3001",
        "x = 1\ntry:\n    f()\nexcept E:\n    g()\ny = 2\n",
        "x = 1\n\ntry:\n    f()\nexcept E:\n    g()\n\ny = 2\n",
    ),

    # ZA3002 separate-declaration-runs
    case("declarations: a run above a call", "ZA3002", "x = 1\ny = 2\nprint(x)\n", "x = 1\ny = 2\n\nprint(x)\n"),
    case("declarations: a lone declaration stays tight", "ZA3002", "x = 1\nprint(x)\n"),

    case(
        "declarations: annotated and plain bindings are one kind",
        "ZA3002",
        "a: int = 1\nb = 2\nprint(b)\n",
        "a: int = 1\nb = 2\n\nprint(b)\n",
    ),

    case(
        "declarations: unpacking joins a plain binding when shapes merge",
        "ZA3002",
        "a, b = 1, 2\nc = 3\nprint(c)\n",
        "a, b = 1, 2\nc = 3\n\nprint(c)\n",
        options=Options(declaration_shapes="merge"),
    ),

    case(
        "declarations: global names",
        "ZA3002",
        "def f():\n    global a\n    global b\n    a = 1\n",
        "def f():\n    global a\n    global b\n\n    a = 1\n",
    ),

    case(
        "declarations: a class body is left to the member rule",
        "ZA3002",
        "class A:\n    x = 1\n    y = 2\n    print(x)\n",
    ),

    case(
        "declarations: a run in a function",
        "ZA3002",
        "def f():\n    a = 1\n    b = 2\n    return a + b\n",
        "def f():\n    a = 1\n    b = 2\n\n    return a + b\n",
    ),

    # ZA3009 separate-assignment-runs
    case(
        "assignments: attribute assignments above a call",
        "ZA3009",
        "def f(self):\n    self.a = 1\n    self.b = 2\n    super().f()\n",
        "def f(self):\n    self.a = 1\n    self.b = 2\n\n    super().f()\n",
    ),

    case(
        "assignments: augmented assignments",
        "ZA3009",
        "total += 1\ncount += 1\nprint(total)\n",
        "total += 1\ncount += 1\n\nprint(total)\n",
    ),

    case(
        "assignments: item assignments",
        "ZA3009",
        "d['a'] = 1\nd['b'] = 2\nx = 3\n",
        "d['a'] = 1\nd['b'] = 2\n\nx = 3\n",
    ),

    case("assignments: a lone assignment", "ZA3009", "self.a = 1\nprint(1)\n"),
    case("assignments: names are declarations", "ZA3009", "a = 1\nb = 2\nprint(a)\n"),

    # ZA3004 separate-invocation-runs
    case(
        "invocations: a run of one helper",
        "ZA3004",
        "print(a)\nprint(b)\nlog(c)\n",
        "print(a)\nprint(b)\n\nlog(c)\n",
    ),

    case("invocations: different callee paths", "ZA3004", "logger.info(a)\nlogger.debug(b)\nrun()\n"),

    case(
        "invocations: a chain is part of the path",
        "ZA3004",
        "a.b().c()\na.b().c()\nrun()\n",
        "a.b().c()\na.b().c()\n\nrun()\n",
    ),

    case(
        "invocations: an awaited call without the await rule",
        "ZA3004",
        "await asyncio.sleep(1)\nawait asyncio.sleep(2)\nrun()\n",
        "await asyncio.sleep(1)\nawait asyncio.sleep(2)\n\nrun()\n",
    ),

    case("invocations: a call with no callee path joins no run", "ZA3004", "(a or b)()\n(a or b)()\nrun()\n"),

    # ZA3005 separate-assertion-runs
    case(
        "assertions: assert statements",
        "ZA3005",
        "result = f()\nassert result\nassert other\ncleanup()\n",
        "result = f()\n\nassert result\nassert other\n\ncleanup()\n",
    ),

    case(
        "assertions: unittest methods",
        "ZA3005",
        "x = f()\nself.assertEqual(x, 1)\nself.assertTrue(x)\nrun()\n",
        "x = f()\n\nself.assertEqual(x, 1)\nself.assertTrue(x)\n\nrun()\n",
    ),

    case(
        "assertions: mock assertions",
        "ZA3005",
        "m.call()\nm.assert_called_once()\nm.assert_called_with(1)\n",
        "m.call()\n\nm.assert_called_once()\nm.assert_called_with(1)\n",
    ),

    case("assertions: a lone assertion", "ZA3005", "x = f()\nassert x\nrun()\n"),

    case(
        "assertions: custom roots",
        "ZA3005",
        "x = f()\nverify(x)\nverify(y)\nrun()\n",
        "x = f()\n\nverify(x)\nverify(y)\n\nrun()\n",
        Options(assertion_roots=("verify",)),
    ),

    case(
        "assertions: raises contexts stay one run",
        "ZA3005",
        "x = 1\nwith pytest.raises(E):\n    f()\nwith pytest.raises(E):\n    g()\nrun()\n",
        "x = 1\n\nwith pytest.raises(E):\n    f()\nwith pytest.raises(E):\n    g()\n\nrun()\n",
    ),

    # ZA3006 separate-await-runs
    case(
        "awaits: a run of await statements",
        "ZA3006",
        "await a()\nawait b()\nprint(1)\n",
        "await a()\nawait b()\n\nprint(1)\n",
    ),

    case(
        "awaits: an awaited declaration is no await statement",
        "ZA3006",
        "x = await a()\ny = await b()\nprint(1)\n",
    ),

    case(
        "awaits: an awaited assertion stays an assertion",
        "ZA3006",
        "await a()\nawait b()\nassert_ok()\nawait c()\n",
        "await a()\nawait b()\n\nassert_ok()\nawait c()\n",
    ),

    # ZA3007 separate-yield-runs
    case(
        "yields: a run of yield statements",
        "ZA3007",
        "def g():\n    yield a\n    yield from b\n    print(1)\n",
        "def g():\n    yield a\n    yield from b\n\n    print(1)\n",
    ),

    case(
        "yields: a run that follows a stanza",
        "ZA3007",
        "def g():\n    print(1)\n    yield a\n    yield\n",
        "def g():\n    print(1)\n\n    yield a\n    yield\n",
    ),

    case("yields: one yield is no run", "ZA3007", "def g():\n    print(1)\n    yield a\n    print(2)\n"),

    case(
        "yields: a yield that binds a name is a declaration",
        "ZA3007",
        "def g():\n    a = yield\n    b = yield\n    print(1)\n",
    ),

    case(
        "yields: a noqa on the statement below the gap silences the finding",
        "ZA3007",
        "def g():\n    yield a\n    yield b\n    print(1)  # noqa: ZA3007\n",
    ),

    # ZA3013 separate-jump-statements
    case(
        "jumps: a return below a stanza",
        "ZA3013",
        "def f():\n    a = load()\n    validate(a)\n    a.close()\n    return a\n",
        "def f():\n    a = load()\n    validate(a)\n    a.close()\n\n    return a\n",
    ),

    case("jumps: one line above stays tight", "ZA3013", "def f():\n    a = load()\n    return a\n"),

    case(
        "jumps: a raise",
        "ZA3013",
        "def f():\n    a = 1\n    b = 2\n    raise E\n",
        "def f():\n    a = 1\n    b = 2\n\n    raise E\n",
    ),

    case(
        "jumps: continue in a loop",
        "ZA3013",
        "for x in y:\n    a = 1\n    b = 2\n    continue\n",
        "for x in y:\n    a = 1\n    b = 2\n\n    continue\n",
    ),

    case("jumps: a jump that opens its block", "ZA3013", "def f():\n    return 1\n"),

    case(
        "jumps: a statement of several lines above",
        "ZA3013",
        "def f():\n    x = g(\n        1\n    )\n    return x\n",
        "def f():\n    x = g(\n        1\n    )\n\n    return x\n",
    ),

    case(
        "jumps: a comment above the jump moves with it",
        "ZA3013",
        "def f():\n    x = 1\n    y = 2\n    # done\n    return x\n",
        "def f():\n    x = 1\n    y = 2\n\n    # done\n    return x\n",
    ),

    # ZA3012 separate-guard-clauses
    case(
        "guards: two guards then code",
        "ZA3012",
        "def f(a, b):\n    if a is None:\n        raise ValueError\n    if b is None:\n        raise ValueError\n    return a\n",
        "def f(a, b):\n    if a is None:\n        raise ValueError\n    if b is None:\n        raise ValueError\n\n    return a\n",
    ),

    case(
        "guards: a docstring opens the function",
        "ZA3012",
        'def f(a):\n    """Doc."""\n    if a is None:\n        return\n    use(a)\n',
        'def f(a):\n    """Doc."""\n    if a is None:\n        return\n\n    use(a)\n',
    ),

    case(
        "guards: an else makes it no guard",
        "ZA3012",
        "def f(a):\n    if a:\n        return 1\n    else:\n        return 2\n    x()\n",
    ),

    case(
        "guards: a loop body",
        "ZA3012",
        "for x in y:\n    if x:\n        continue\n    use(x)\n",
        "for x in y:\n    if x:\n        continue\n\n    use(x)\n",
    ),

    case(
        "guards: a helper call",
        "ZA3012",
        "def f(a):\n    check(a)\n    use(a)\n    stop(a)\n",
        "def f(a):\n    check(a)\n\n    use(a)\n    stop(a)\n",
        Options(guard_roots=("check",)),
    ),

    case(
        "guards: a helper call that is not listed",
        "ZA3012",
        "def f(a):\n    check(a)\n    use(a)\n    stop(a)\n",
    ),

    case(
        "guards: an assert statement",
        "ZA3012",
        "def f(a):\n    assert a\n    use(a)\n    stop(a)\n",
        "def f(a):\n    assert a\n\n    use(a)\n    stop(a)\n",
    ),

    case(
        "guards: a chain of asserts and an if",
        "ZA3012",
        "def f(a):\n    assert a\n    assert a.b\n    if a.c:\n        return\n    use(a)\n    stop(a)\n",
        "def f(a):\n    assert a\n    assert a.b\n    if a.c:\n        return\n\n    use(a)\n    stop(a)\n",
    ),

    case(
        "guards: an assert that follows other code",
        "ZA3012",
        "def f(a):\n    x = 1\n    assert a\n    use(a)\n",
    ),

    case(
        "guards: a guard that follows other code",
        "ZA3012",
        "def f(a):\n    x = 1\n    if a:\n        return\n    use(a)\n",
    ),

    case("guards: a module is no block", "ZA3012", "if a:\n    raise E\nuse(a)\n"),
    # ZA3016 separate-commented-siblings
    case("comments: a comment above a sibling", "ZA3016", "a = 1\n# note\nb = 2\n", "a = 1\n\n# note\nb = 2\n"),
    case("comments: a noqa line", "ZA3016", "a = 1\n# noqa: E501\nb = 2\n"),
    case("comments: a multi-line neighbor", "ZA3016", "a = 1\n# note\nb = foo(\n    1\n)\n"),
    case("comments: a detached comment", "ZA3016", "a = 1\n\n# note\n\nb = 2\n"),

    case(
        "comments: two comment lines move together",
        "ZA3016",
        "a = 1\n# one\n# two\nb = 2\n",
        "a = 1\n\n# one\n# two\nb = 2\n",
    ),

    case(
        "comments: a class body",
        "ZA3016",
        "class A:\n    a = 1\n    # note\n    b = 2\n",
        "class A:\n    a = 1\n\n    # note\n    b = 2\n",
    ),

    case("comments: a trailing comment is not a heading", "ZA3016", "a = 1  # note\nb = 2\n"),
    case("comments: a deeper comment trails the block above", "ZA3016", "if x:\n    a()\n    # trails\nb = 2\n"),

    # ZA3017 separate-member-groups
    case(
        "members: the class docstring",
        "ZA3017",
        'class A:\n    """Doc."""\n    x = 1\n',
    ),

    case(
        "members: fields and attributes",
        "ZA3017",
        "class A:\n    x: int\n    y: int\n    Z = 1\n    W = 2\n",
        "class A:\n    x: int\n    y: int\n\n    Z = 1\n    W = 2\n",
    ),

    case(
        "members: one run of enum members",
        "ZA3017",
        "class C(Enum):\n    RED = 1\n    GREEN = 2\n    BLUE = 3\n",
    ),

    case(
        "members: a lone attribute",
        "ZA3017",
        "class A:\n    x: int\n    y: int\n    z = 1\n    f()\n",
        "class A:\n    x: int\n    y: int\n\n    z = 1\n    f()\n",
    ),

    # ZA3054 keep-two-units-together
    case("pair: two single-line statements", "ZA3054", "x = f()\n\nreturn x\n", "x = f()\nreturn x\n"),

    case(
        "pair: in a function",
        "ZA3054",
        "def f():\n    x = 1\n\n    return x\n",
        "def f():\n    x = 1\n    return x\n",
    ),

    case("pair: several blank lines", "ZA3054", "a = 1\n\n\n\nb = 2\n", "a = 1\nb = 2\n"),
    case("pair: a comment between keeps the blank line", "ZA3054", "a = 1\n\n# note\nb = 2\n"),
    case("pair: a trailing comment keeps the blank line", "ZA3054", "a = 1  # note\n\nb = 2\n"),
    case("pair: a multi-line unit keeps the blank line", "ZA3054", "a = foo(\n    1\n)\n\nb = 2\n"),
    case("pair: three units are no pair", "ZA3054", "a = 1\n\nb = 2\nc = 3\n"),
    case("pair: an import keeps the blank line", "ZA3054", "import os\n\nx = 1\n"),
    case("pair: a function keeps the blank line", "ZA3054", "def f(): ...\n\n\nx = 1\n"),
    case("pair: the module docstring keeps the blank line", "ZA3054", '"""Doc."""\n\nx = 1\n'),
    case("pair: the class docstring keeps the blank line", "ZA3054", 'class A:\n    """Doc."""\n\n    x = 1\n'),

    case(
        "pair: a function docstring above one statement is no pair",
        "ZA3054",
        'def f():\n    """Doc."""\n\n    return 1\n',
    ),

    case(
        "pair: a function docstring is no unit of the two statements below it",
        "ZA3054",
        'def f():\n    """Doc."""\n    x = 1\n\n    return x\n',
        'def f():\n    """Doc."""\n    x = 1\n    return x\n',
    ),

    case(
        "pair: the line below a function docstring stays when two statements follow",
        "ZA3054",
        'def f():\n    """Doc."""\n\n    x = 1\n\n    return x\n',
        'def f():\n    """Doc."""\n\n    x = 1\n    return x\n',
    ),

    case(
        "pair: a multi-line function docstring is no unit either",
        "ZA3054",
        'async def f():\n    """Doc.\n\n    More.\n    """\n    x = await g()\n\n    return x\n',
        'async def f():\n    """Doc.\n\n    More.\n    """\n    x = await g()\n    return x\n',
    ),

    case(
        "pair: a method docstring is no unit",
        "ZA3054",
        'class A:\n    def f(self):\n        """Doc."""\n        x = 1\n\n        return x\n',
        'class A:\n    def f(self):\n        """Doc."""\n        x = 1\n        return x\n',
    ),

    case(
        "pair: a comment between the statements below a docstring keeps the blank line",
        "ZA3054",
        'def f():\n    """Doc."""\n    x = 1\n\n    # note\n    return x\n',
    ),

    case(
        "pair: a multi-line statement below a docstring keeps the blank line",
        "ZA3054",
        'def f():\n    """Doc."""\n    x = 1\n\n    return g(\n        x\n    )\n',
    ),

    case(
        "pair: a function below a docstring keeps the blank line",
        "ZA3054",
        'def f():\n    """Doc."""\n    x = 1\n\n    def g(): ...\n',
    ),

    case(
        "pair: an import below a docstring keeps the blank line",
        "ZA3054",
        'def f():\n    """Doc."""\n    import os\n\n    return os\n',
    ),

    case(
        "pair: three statements below a docstring are no pair",
        "ZA3054",
        'def f():\n    """Doc."""\n    x = 1\n\n    y = 2\n    return x\n',
    ),

    case(
        "pair: a second string below a docstring is a statement",
        "ZA3054",
        'def f():\n    """Doc."""\n    """Not a doc."""\n\n    return 1\n',
        'def f():\n    """Doc."""\n    """Not a doc."""\n    return 1\n',
    ),

    case(
        "pair: the class docstring keeps the blank line when two statements follow",
        "ZA3054",
        'class A:\n    """Doc."""\n\n    x = 1\n\n    y = 2\n',
    ),

    case(
        "pair: the module docstring keeps the blank line when two statements follow",
        "ZA3054",
        '"""Doc."""\n\nx = 1\n\ny = 2\n',
    ),

    case("pair: a shebang keeps the blank line", "ZA3054", "#!/usr/bin/env python\n\nx = 1\n"),

    case(
        "pair: a match case body",
        "ZA3054",
        "match v:\n    case 1:\n        a()\n\n        b()\n",
        "match v:\n    case 1:\n        a()\n        b()\n",
    ),

    case(
        "pair: in an else block",
        "ZA3054",
        "if a:\n    pass\nelse:\n    b = 1\n\n    c = 2\n",
        "if a:\n    pass\nelse:\n    b = 1\n    c = 2\n",
    ),

    case("pair: joined statements", "ZA3054", "a = 1; b = 2\n"),

    # ZA3060 keep-assertion-with-binding
    case(
        "binding assert: the assert checks the name just bound",
        "ZA3060",
        "def f():\n    a()\n    x = load()\n\n    assert x is not None\n    use(x)\n",
        "def f():\n    a()\n    x = load()\n    assert x is not None\n    use(x)\n",
    ),

    case(
        "binding assert: a multi-line binding",
        "ZA3060",
        "def f():\n    a()\n    x = load(\n        1,\n    )\n\n    assert x\n    use(x)\n",
        "def f():\n    a()\n    x = load(\n        1,\n    )\n    assert x\n    use(x)\n",
    ),

    case(
        "binding assert: an annotated binding and an isinstance check",
        "ZA3060",
        "def f():\n    a()\n    x: object = load()\n\n    assert isinstance(x, int)\n    use(x)\n",
        "def f():\n    a()\n    x: object = load()\n    assert isinstance(x, int)\n    use(x)\n",
    ),

    case(
        "binding assert: one name of a tuple target",
        "ZA3060",
        "def f():\n    a()\n    x, y = load()\n\n    assert y\n    use(x)\n",
        "def f():\n    a()\n    x, y = load()\n    assert y\n    use(x)\n",
    ),

    case(
        "binding assert: an assert of another name",
        "ZA3060",
        "def f():\n    a()\n    x = load()\n\n    assert y\n    use(x)\n",
    ),

    case(
        "binding assert: a none check joined by and",
        "ZA3060",
        "def f():\n    a()\n    x = load()\n\n    assert x is not None and y\n    use(x)\n",
        "def f():\n    a()\n    x = load()\n    assert x is not None and y\n    use(x)\n",
    ),

    case(
        "binding assert: an assert that leads a run of assertions stays with the run",
        "ZA3060",
        "def test_f():\n    a()\n    product = get()\n\n    assert product is not None\n    assert product.id == 1\n",
    ),

    case(
        "binding assert: an assertion helper below also makes a run",
        "ZA3060",
        "def test_f():\n    a()\n    node = get()\n\n    assert node is not None\n    assert_tls(node)\n",
    ),

    case(
        "binding assert: an assert about an attribute is the assert phase of a test",
        "ZA3060",
        "def test_f():\n    a()\n    response = get()\n\n    assert response.status == 200\n    stop()\n",
    ),

    case(
        "binding assert: a comparison with a value narrows nothing",
        "ZA3060",
        "def test_f():\n    a()\n    total = add(1, 2)\n\n    assert total == 3\n    stop()\n",
    ),

    case(
        "binding assert: an attribute target binds no name",
        "ZA3060",
        "def f():\n    a()\n    self.x = load()\n\n    assert x\n    use(x)\n",
    ),

    case(
        "binding assert: a comment keeps the blank line",
        "ZA3060",
        "def f():\n    a()\n    x = load()\n\n    # sanity\n    assert x\n    use(x)\n",
    ),

    case(
        "binding assert: a multi-line assert keeps the blank line",
        "ZA3060",
        "def f():\n    a()\n    x = load()\n\n    assert x, (\n        'msg'\n    )\n    use(x)\n",
    ),

    case(
        "binding assert: an annotation without a value binds nothing",
        "ZA3060",
        "def f():\n    a()\n    x: int\n\n    assert x\n    use(x)\n",
    ),

    case(
        "binding assert: an assert that does not follow the binding",
        "ZA3060",
        "def f():\n    x = load()\n    use(x)\n\n    assert x\n    stop()\n",
    ),

    # ZA3057 keep-guard-clauses-together
    case(
        "guard chain: two if guards",
        "ZA3057",
        "def f(a, b):\n    if a is None:\n        raise ValueError\n\n    if b is None:\n        return\n    use(a)\n",
        "def f(a, b):\n    if a is None:\n        raise ValueError\n    if b is None:\n        return\n    use(a)\n",
    ),

    case(
        "guard chain: a chain in the middle of a body",
        "ZA3057",
        "def f(a):\n    x = load(a)\n\n    if x is None:\n        return\n\n    if not x.items:\n        raise E\n\n    use(x)\n",
        "def f(a):\n    x = load(a)\n\n    if x is None:\n        return\n    if not x.items:\n        raise E\n\n    use(x)\n",
    ),

    case(
        "guard chain: an assert and an if guard",
        "ZA3057",
        "for x in y:\n    assert x\n\n    if x.skip:\n        continue\n    use(x)\n",
        "for x in y:\n    assert x\n    if x.skip:\n        continue\n    use(x)\n",
    ),

    case(
        "guard chain: helper guards",
        "ZA3057",
        "def f(a):\n    check(a)\n\n    check(a.b)\n    use(a)\n",
        "def f(a):\n    check(a)\n    check(a.b)\n    use(a)\n",
        Options(guard_roots=("check",)),
    ),

    case(
        "guard chain: an if with an else is no guard",
        "ZA3057",
        "def f(a):\n    if a:\n        return 1\n    else:\n        return 2\n\n    if a:\n        return\n    x()\n",
    ),

    case(
        "guard chain: an if that does more than jump is no guard",
        "ZA3057",
        "def f(a):\n    if a:\n        log(a)\n        return\n\n    if a.b:\n        return\n    x()\n",
    ),

    case(
        "guard chain: a comment keeps the blank line",
        "ZA3057",
        "def f(a):\n    if a:\n        return\n\n    # second\n    if a.b:\n        return\n    x()\n",
    ),

    case("guard chain: a module is no block", "ZA3057", "if a:\n    raise E\n\nif b:\n    raise E\nuse(a)\n"),

    # ZA3059 keep-jump-with-binding
    case(
        "binding jump: a lone binding and the return that uses it",
        "ZA3059",
        "def f():\n    a()\n\n    x = load()\n\n    return x.id\n",
        "def f():\n    a()\n\n    x = load()\n    return x.id\n",
    ),

    case(
        "binding jump: a raise of the bound error",
        "ZA3059",
        "def f():\n    a()\n\n    error = Error(1)\n\n    raise error\n",
        "def f():\n    a()\n\n    error = Error(1)\n    raise error\n",
    ),

    case(
        "binding jump: a raise from the bound cause",
        "ZA3059",
        "def f():\n    a()\n\n    cause = find()\n\n    raise Error from cause\n",
        "def f():\n    a()\n\n    cause = find()\n    raise Error from cause\n",
    ),

    case(
        "binding jump: a binding inside a stanza keeps the blank line",
        "ZA3059",
        "def f():\n    a()\n    x = load()\n\n    return x\n",
    ),

    case(
        "binding jump: a return of another name",
        "ZA3059",
        "def f():\n    a()\n\n    x = load()\n\n    return y\n",
    ),

    case(
        "binding jump: a bare return",
        "ZA3059",
        "def f():\n    a()\n\n    x = load()\n\n    return\n",
    ),

    case(
        "binding jump: a multi-line return keeps the blank line",
        "ZA3059",
        "def f():\n    a()\n\n    x = load()\n\n    return wrap(\n        x,\n    )\n",
    ),

    case(
        "binding jump: a multi-line binding keeps the blank line",
        "ZA3059",
        "def f():\n    a()\n\n    x = load(\n        1,\n    )\n\n    return x\n",
    ),

    case(
        "binding jump: a comment keeps the blank line",
        "ZA3059",
        "def f():\n    a()\n\n    x = load()\n\n    # done\n    return x\n",
    ),

    # ZA3058 keep-guard-with-binding
    case(
        "binding guard: the guard tests the name just bound",
        "ZA3058",
        "def f(i):\n    a()\n    customer = load(i)\n\n    if not customer:\n        raise E\n    use(customer)\n",
        "def f(i):\n    a()\n    customer = load(i)\n    if not customer:\n        raise E\n    use(customer)\n",
    ),

    case(
        "binding guard: a multi-line binding and a guard that reads one name of many",
        "ZA3058",
        "def f():\n    a()\n    x, y = load(\n        1,\n    )\n\n    if y > 3:\n        return\n    use(x)\n",
        "def f():\n    a()\n    x, y = load(\n        1,\n    )\n    if y > 3:\n        return\n    use(x)\n",
    ),

    case(
        "binding guard: a guard of another name",
        "ZA3058",
        "def f(i):\n    a()\n    customer = load(i)\n\n    if not i:\n        raise E\n    use(customer)\n",
    ),

    case(
        "binding guard: an if that does more than jump is no guard",
        "ZA3058",
        "def f(i):\n    a()\n    x = load(i)\n\n    if not x:\n        log(i)\n        raise E\n    use(x)\n",
    ),

    case(
        "binding guard: an assert belongs to ZA3060",
        "ZA3058",
        "def f(i):\n    a()\n    x = load(i)\n\n    assert x\n    use(x)\n",
    ),

    case(
        "binding guard: a comment keeps the blank line",
        "ZA3058",
        "def f(i):\n    a()\n    x = load(i)\n\n    # missing\n    if not x:\n        raise E\n    use(x)\n",
    ),

    case(
        "binding guard: a module is no block",
        "ZA3058",
        "a()\nx = load()\n\nif not x:\n    raise E\nuse(x)\n",
    ),

    # ZA3063 keep-accumulator-with-loop
    case(
        "accumulator: a total that the loop augments",
        "ZA3063",
        'def f(items):\n    a()\n    total = Decimal("0.00")\n\n    for item in items:\n        total += item.price\n    return total\n',
        'def f(items):\n    a()\n    total = Decimal("0.00")\n    for item in items:\n        total += item.price\n    return total\n',
    ),

    case(
        "accumulator: a list that the loop appends to",
        "ZA3063",
        "def f(xs):\n    a()\n    found = []\n\n    for x in xs:\n        if x:\n            found.append(x)\n    return found\n",
        "def f(xs):\n    a()\n    found = []\n    for x in xs:\n        if x:\n            found.append(x)\n    return found\n",
    ),

    case(
        "accumulator: a search result that the loop assigns",
        "ZA3063",
        "def f(xs):\n    a()\n    match = None\n\n    while xs:\n        match = xs.pop()\n    return match\n",
        "def f(xs):\n    a()\n    match = None\n    while xs:\n        match = xs.pop()\n    return match\n",
    ),

    case(
        "accumulator: a method that only uses the object builds nothing",
        "ZA3063",
        "def f(xs):\n    a()\n    client = Client()\n\n    for x in xs:\n        client.send(x)\n    return client\n",
    ),

    case(
        "accumulator: a seed that reads a variable is no seed",
        "ZA3063",
        "def f(xs, n):\n    a()\n    total = n\n\n    for x in xs:\n        total += x\n    return total\n",
    ),

    case(
        "accumulator: a call through a class of the file is a call of a type",
        "ZA3063",
        "class Config:\n    ...\n\n\ndef f(xs):\n    a()\n    config = Config.default()\n\n    for x in xs:\n        config.add(x)\n    return config\n",
        "class Config:\n    ...\n\n\ndef f(xs):\n    a()\n    config = Config.default()\n    for x in xs:\n        config.add(x)\n    return config\n",
    ),

    case(
        "accumulator: a call through a nested class of the file is a call of a type",
        "ZA3063",
        "def f(xs):\n    class Config:\n        ...\n\n    a()\n    config = Config.default()\n\n    for x in xs:\n        config.add(x)\n    return config\n",
        "def f(xs):\n    class Config:\n        ...\n\n    a()\n    config = Config.default()\n    for x in xs:\n        config.add(x)\n    return config\n",
    ),

    case(
        "accumulator: a name the file binds without a class or an import is a variable",
        "ZA3063",
        "Config = make()\n\n\ndef f(xs):\n    a()\n    config = Config.default()\n\n    for x in xs:\n        config.add(x)\n    return config\n",
    ),

    case(
        "accumulator: a loop that does not build the name",
        "ZA3063",
        "def f(xs):\n    a()\n    total = 0\n\n    for x in xs:\n        use(x)\n    return total\n",
    ),

    case(
        "accumulator: a comment keeps the blank line",
        "ZA3063",
        "def f(xs):\n    a()\n    total = 0\n\n    # sum\n    for x in xs:\n        total += x\n    return total\n",
    ),

    # ZA3023 separate-checked-stanzas
    case(
        "checked binding: a guarded binding below another statement",
        "ZA3023",
        "async def f(s, i):\n    service = Service(s)\n    cart = await service.get(i)\n    if cart is None:\n        return None\n    use(cart)\n",
        "async def f(s, i):\n    service = Service(s)\n\n    cart = await service.get(i)\n    if cart is None:\n        return None\n\n    use(cart)\n",
    ),

    case(
        "checked binding: a group of bindings the guard reads",
        "ZA3023",
        "def f():\n    log()\n    a = load()\n    b = load()\n    if a is None or b is None:\n        return\n    use(a, b)\n",
        "def f():\n    log()\n\n    a = load()\n    b = load()\n    if a is None or b is None:\n        return\n\n    use(a, b)\n",
    ),

    case(
        "checked binding: a binding the guard does not read stays above the group",
        "ZA3023",
        "def f():\n    a = load()\n    b = load()\n    cart = load()\n    if cart is None:\n        return\n    use(a, b)\n",
        "def f():\n    a = load()\n    b = load()\n\n    cart = load()\n    if cart is None:\n        return\n\n    use(a, b)\n",
    ),

    case(
        "checked binding: a narrowing assert",
        "ZA3024",
        "def f():\n    log()\n    event = find()\n    assert event is not None\n    use(event)\n",
        "def f():\n    log()\n\n    event = find()\n    assert event is not None\n    use(event)\n",
    ),

    case(
        "checked binding: an assert that leads a run of assertions checks nothing",
        "ZA3024",
        "def test_f():\n    log()\n    product = get()\n    assert product is not None\n    assert product.id == 1\n",
    ),

    case(
        "checked binding: a group that opens the body",
        "ZA3023",
        "def f(i):\n    cart = load(i)\n    if cart is None:\n        return\n    use(cart)\n",
        "def f(i):\n    cart = load(i)\n    if cart is None:\n        return\n\n    use(cart)\n",
    ),

    case(
        "checked binding: a guard that reads no binding above it",
        "ZA3023",
        "def f(i):\n    log()\n    cart = load(i)\n    if i is None:\n        return\n    use(cart)\n",
        "def f(i):\n    log()\n    cart = load(i)\n\n    if i is None:\n        return\n\n    use(cart)\n",
    ),

    case(
        "checked binding: a comment above the binding gets the blank line above it",
        "ZA3023",
        "def f(i):\n    log()\n    # the cart\n    cart = load(i)\n    if cart is None:\n        return\n    use(cart)\n",
        "def f(i):\n    log()\n\n    # the cart\n    cart = load(i)\n    if cart is None:\n        return\n\n    use(cart)\n",
    ),
]

# The relationship keepers win the gaps that the separating rules ask for.
CASES += [
    Case(
        "checked binding: with the keep rules and the run rules, the checked step stands on its own",
        ("ZA3023", "ZA3058", "ZA3057", "ZA3001", "ZA3002", "ZA3012", "ZA3055"),
        "async def f(s, i):\n    service = Service(s)\n    cart = await service.get(i)\n\n    if cart is None:\n        return None\n\n    if not cart.items:\n        raise E\n\n    use(cart)\n",
        "async def f(s, i):\n    service = Service(s)\n\n    cart = await service.get(i)\n    if cart is None:\n        return None\n    if not cart.items:\n        raise E\n\n    use(cart)\n",
    ),

    Case(
        "binding guard: wins over the multi-line rule and joins the guard chain below",
        ("ZA3058", "ZA3057", "ZA3001", "ZA3012"),
        "def f(i):\n    a()\n    cart = load(i)\n\n    if cart is None:\n        return\n\n    if not cart.items:\n        raise E\n\n    use(cart)\n",
        "def f(i):\n    a()\n\n    cart = load(i)\n    if cart is None:\n        return\n    if not cart.items:\n        raise E\n\n    use(cart)\n",
    ),

    Case(
        "binding jump: wins over the declaration run",
        ("ZA3059", "ZA3002"),
        "def f():\n    a = 1\n\n    b = load(a)\n\n    return b\n",
        "def f():\n    a = 1\n\n    b = load(a)\n    return b\n",
    ),

    Case(
        "binding jump: a binding that a kept run joins to the stanza above is not lone",
        ("ZA3059", "ZA3002", "ZA3013", "ZA3055"),
        "def f():\n    a = 1\n\n    b = load(a)\n\n    return b\n",
        "def f():\n    a = 1\n    b = load(a)\n\n    return b\n",
    ),

    Case(
        "binding assert: wins over the declaration run",
        ("ZA3060", "ZA3001", "ZA3002"),
        "def f():\n    a = publish(\n        1,\n    )\n\n    b = load(a)\n\n    assert b is not None\n\n    return b\n",
        "def f():\n    a = publish(\n        1,\n    )\n\n    b = load(a)\n    assert b is not None\n\n    return b\n",
    ),

    Case(
        "guard chain: wins over the multi-line rule and keeps the gap below the guards",
        ("ZA3057", "ZA3001", "ZA3012"),
        "def f(a, b):\n    if a is None:\n        raise ValueError\n\n    if b is None:\n        raise ValueError\n    use(a)\n    use(b)\n",
        "def f(a, b):\n    if a is None:\n        raise ValueError\n    if b is None:\n        raise ValueError\n\n    use(a)\n    use(b)\n",
    ),
]

# The `type` statement starts with Python 3.12, so the parser of an older one cannot read this case.
if sys.version_info >= (3, 12):
    CASES.append(
        case(
            "declarations: a type alias is a kind of its own",
            "ZA3002",
            "type A = int\ntype B = str\nc = 1\nd = 2\n",
            "type A = int\ntype B = str\n\nc = 1\nd = 2\n",
        )
    )


@pytest.mark.parametrize("item", CASES, ids=lambda item: item.id)
def test_rule_case(item: Case) -> None:
    check_case(item)


@pytest.mark.parametrize(
    "directive", ["# type: ignore", "# noqa", "# pragma: no cover", "# fmt: skip", "# yapf: disable"]
)
def test_a_tool_directive_leads_no_group_for_za3016(directive: str) -> None:
    text = f"a = 1\n{directive}\nb = 2\n"
    assert fix_with(text, "ZA3016") == text


@pytest.mark.parametrize(
    ("text", "line"),

    [
        ("# Copyright\n# noqa\nimport os\n", 3),
        ('# Copyright\n# noqa\n"""Doc."""\nx = 1\n', 3),
        ("# Copyright\n# pylint: disable-next=unused-import\nimport os\n", 3),
        ("# Copyright\nimport os\n", 2),
    ],
)
def test_the_file_header_reports_on_the_unit_below_it(text: str, line: int) -> None:
    assert findings_with(text, "ZA3022")[0].line == line


@pytest.mark.parametrize(
    "directive",

    [
        "# fmt: off",
        "# fmt:off",
        "# fmt: off # reason",
        "# fmt: off; reason",
        "# reason # fmt: off",
        "# fmt: off because",
        "# fmt: off # fmt: skip",
        "# yapf: disable",
        "# FMT: OFF",
        "# fmt:  off",
        "# x #fmt: off",
        "#fmt: off",
    ],
)
def test_the_fmt_region_reader_and_the_forward_directive_agree(directive: str) -> None:
    source = SourceFile(f"{directive}\nx = 1\n# fmt: on\n")
    assert bool(source.fmt_regions) == is_next_line_directive(directive)


def test_a_trailing_fmt_off_on_a_code_line_opens_no_region() -> None:
    assert SourceFile("x = 1  # fmt: off\ny = 2\n# fmt: on\n").fmt_regions == []
