#!/usr/bin/env python3
# AnyXboxSeries, by edupode: brings this repository up to date with our other repositories.
#   python .github/sync.py --engine DIR --engine-sha SHA --trainer DIR --trainer-sha SHA [--stats DIR]
# engine/  <- edupode/cold-project-vi, branch edupode (the edupode engine and Julia's Launcher)
# trainer/ <- edupode/Xbox-game-trainer, branch main (the F8 cheats and the save editor)
# docs/HARDWARE-STATS.md and docs/hardware-stats.json <- the players' hardware averages, and a summary in the README.
# Run by .github/workflows/sync.yml; standard library only.

import argparse
import os
import re
import shutil

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STATS_WORKFLOW = "https://github.com/felicienradio/cold-project-vi/blob/main/.github/workflows/hardware-stats.yml"


def replace_tree(src, dest):
    dest = os.path.join(ROOT, dest)
    if os.path.isdir(dest):
        shutil.rmtree(dest)
    shutil.copytree(src, dest, ignore=shutil.ignore_patterns(".git"))


def hardware_summary(md):
    """The README's part of the hardware page: the count, the two tables of averages, the first ten cards."""
    out = []
    count = re.search(r"^\*\*\d[\d,]* PCs\*\*.*$", md, re.M)
    if count:
        out.append(count.group(0))
        out.append("")
    tables = re.findall(r"(?:^\|.*\|\n)+", md, re.M)
    for t in tables[:2]:
        out.append(t.rstrip("\n"))
        out.append("")
    cards = next((t for t in tables if t.startswith("| Card |")), None)
    if cards:
        lines = cards.rstrip("\n").split("\n")
        out.append("\n".join(lines[:12]))
        out.append("")
    updated = re.search(r"last update (\d{4}-\d\d-\d\d)", md)
    out.append("The full page, with every card and maker: [docs/HARDWARE-STATS.md](docs/HARDWARE-STATS.md)"
               + (" (updated " + updated.group(1) + ")." if updated else "."))
    return "\n".join(out)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--engine", required=True)
    a.add_argument("--engine-sha", required=True)
    a.add_argument("--trainer", required=True)
    a.add_argument("--trainer-sha", required=True)
    a.add_argument("--stats", help="a newer docs folder with HARDWARE-STATS.md and hardware-stats.json (felicienradio's main)")
    o = a.parse_args()

    replace_tree(o.engine, "engine")
    replace_tree(o.trainer, "trainer")

    stats_dir = o.stats if o.stats and os.path.isfile(os.path.join(o.stats, "HARDWARE-STATS.md")) else os.path.join(ROOT, "engine", "docs")
    docs = os.path.join(ROOT, "docs")
    os.makedirs(docs, exist_ok=True)
    with open(os.path.join(stats_dir, "HARDWARE-STATS.md"), encoding="utf-8") as f:
        md = f.read()
    md = md.replace("](../.github/workflows/hardware-stats.yml)", "](" + STATS_WORKFLOW + ")")
    with open(os.path.join(docs, "HARDWARE-STATS.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(md)
    js = os.path.join(stats_dir, "hardware-stats.json")
    if os.path.isfile(js):
        shutil.copyfile(js, os.path.join(docs, "hardware-stats.json"))

    readme = os.path.join(ROOT, "README.md")
    with open(readme, encoding="utf-8") as f:
        text = f.read()
    text = re.sub(r"(<!-- hardware:start -->).*?(<!-- hardware:end -->)",
                  lambda m: m.group(1) + "\n" + hardware_summary(md) + "\n" + m.group(2), text, flags=re.S)
    with open(readme, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)

    with open(os.path.join(ROOT, "SOURCES.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# Where the folders come from\n\n"
                "Kept up to date by [.github/workflows/sync.yml](.github/workflows/sync.yml) every 3 hours. "
                "Change the code in its own repository, not here.\n\n"
                "| Folder | Repository | Branch | Commit |\n|---|---|---|---|\n"
                "| `engine/` | [edupode/cold-project-vi](https://github.com/edupode/cold-project-vi/tree/edupode) | edupode | "
                "[`" + o.engine_sha[:10] + "`](https://github.com/edupode/cold-project-vi/commit/" + o.engine_sha + ") |\n"
                "| `trainer/` | [edupode/Xbox-game-trainer](https://github.com/edupode/Xbox-game-trainer) | main | "
                "[`" + o.trainer_sha[:10] + "`](https://github.com/edupode/Xbox-game-trainer/commit/" + o.trainer_sha + ") |\n"
                "| `docs/HARDWARE-STATS.md` | the players' hardware averages from Julia's Launcher | | |\n"
                "| `Old/` | the AnyXboxSeries layer up to v0.5.0, legacy code kept for its history | | |\n")


if __name__ == "__main__":
    main()
