"""Reads a Python file from its bytes: the text and the encoding to write it back with."""

from __future__ import annotations

import io
import tokenize

from dataclasses import dataclass


@dataclass(frozen=True)
class Document:
    """A file read as bytes: the text and the encoding to write it back with."""

    text: str
    encoding: str

    def encode(self, text: str) -> bytes:
        """Rejects a moved encoding declaration if Python would read the output as different text."""
        data = text.encode(self.encoding)
        if read_document(data).text != text:
            raise ValueError("The output encoding would change how Python reads the file.")

        return data


def read_document(data: bytes) -> Document:
    """Decodes a Python file the way the interpreter does, keeping its line endings."""
    # Python recognizes a lone carriage return as a line ending even in the encoding declaration.
    header = data.replace(b"\r\n", b"\n").replace(b"\r", b"\n")
    stream = io.BytesIO(header)

    # The interpreter reads the ASCII cookie from bytes. Only the surrounding comment may need the declared codec.
    def read_header() -> bytes:
        return stream.readline().decode("utf-8", "replace").encode("utf-8")

    # Python 3.14 also decodes the declaration's line here, so a codec that is not a text encoding fails in this call.
    try:
        encoding, _ = tokenize.detect_encoding(read_header)
        return Document(data.decode(encoding), encoding)
    except LookupError as error:
        raise ValueError(f"Invalid source encoding: {error}") from error
