#!/usr/bin/env python3
# Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode. Checks that the old name is no longer shown:
# every line that still says "Xbox Game Trainer" outside a comment must also say "formerly".
#   python tests/rename.py        (exit code = lines found)
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLACES = ["launcher", "crates", "docs/index.html", "README.md", "README.pt.md", "build.cmd", ".github/workflows"]
COMMENT = re.compile(r"^\s*(//|#|rem\b|<!--)", re.I)


def files():
    for p in PLACES:
        full = os.path.join(ROOT, p)
        if os.path.isfile(full):
            yield full
        else:
            for d, _, names in os.walk(full):
                if "target" in d:
                    continue
                for n in names:
                    if n.endswith((".cs", ".rs", ".cmd", ".yml", ".html", ".md", ".toml")):
                        yield os.path.join(d, n)


found = 0
for f in files():
    with open(f, encoding="utf-8", errors="replace") as fh:
        for i, line in enumerate(fh, 1):
            if "Xbox Game Trainer" in line and "formerly" not in line.lower() and not COMMENT.match(line):
                print(f"{os.path.relpath(f, ROOT)}:{i}: {line.strip()[:120]}")
                found += 1
with open(os.path.join(ROOT, "build.cmd"), encoding="utf-8") as fh:
    if "JuliasTrainerModLoader.exe" not in fh.read():
        print("build.cmd: does not build JuliasTrainerModLoader.exe")
        found += 1
print(f"{found} place(s) still show the old name")
sys.exit(min(found, 100))
