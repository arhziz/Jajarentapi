#!/usr/bin/env python3
"""Load single-line systemd-style KEY=value configuration without shell execution."""
import os
from pathlib import Path
import re
import sys


def load(path):
    values = {}
    for number, line in enumerate(Path(path).read_text().splitlines(), 1):
        line = line.strip()
        if not line or line.startswith(("#", ";")):
            continue
        key, separator, value = line.partition("=")
        key = key.strip()
        if not separator or not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", key):
            raise ValueError(f"Invalid environment assignment at line {number}")
        value = value.strip()
        if value.startswith(("'", '\"')):
            if len(value) < 2 or value[-1] != value[0]:
                raise ValueError(f"Unclosed quoted value at line {number}")
            value = value[1:-1]
        values[key] = value
    return values


if __name__ == "__main__":
    if len(sys.argv) < 3:
        raise SystemExit("Usage: run-with-env.py ENV_FILE COMMAND [ARG...]")
    environment = os.environ.copy()
    environment.update(load(sys.argv[1]))
    environment["ASPNETCORE_ENVIRONMENT"] = "Production"
    environment["DataProtection__KeyPath"] = os.environ["DATA_PROTECTION_PATH"]
    os.execvpe(sys.argv[2], sys.argv[2:], environment)
