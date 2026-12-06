"""docs/HARDWARE-STATS.md from the averages the hardware database gives (hardware-stats.yml).

    python3 scripts/hardware-stats.py docs/hardware-stats.json docs/HARDWARE-STATS.md
"""
import json
import sys


def table(rows, columns):
    if not rows:
        return "_none yet_\n"
    head = "| " + " | ".join(title for title, _ in columns) + " |\n"
    line = "|" + "|".join("---" for _ in columns) + "|\n"
    body = "".join("| " + " | ".join(str(r.get(key, "")) for _, key in columns) + " |\n" for r in rows)
    return head + line + body


def fps_line(f, what="PCs measured"):
    if not f or not f.get("fps_median"):
        return "_Not enough measured games yet._\n"
    line = f"**{f['fps_pcs']} {what}**: {f['fps_median']} FPS median"
    if f.get("fps_top25"):
        line += f", {f['fps_top25']} for the fastest quarter"
    line += f", {f['fps_low']} in the slowest 5 %"
    if f.get("fps_shown") and f["fps_shown"] > f["fps_median"]:
        line += f"; about **{f['fps_shown']} FPS on the screen** with the frame generation each PC played with"
    line += ".\n"
    at = f.get("fps_at_least")
    if at:
        share = lambda k: at.get(str(k), at.get(k, ""))
        line += ("\n| The game's own FPS | 10 or more | 15 or more | 20 or more | 30 or more |\n|---|---|---|---|---|\n"
                 f"| Share of these PCs | {share(10)}% | {share(15)}% | {share(20)}% | {share(30)}% |\n")
    return line


def main_fps(f):
    """The headline: PCs with Resizable BAR given to the game and a recent launcher, the game's own FPS (base)
    and what the screen shows with frame generation, side by side."""
    if not f or not f.get("fps_median"):
        return ""
    at = f.get("fps_at_least") or {}
    share = lambda k: at.get(str(k), at.get(k, ""))
    fg = (f"{f['fg_shown']} FPS on the screen ({f['fg_base']} FPS base, {f['fg_pcs']} PCs that played with it)"
          if f.get("fg_shown") else "not enough PCs played with it yet")
    return (f"\n### PCs with Resizable BAR on (launcher 0.3.50 or later): {f['fps_pcs']} PCs\n\n"
            "| | FPS |\n|---|---|\n"
            f"| **Base** (the game's own frames), median | **{f['fps_median']}** |\n"
            f"| Base, the fastest quarter | {f.get('fps_top25', '')} |\n"
            f"| Base, the slowest 5 % of each game | {f['fps_low']} |\n"
            f"| **With frame generation**, median | **{fg}** |\n\n"
            "| Base FPS | 10 or more | 15 or more | 20 or more | 30 or more |\n|---|---|---|---|---|\n"
            f"| Share of these PCs | {share(10)}% | {share(15)}% | {share(20)}% | {share(30)}% |\n\n"
            "The figures below count every PC, with Resizable BAR or without.\n\n")


def fps_lines(s):
    """Recent launchers first (older engines were slower and their last games still count), then all."""
    out = main_fps(s.get("fps_main"))
    if (s.get("fps_recent") or {}).get("fps_median"):
        out += fps_line(s["fps_recent"], "PCs measured with launcher 0.3.50 or later") + "\n"
    return out + fps_line(s.get("fps"), "PCs measured since 0.3.21 (older, slower engines included)")


def with_shown(rows):
    """Each frame generation row with about the frames on the screen: the game's FPS times its multiplier (2X, 4X)."""
    import re
    out = []
    for r in rows:
        r = dict(r)
        m = re.search(r"(\d+)\s*X", str(r.get("name", "")), re.I)
        if r.get("fps_median") and m:
            r["fps_shown"] = round(r["fps_median"] * int(m.group(1)), 1)
        elif r.get("fps_median"):
            r["fps_shown"] = r["fps_median"]
        out.append(r)
    return out


def rebar_line(r):
    """FPS of the PCs with Resizable BAR given to the game and of those without, side by side."""
    if not r:
        return ""
    on, off = r.get("on") or {}, r.get("off") or {}
    part = lambda f, what: f"{f['fps_median']} FPS median ({f['fps_pcs']} PCs) {what}" if f.get("fps_median") else f"not enough PCs {what}"
    return (f"\n**With Resizable BAR for the game: {part(on, 'with it')}; {part(off, 'without it')}.** "
            "Setup in Julia's Launcher turns it on in NVIDIA's driver; the BIOS side is the player's (the launcher's guide shows how).\n")


def main(source, target):
    with open(source, encoding="utf-8") as f:
        s = json.load(f)
    a, p = s["average"], s["percent"]
    text = f"""# Players' hardware

The hardware of the PCs whose players turned **Hardware sharing** on in Julia's Launcher: averages only
(groups of fewer than 3 PCs are folded into "other"). Updated every 6 hours by
[hardware-stats.yml](https://github.com/felicienradio/cold-project-vi/blob/main/.github/workflows/hardware-stats.yml); last update {s["updated"]}.

**{s["pcs"]} PCs** ({s["active_30_days"]} seen in the last 30 days).

| Average | |
|---|---|
| RAM | {a["ram_gb"]} GB |
| Video memory | {a["vram_gb"]} GB |
| Processor threads | {a["cpu_threads"]} |

| Share of PCs | |
|---|---|
| Resizable BAR on in the BIOS | {p["rebar_in_bios"]}% |
| Resizable BAR given to the game (D3D12) | {p["rebar_for_the_game"]}% |
| Laptops | {p["laptops"]}% |
| System disk is an SSD | {p["ssd"]}% |
| 16 GB of RAM or less | {p["ram_16_gb_or_less"]}% |
| 8 GB of video memory or less | {p["vram_8_gb_or_less"]}% |

## Graphics card makers

{table(s["gpu_vendors"], [("Maker", "name"), ("PCs", "pcs")])}
## Graphics cards

FPS medians with and without Resizable BAR for the game apart: the PCs without it pulled a card's figure down.

{table(s["gpus"], [("Card", "name"), ("PCs", "pcs"), ("Video memory (GB)", "vram_gb"), ("FPS median, ReBAR on", "fps_rebar_on"), ("PCs", "fps_rebar_on_pcs"), ("FPS median, ReBAR off", "fps_rebar_off"), ("PCs", "fps_rebar_off_pcs"), ("FPS median, all", "fps_median"), ("FPS slowest 5 %", "fps_low"), ("Resizable BAR for the game (%)", "rebar_percent")])}
## FPS

Measured by the players' own launchers (0.3.21 and later, with sharing on): each PC's last game of 3 minutes or more,
the first 90 seconds left out; a median of the PCs' medians, for groups of 3 PCs or more.
{fps_lines(s)}{rebar_line(s.get("fps_rebar"))}
{table(s.get("fps_presets", []), [("Preset", "name"), ("PCs measured", "fps_pcs"), ("FPS median", "fps_median"), ("FPS slowest 5 %", "fps_low")])}
### By card series

{table(s.get("fps_series", []), [("Series", "name"), ("PCs measured", "fps_pcs"), ("FPS median, ReBAR on", "fps_rebar_on"), ("PCs", "fps_rebar_on_pcs"), ("FPS median, ReBAR off", "fps_rebar_off"), ("PCs", "fps_rebar_off_pcs"), ("FPS median, all", "fps_median")])}
### By frame generation

The FPS measured is the game's own frames; frame generation adds 1 to 3 more for each, so the screen shows about the
game's FPS times the multiplier (the last column). Generated frames look smoother but do not make the game react sooner.

{table(with_shown(s.get("fps_framegen", [])), [("Frame generation", "name"), ("PCs measured", "fps_pcs"), ("Game's FPS median", "fps_median"), ("FPS slowest 5 %", "fps_low"), ("On the screen (about)", "fps_shown")])}
## Processors

{table(s["cpus"], [("Processor", "name"), ("PCs", "pcs"), ("Threads", "threads")])}
## RAM

{table(s["ram_gb"], [("GB", "name"), ("PCs", "pcs")])}
## Windows

{table(s["windows"], [("Version", "name"), ("PCs", "pcs")])}"""
    with open(target, "w", encoding="utf-8") as f:
        f.write(text)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
