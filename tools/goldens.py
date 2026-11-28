#!/usr/bin/env python3
"""Write the goldens a test run printed into sim/Core.Tests/Golden/.

A golden test (Goldens.Check, sim/Core.Tests/Goldens.cs) prints the text it worked out
whenever no golden is recorded or the text is not the golden's: base64 between a
`golden FILE begin BYTES SHA256` line and a `golden FILE end` line. This reads those
blocks back out of a log, checks each against its size and SHA-256, and writes it as
sim/Core.Tests/Golden/FILE. A log that holds none means every golden it ran matched.
The Godot game's tools/goldens.py, for this repository's logs.

A golden is one file for every platform (sim/Core.Tests/Golden/NAME.txt): what CI printed
and what this machine prints are the same text, or a platform has parted from the rest.

Usage:  tools/goldens.py --run ID     # a CI verify run's logs, fetched with gh: what CI worked out
        tools/goldens.py --log FILE   # a saved log (`make test-long > FILE`), - for stdin
"""

import base64
import hashlib
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
GOLDEN_DIR = ROOT / "sim" / "Core.Tests" / "Golden"

STAMP = re.compile(r"^\ufeff?\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d+)?Z ?(.*)$")
# A golden's file name is a plain NAME.txt: nothing that leaves the folder.
BEGIN = re.compile(r"golden ([a-z0-9_]+\.txt) begin (\d+) ([0-9a-f]{64})$")


def text_of(line: str) -> str:
    """A log line's own text: gh's job and step columns and its timestamp cut."""
    fields = line.rstrip("\r\n").split("\t", 2)
    text = fields[2] if len(fields) == 3 else line.rstrip("\r\n")
    stamped = STAMP.match(text)
    return (stamped.group(1) if stamped else text).strip()


def blocks(lines) -> dict[str, bytes]:
    found: dict[str, bytes] = {}
    name, size, digest, body = "", 0, "", []
    for raw in lines:
        text = text_of(raw)
        begin = BEGIN.search(text)
        if begin:
            name, size, digest, body = begin.group(1), int(begin.group(2)), begin.group(3), []
        elif name and text.endswith(f"golden {name} end"):
            data = base64.b64decode("".join(body))
            if len(data) != size or hashlib.sha256(data).hexdigest() != digest:
                sys.exit(f"goldens: {name} did not come through whole")
            if found.get(name, data) != data:
                sys.exit(f"goldens: two runs of {name} disagree: a determinism bug (D4)")
            found[name] = data
            name = ""
        elif name:
            body.append(text)
    return found


def main() -> None:
    args = sys.argv[1:]
    if len(args) == 2 and args[0] == "--run":
        log = subprocess.run(
            ["gh", "run", "view", args[1], "--log"], check=True, capture_output=True
        ).stdout.decode("utf-8", "replace")
        lines = log.splitlines()
    elif len(args) == 2 and args[0] == "--log":
        source = sys.stdin if args[1] == "-" else open(args[1], encoding="utf-8", errors="replace")
        lines = source.read().splitlines()
    else:
        sys.exit(__doc__)
    found = blocks(lines)
    GOLDEN_DIR.mkdir(parents=True, exist_ok=True)
    for name, data in sorted(found.items()):
        (GOLDEN_DIR / name).write_bytes(data)
        print(f"goldens: wrote {name} ({len(data)} bytes)")
    if not found:
        print("goldens: the log holds none: every golden it ran matched")


if __name__ == "__main__":
    main()
