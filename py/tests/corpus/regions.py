"""A module that groups its code in regions, which the rules that write beside a marker must leave settled."""

import os
import sys

# region Constants
LIMIT = 10
NAME = "catalog"
# endregion Constants
DEFAULT = None


# region Models
class Entry:
    """One entry."""
    # region Fields
    name = ""
    size = 0
    # endregion Fields
    flag = False

    # The entries are added one by one.
    # region Writing
    def add(self, other):
        self.size += other.size
        # region Totals
        total = self.size
        # endregion Totals
        return total
    # endregion Writing


# endregion Models


def load(paths):
    # region Setup
    found = []
    seen = set()
    # endregion Setup
    for path in paths:
        if path in seen:
            continue
        # region Read
        text = open(path).read()
        found.append(text)
        # endregion Read
    # region Result
    result = len(found)
    # endregion Result
    return result


def classify(entry):
    match entry.size:
        case 0:
            # region Empty entry
            label = "empty"
            # endregion Empty entry
            return label
        case _:
            return "filled"


def report():
    #region Output
    print(sys.argv)
    print(os.sep)
    #endregion Output
    return True


def drain(items):
    for item in items:
        use(item)
        # region Tail
        use(item)
        # endregion Tail
    done = 1
    # region Fallback
    if done:
        use(done)
    # endregion Fallback
    if items:
        use(items)
    return done


if TYPE_CHECKING:
    # region Typing
    import typing
    # endregion Typing
if sys.argv:
    # region Argv
    ARGV = sys.argv
    # endregion Argv
x = 1


def documented():
    """Doc."""
    # region Body
    value = 1
    # endregion Body
    return value


def trailing():
    # region Last
    value = 1
    # endregion Last


# region Unmatched
UNMATCHED = 1
# endregion Unmatched
# endregion Stray
TAIL = 2
TEXT = """
# region Inside a string
"""
