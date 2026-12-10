#!/usr/bin/env python3
# Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode. Checks the Discord announcement the release
# workflows post (.github/announce.ps1 -DryRun prints the request instead of sending it): under 2000 characters,
# and it pings no one.
#   python tests/announce.py        (exit code = failures)
import json
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPT = os.path.join(ROOT, ".github", "announce.ps1")
fails = 0


def run(text):
    env = dict(os.environ, DISCORD_WEBHOOK="")
    out = subprocess.run(["pwsh", "-NoProfile", "-File", SCRIPT, "-Text", text, "-DryRun"], capture_output=True, text=True, encoding="utf-8", env=env)
    return out.returncode, out.stdout


def check(ok, what):
    global fails
    print(("  ok    " if ok else "  FAIL  ") + what)
    fails += 0 if ok else 1


code, out = run("Julia's Trainer Mod Loader v1.7.0 @everyone @here")
body = json.loads(out) if code == 0 and out.strip().startswith("{") else {}
check(body.get("allowed_mentions") == {"parse": []}, "allowed_mentions is empty: nobody is pinged")
check("@everyone" not in body.get("content", "@everyone") and "@here" not in body.get("content", "@here"), "@everyone and @here are taken out of the text")
code, out = run("x" * 3000)
body = json.loads(out) if code == 0 and out.strip().startswith("{") else {}
check(0 < len(body.get("content", "")) <= 2000, "a long text is cut under Discord's 2000 characters")
check(run("")[0] != 0, "an empty text is refused")
# The written texts the workflows post, with the release link added (about 70 characters): whole, and nobody pinged.
for name in ("ANNOUNCEMENT.md", "MODS-BATCH.md"):
    path = os.path.join(ROOT, "docs", name)
    if os.path.exists(path):
        text = open(path, encoding="utf-8").read().strip()
        check(len(text) + 80 <= 1990, f"docs/{name} fits in one Discord post ({len(text)} characters)")
        check("@everyone" not in text and "@here" not in text, f"docs/{name} pings no one")
print("all good" if fails == 0 else f"{fails} failed")
sys.exit(fails)
