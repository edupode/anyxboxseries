#!/usr/bin/env python3
"""The Linux package of a release (.github/workflows/release.yml): the Windows release's programs, play.sh, Julia's
Launcher for Linux (julia-launcher.py) and the guide, as VIctory-Linux-<version>.zip (no folder inside) and
VIctory-Linux-<version>.tar.gz (one folder inside), the scripts keeping their executable bit. linux/make-appimage.sh
makes the AppImage from the tar.gz.

What the Windows launcher knows is taken from it, not copied by hand:
- modes/*.env: `"Julia's Launcher.exe" --print-env <folder> --generic` on the release's runner, the settings each mode
  sets for a PC of no particular make, less the runner's folders and the choices that depend on a PC's card or on the
  launcher's own settings there (frame generation, DLSS, language);
- game-check.json: how the launcher checks a game folder (launcher/Setup.cs and Session.cs: the archives, the data
  folder's size, the executable's name), read from its source here; the Linux launcher shows counts, never names;
- credits.txt: the launcher's credits (Credits() in launcher/VIctoryLauncher.cs).

    python linux/make-package.py --dist dist --modes linux-modes --version 0.3.58 --out dist/VIctory-Linux-0.3.58.zip
"""
import argparse
import io
import json
import pathlib
import re
import sys
import tarfile
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
MODES = ["Recommended", "Fastest", "Sharp", "ModestPC", "UltraLow"]
# Folders of the PC the settings were made on, and choices that belong to its card or its launcher.ini.
DROP = re.compile(
    r"^VICTORY_(GAME_DIR|CACHE_DIR|DATA_DIR|MARK_SHOTS|SKIP_PIPELINES|WARMUP_\w+|STREAMLINE_DIR|DLSS\w*|FRAMEGEN\w*"
    r"|VI_FRAMEGEN\w*|FSR\w*|MENU_DLSS|MENU_FRAMEGEN|MENU_FG_TYPE|PANEL_FRAMEGEN|LANGUAGE)="
)
# What the launcher sets when nothing is chosen (Environment2).
NEUTRAL = ["VICTORY_MENU_DLSS=off", "VICTORY_MENU_FRAMEGEN=0", "VICTORY_MENU_FG_TYPE=auto", "VICTORY_PANEL_FRAMEGEN=OFF"]
EXECUTABLE = {"play.sh", "julia-launcher.py"}


def mode_text(path: pathlib.Path, name: str) -> str:
    keep = []
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        line = line.strip()
        if not line.startswith("VICTORY_") or DROP.match(line) or ":\\" in line:
            continue
        keep.append(line)
    keep = sorted(set(keep + NEUTRAL))
    head = [
        f"# {name}: the settings Julia's Launcher starts this mode with on a PC of no particular make",
        "# (--print-env --generic). play.sh --mode adds this PC's folders; your own VICTORY_* variables win.",
    ]
    return "\n".join(head + keep) + "\n"


def game_check() -> str:
    """launcher/Setup.cs's DumpArchives and DumpDataFiles, and Session.cs's executable pattern (GameExes)."""
    setup = (ROOT / "launcher" / "Setup.cs").read_text(encoding="utf-8")
    session = (ROOT / "launcher" / "Session.cs").read_text(encoding="utf-8")
    block = re.search(r"DumpArchives\s*=\s*\{(.*?)\};", setup, re.S)
    count = re.search(r"const int DumpDataFiles\s*=\s*(\d+);", setup)
    pattern = re.search(r'GetFiles\(dir,\s*"([^"]+)"\)', session)
    preferred = re.search(r'n\.Equals\("([^"]+)"', session)
    if not (block and count and pattern):
        raise SystemExit("game-check: the launcher's game folder check was not found in Setup.cs/Session.cs")
    archives = [a.replace("\\\\", "/") for a in re.findall(r'@?"([^"]+)"', block.group(1))]
    archives = [a.replace("\\", "/") for a in archives]
    return json.dumps({
        "archives": archives,
        "data_files": int(count.group(1)),
        "exe_pattern": pattern.group(1),
        "exe_preferred": preferred.group(1) if preferred else "",
    }, indent=1) + "\n"


def credits_text() -> str:
    """The lines of Credits() in launcher/VIctoryLauncher.cs."""
    src = (ROOT / "launcher" / "VIctoryLauncher.cs").read_text(encoding="utf-8")
    body = re.search(r"static IEnumerable<string> Credits\(\)\s*\{.*?new\[\]\s*\{(.*?)\};", src, re.S)
    if not body:
        raise SystemExit("credits: Credits() was not found in VIctoryLauncher.cs")
    return "\n".join(re.findall(r'"((?:[^"\\]|\\.)*)"', body.group(1))) + "\n"


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dist", required=True, help="the release's folder (victory.exe, Julia's Launcher.exe)")
    ap.add_argument("--modes", required=True, help="the folder --print-env --generic wrote")
    ap.add_argument("--version", required=True)
    ap.add_argument("--out", required=True, help="the zip; the tar.gz goes beside it")
    a = ap.parse_args()
    dist, modes = pathlib.Path(a.dist), pathlib.Path(a.modes)

    files = {  # name in the package: source
        "victory.exe": dist / "victory.exe",
        "Julia's Launcher.exe": dist / "Julia's Launcher.exe",
        "LICENSE": ROOT / "LICENSE",
        "LEGAL.md": ROOT / "LEGAL.md",
        "rt_off_hashes.txt": ROOT / "scripts" / "rt_off_hashes.txt",
        "icon.png": ROOT / "launcher" / "icon.png",
    }
    # The F8 cheats (Xbox Game Trainer's DLL by edupode), where the release workflow fetched it for the launcher.
    cheats = ROOT / "launcher" / "victory_cheats.dll"
    if cheats.is_file():
        files["victory_cheats.dll"] = cheats
    else:
        print("note: launcher/victory_cheats.dll is not here: the package has no F8 cheats", file=sys.stderr)
    missing = [str(p) for p in files.values() if not p.is_file()]
    texts = {
        "play.sh": (ROOT / "linux" / "play.sh").read_text(encoding="utf-8"),
        "julia-launcher.py": (ROOT / "linux" / "julia-launcher.py").read_text(encoding="utf-8"),
        # The guide sits beside LEGAL.md in the package, not one folder down.
        "README-Linux.md": (ROOT / "linux" / "README.md").read_text(encoding="utf-8").replace("](../LEGAL.md)", "](LEGAL.md)"),
        "game-check.json": game_check(),
        "credits.txt": credits_text(),
        "VERSION": a.version + "\n",
    }
    for m in MODES:
        for v in ("1", "2"):
            src = modes / f"{m}-v{v}.env"
            if not src.is_file():
                missing.append(str(src))
                continue
            texts[f"modes/{m}-v{v}.env"] = mode_text(src, f"{m}, version {v}")
    if missing:
        print("missing: " + ", ".join(missing), file=sys.stderr)
        return 1
    entries = [(name, text.replace("\r\n", "\n").encode("utf-8")) for name, text in texts.items()]
    entries += [(name, src.read_bytes()) for name, src in files.items()]

    out = pathlib.Path(a.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        for name, data in entries:
            info = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
            info.create_system = 3  # Unix, so the modes below are read
            info.external_attr = ((0o100755 if name in EXECUTABLE else 0o100644) & 0xFFFF) << 16
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, data)
    tgz = out.with_name(out.name[: -len(".zip")] + ".tar.gz") if out.name.endswith(".zip") else out.with_suffix(".tar.gz")
    top = tgz.name[: -len(".tar.gz")]
    with tarfile.open(tgz, "w:gz") as tar:
        for name, data in entries:
            info = tarfile.TarInfo(f"{top}/{name}")
            info.size, info.mode, info.mtime = len(data), 0o755 if name in EXECUTABLE else 0o644, 1767225600
            tar.addfile(info, io.BytesIO(data))
    print(f"{out}: {out.stat().st_size} bytes; {tgz}: {tgz.stat().st_size} bytes; version {a.version}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
