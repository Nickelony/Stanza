"""Writes a file through a flushed temporary file beside it, so a failure never leaves the file half written."""

from __future__ import annotations

import contextlib
import os
import shutil
import tempfile

from dataclasses import dataclass
from pathlib import Path

# The extension of the temporary file a killed write leaves, which no scan reads because it is not `.py`.
TEMPORARY_SUFFIX = ".stanza-tmp"

# The characters of the file name a temporary name keeps, so a name at the limit still fits.
MAX_NAME_START = 32


@dataclass(frozen=True)
class FileSnapshot:
    """The resolved destination and the identity and bytes of the same open file."""

    path: Path
    target: Path
    identity: os.stat_result
    data: bytes

    @classmethod
    def read(cls, path: Path) -> FileSnapshot:
        target = Path(os.path.realpath(path, strict=True))

        with target.open("rb") as stream:
            return cls(path, target, os.fstat(stream.fileno()), stream.read())

    def matches(self) -> bool:
        """Checks the destination before and after reading, since a save can replace it during the read."""
        if not os.path.samestat(self.identity, self.target.lstat()):
            return False

        with self.target.open("rb") as stream:
            if stream.read(len(self.data) + 1) != self.data:
                return False

        return Path(os.path.realpath(self.path, strict=True)) == self.target and os.path.samestat(
            self.identity, self.target.lstat()
        )


def _require_writable(target: Path) -> None:
    if not os.access(target, os.W_OK):
        raise PermissionError("the file is read-only, so it was left alone.")


def write_atomically(original: FileSnapshot, data: bytes) -> None:
    """
    Replaces a file with the bytes, keeping its mode, and writes through a link to the file it points at.

    A read-only file is refused, because that is the author's mark that it stays as it is.
    The file is untouched or replaced whole, and a failure removes the temporary file.
    """
    target = original.target
    _require_writable(target)

    descriptor, name = tempfile.mkstemp(
        dir=target.parent, prefix=f"{target.name[:MAX_NAME_START]}.", suffix=TEMPORARY_SUFFIX
    )

    temporary = Path(name)

    try:
        with os.fdopen(descriptor, "wb") as stream:
            stream.write(data)
            stream.flush()
            os.fsync(stream.fileno())

        # Windows copies only the read-only flag, which would prevent cleanup if the write failed.
        if os.name != "nt":
            with contextlib.suppress(OSError):
                shutil.copymode(target, temporary)

        _require_writable(target)

        if not original.matches():
            raise OSError("the file changed since it was read, so it was left alone.")

        os.replace(temporary, target)
    except BaseException:
        with contextlib.suppress(OSError):
            temporary.unlink()

        raise
