"""Stanza for Python: rules that lay out the blank lines of Python code and name the arguments of its calls."""

__version__ = "1.0.0rc1"

from nickelony_stanza.analysis.projects import Projects
from nickelony_stanza.config import Config, ConfigError
from nickelony_stanza.engine import Finding, FixError, FixResult, fix, lint
from nickelony_stanza.options import Options

__all__ = [
    "Config",
    "ConfigError",
    "Finding",
    "FixError",
    "FixResult",
    "Options",
    "Projects",
    "__version__",
    "fix",
    "lint",
]
