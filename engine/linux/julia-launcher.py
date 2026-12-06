#!/usr/bin/env python3
"""Julia's Launcher for Linux, by edupode: a native window for the Linux package (no Wine for the window itself).

The Windows launcher's window does not draw under Wine Mono, so on Linux this one picks the game folder, the mode and
the Play page's choices, and starts the game through play.sh (Proton or Wine). It reuses what the Windows launcher
knows instead of copying it: the modes' settings are the ones `Julia's Launcher.exe --print-env` makes (the package's
modes/, or made in the prefix), the game folder check and the credits are generated from the launcher's C# source
when the package is built (linux/make-package.py), and play.sh applies the choices as Environment2 does.

Python 3.8+ with Tkinter; without Tkinter (some Steam Deck images) it falls back to zenity dialogs.
GPL-3.0-or-later, like the rest of the repository.
"""
import fnmatch
import json
import os
import queue
import re
import shlex
import shutil
import signal
import subprocess
import sys
import threading
import webbrowser
from pathlib import Path

HERE = Path(__file__).resolve().parent
DISCORD = "https://discord.gg/gtaport"
REPO = "https://github.com/edupode/cold-project-vi"
CONFIG = Path(os.environ.get("XDG_CONFIG_HOME") or Path.home() / ".config") / "victory-linux" / "launcher.json"
DATA = Path(os.environ.get("VI_LINUX_HOME") or Path(os.environ.get("XDG_DATA_HOME") or Path.home() / ".local/share") / "victory-linux")
ANSI = re.compile(r"\x1b\[[0-9;]*m")

MODES = ["Recommended", "Fastest", "Sharp", "ModestPC", "UltraLow", "Custom"]
OUTPUTS = ["", "720p", "1080p", "1440p", "2160p"]
FRAMEGENS = ["off", "vi2", "vi3", "vi4", "smooth"]
# Custom: the world's resolution, texture size and frame cap, as the Windows launcher's Custom page offers them.
SCALES = ["1.0", "0.85", "0.75", "0.6666667", "0.6", "0.5", "0.45", "0.4", "0.35"]
TEXTURES = ["", "2048", "1024", "512", "256"]
FPSES = ["", "30", "40", "45", "60", "120", "1000"]
# What the engine sets by itself under Wine (crates/victory-gpu/src/wine.rs): not taken from Custom.
WINE_FORCED = {"VICTORY_THIN", "VICTORY_JOIN_PARTS", "VICTORY_UPLOAD_AHEAD", "VICTORY_UNDER_WIDE", "VICTORY_PIPELINE_WAIT_MS",
               "VICTORY_FAULT_UNLOCKED", "VICTORY_PORT_CONSTANTS", "VICTORY_SAFE_COPY", "VICTORY_CARD_STEPS"}
KEY = re.compile(r"^VICTORY_[A-Z0-9_]+$")

# ------------------------------------------------------------------------------------------------ texts
TEXTS = {
    "en": {
        "title": "Julia's Launcher for Linux", "by": "by edupode", "game": "Game folder", "browse": "Browse...",
        "mode": "Mode", "version": "Version", "v1": "1", "v2": "2 (smoother)", "output": "Output size",
        "output_": "as the mode", "fg": "Frame generation", "cheats": "F8 cheats (Xbox Game Trainer by edupode)",
        "console": "Console profile", "runner": "Proton / Wine", "auto": "Automatic", "other": "Other...",
        "mango": "MangoHud overlay", "gamescope": "gamescope arguments", "play": "PLAY", "stop": "Stop",
        "check": "Check this PC", "logs": "Open logs", "discord": "Discord", "credits": "Credits",
        "custom": "Custom", "base": "Starts from", "scale": "World resolution", "tex": "Largest texture",
        "fps": "Frame cap", "game_": "the game's", "extra": "More switches (VICTORY_NAME=value, one a line)",
        "own": "your own legally obtained copy of the game", "nofolder": "Choose your game folder first.",
        "exe_ok": "Game executable found.", "exe_no": "No game executable in this folder.",
        "exe_bad": "The game executable is not a Windows program (a download that stopped?).",
        "arch": "{0} of the game's {1} archives are missing.", "data": "Its data folder holds {0} of {1} files.",
        "complete": "The folder looks complete.", "running": "The game is running...", "ended": "The game ended (code {0}).",
        "forced": "{0} is set by the engine under Wine: left out.", "badline": "Not a switch, left out: {0}",
        "fg_off": "Off", "fg_vi2": "VIctory 2X", "fg_vi3": "VIctory 3X", "fg_vi4": "VIctory 4X",
        "fg_smooth": "NVIDIA Smooth Motion (Linux driver, RTX 40/50)",
        "m_Recommended": "Recommended · 720p shown at 1080p, balanced", "m_Fastest": "Fastest · 540p, the most FPS",
        "m_Sharp": "Sharp · 1080p, 12 GB+ cards", "m_ModestPC": "Modest PC · 540p, 6-8 GB cards, 16 GB RAM",
        "m_UltraLow": "Ultra Low · 540p, the least memory, Steam Deck", "m_Custom": "Custom · your own values",
        "noplay": "play.sh was not found beside this launcher: unpack the whole Linux package.",
        "credits_head": "Julia's Launcher is edupode's remake, built on the work of:",
        "notk": "Tkinter is not installed and neither is zenity. Install python3-tk (or tk), or use ./play.sh --mode.",
        "menu": "What now?", "set": "Settings saved.",
    },
    "pt": {
        "title": "Julia's Launcher para Linux", "by": "por edupode", "game": "Pasta do jogo", "browse": "Procurar...",
        "mode": "Modo", "version": "Versao", "v1": "1", "v2": "2 (mais suave)", "output": "Tamanho de saida",
        "output_": "como o modo", "fg": "Geracao de frames", "cheats": "Cheats do F8 (Xbox Game Trainer do edupode)",
        "console": "Perfil da consola", "runner": "Proton / Wine", "auto": "Automatico", "other": "Outro...",
        "mango": "Overlay do MangoHud", "gamescope": "Argumentos do gamescope", "play": "JOGAR", "stop": "Parar",
        "check": "Verificar este PC", "logs": "Abrir logs", "discord": "Discord", "credits": "Creditos",
        "custom": "Personalizado", "base": "Parte de", "scale": "Resolucao do mundo", "tex": "Textura maior",
        "fps": "Limite de FPS", "game_": "o do jogo", "extra": "Mais interruptores (VICTORY_NOME=valor, um por linha)",
        "own": "a tua propria copia do jogo, obtida legalmente", "nofolder": "Escolhe primeiro a pasta do jogo.",
        "exe_ok": "Executavel do jogo encontrado.", "exe_no": "Nao ha executavel do jogo nesta pasta.",
        "exe_bad": "O executavel do jogo nao e um programa do Windows (um download que parou?).",
        "arch": "Faltam {0} dos {1} arquivos do jogo.", "data": "A pasta data tem {0} de {1} ficheiros.",
        "complete": "A pasta parece completa.", "running": "O jogo esta a correr...", "ended": "O jogo terminou (codigo {0}).",
        "forced": "{0} e posto pelo motor no Wine: fica de fora.", "badline": "Nao e um interruptor, fica de fora: {0}",
        "fg_off": "Desligada", "fg_vi2": "VIctory 2X", "fg_vi3": "VIctory 3X", "fg_vi4": "VIctory 4X",
        "fg_smooth": "NVIDIA Smooth Motion (driver Linux, RTX 40/50)",
        "m_Recommended": "Recomendado · 720p mostrado a 1080p, equilibrado", "m_Fastest": "Mais rapido · 540p, mais FPS",
        "m_Sharp": "Nitido · 1080p, placas 12 GB+", "m_ModestPC": "PC modesto · 540p, placas 6-8 GB, 16 GB RAM",
        "m_UltraLow": "Ultra baixo · 540p, menos memoria, Steam Deck", "m_Custom": "Personalizado · os teus valores",
        "noplay": "O play.sh nao esta ao lado deste launcher: extrai o pacote Linux inteiro.",
        "credits_head": "O Julia's Launcher e o remake do edupode, feito com o trabalho de:",
        "notk": "Nem o Tkinter nem o zenity estao instalados. Instala o python3-tk (ou tk), ou usa ./play.sh --mode.",
        "menu": "E agora?", "set": "Definicoes guardadas.",
    },
    "fr": {
        "title": "Julia's Launcher pour Linux", "by": "par edupode", "game": "Dossier du jeu", "browse": "Parcourir...",
        "mode": "Mode", "version": "Version", "v1": "1", "v2": "2 (plus fluide)", "output": "Taille de sortie",
        "output_": "comme le mode", "fg": "Génération d'images", "cheats": "Triche F8 (Xbox Game Trainer d'edupode)",
        "console": "Profil de console", "runner": "Proton / Wine", "auto": "Automatique", "other": "Autre...",
        "mango": "Overlay MangoHud", "gamescope": "Arguments de gamescope", "play": "JOUER", "stop": "Arrêter",
        "check": "Vérifier ce PC", "logs": "Ouvrir les logs", "discord": "Discord", "credits": "Crédits",
        "custom": "Personnalisé", "base": "Part de", "scale": "Résolution du monde", "tex": "Plus grande texture",
        "fps": "Limite d'images", "game_": "celle du jeu", "extra": "Autres interrupteurs (VICTORY_NOM=valeur, un par ligne)",
        "own": "ta propre copie du jeu, obtenue légalement", "nofolder": "Choisis d'abord le dossier du jeu.",
        "exe_ok": "Exécutable du jeu trouvé.", "exe_no": "Pas d'exécutable du jeu dans ce dossier.",
        "exe_bad": "L'exécutable du jeu n'est pas un programme Windows (un téléchargement interrompu ?).",
        "arch": "Il manque {0} des {1} archives du jeu.", "data": "Son dossier data a {0} fichiers sur {1}.",
        "complete": "Le dossier semble complet.", "running": "Le jeu tourne...", "ended": "Le jeu s'est terminé (code {0}).",
        "forced": "{0} est mis par le moteur sous Wine : laissé de côté.", "badline": "Pas un interrupteur, laissé de côté : {0}",
        "fg_off": "Désactivée", "fg_vi2": "VIctory 2X", "fg_vi3": "VIctory 3X", "fg_vi4": "VIctory 4X",
        "fg_smooth": "NVIDIA Smooth Motion (pilote Linux, RTX 40/50)",
        "m_Recommended": "Recommandé · 720p affiché en 1080p, équilibré", "m_Fastest": "Le plus rapide · 540p, le plus de FPS",
        "m_Sharp": "Net · 1080p, cartes 12 Go+", "m_ModestPC": "PC modeste · 540p, cartes 6-8 Go, 16 Go de RAM",
        "m_UltraLow": "Ultra bas · 540p, le moins de mémoire, Steam Deck", "m_Custom": "Personnalisé · tes valeurs",
        "noplay": "play.sh n'est pas à côté de ce launcher : extrais tout le paquet Linux.",
        "credits_head": "Julia's Launcher est le remake d'edupode, fait avec le travail de :",
        "notk": "Ni Tkinter ni zenity ne sont installés. Installe python3-tk (ou tk), ou utilise ./play.sh --mode.",
        "menu": "Et maintenant ?", "set": "Réglages enregistrés.",
    },
}
LANG = next((code for code in ("pt", "fr") if (os.environ.get("LANG") or "").lower().startswith(code)), "en")


def t(key, *args):
    text = TEXTS[LANG].get(key) or TEXTS["en"][key]
    return text.format(*args) if args else text


# ------------------------------------------------------------------------------------------------ files beside us
def play_script():
    for p in (HERE / "play.sh", HERE.parent / "play.sh", HERE.parent / "linux" / "play.sh"):
        if p.is_file():
            return p
    return None


def version():
    for p in (HERE / "VERSION", HERE.parent / "VERSION"):
        if p.is_file():
            return p.read_text(encoding="utf-8").strip()
    return "dev"


def credits():
    """The Windows launcher's credits (Credits() in launcher/VIctoryLauncher.cs), written into credits.txt at build."""
    for p in (HERE / "credits.txt", HERE.parent / "credits.txt"):
        if p.is_file():
            return [line.rstrip() for line in p.read_text(encoding="utf-8").splitlines() if line.strip()]
    return ["   •  VIctory (Marvisak) — the Xbox Series emulator: github.com/Marvisak/VIctory"]


def game_rules():
    """How the Windows launcher checks a game folder (Setup.cs), generated into game-check.json at build."""
    for p in (HERE / "game-check.json", HERE.parent / "game-check.json"):
        if p.is_file():
            try:
                return json.loads(p.read_text(encoding="utf-8"))
            except ValueError:
                pass
    return {}


def is_deck():
    try:
        return Path("/sys/devices/virtual/dmi/id/board_vendor").read_text().strip() == "Valve"
    except OSError:
        return False


# ------------------------------------------------------------------------------------------------ the game folder
def find_exe(folder, rules):
    """The game's executable in a folder: the launcher's name pattern first (its preferred name before the others),
    else the largest .exe at the folder's top."""
    try:
        exes = [p for p in Path(folder).iterdir() if p.is_file() and p.suffix.lower() == ".exe"]
    except OSError:
        return None
    pattern, preferred = rules.get("exe_pattern"), (rules.get("exe_preferred") or "").lower()
    if pattern:
        named = sorted((p for p in exes if fnmatch.fnmatch(p.name.lower(), pattern.lower())),
                       key=lambda p: (p.name.lower() != preferred, p.name.lower()))
        if named:
            return named[0]
    return max(exes, key=lambda p: p.stat().st_size, default=None)


def check_folder(folder, rules):
    """(executable or None, lines to show, complete). Says how many files are missing, never which (no names shown)."""
    if not folder or not Path(folder).is_dir():
        return None, [t("nofolder")], False
    exe = find_exe(folder, rules)
    if exe is None:
        return None, [t("exe_no")], False
    lines, ok = [t("exe_ok")], True
    try:
        with open(exe, "rb") as f:
            if f.read(2) != b"MZ":
                lines.append(t("exe_bad"))
                ok = False
    except OSError:
        pass
    archives = rules.get("archives") or []
    if archives:
        missing = sum(1 for a in archives if not (Path(folder) / a.replace("\\", "/")).is_file())
        if missing:
            lines.append(t("arch", missing, len(archives)))
            ok = False
    need = rules.get("data_files") or 0
    if need:
        data = Path(folder) / "data"
        have = 0
        if data.is_dir():
            for _root, _dirs, files in os.walk(data):
                have += len(files)
                if have >= need:
                    break
        if have < need:
            lines.append(t("data", have, need))
            ok = False
    if ok:
        lines.append(t("complete"))
    return exe, lines, ok


# ------------------------------------------------------------------------------------------------ settings
DEFAULTS = {"game": "", "mode": "UltraLow" if is_deck() else "Recommended", "version": "2", "output": "", "framegen": "off",
            "cheats": True, "console": "series-s", "runner": "", "mangohud": False, "gamescope": "",
            "custom_base": "Recommended", "custom_scale": "0.6666667", "custom_tex": "", "custom_fps": "", "custom_extra": ""}


def load_settings():
    s = dict(DEFAULTS)
    try:
        s.update(json.loads(CONFIG.read_text(encoding="utf-8")))
    except (OSError, ValueError):
        pass
    return s


def save_settings(s):
    CONFIG.parent.mkdir(parents=True, exist_ok=True)
    CONFIG.write_text(json.dumps(s, indent=2), encoding="utf-8")


def custom_env(s, notes):
    """Custom's values as VICTORY_* variables over the base mode (play.sh keeps the environment's over the mode's)."""
    env = {}
    if s["custom_scale"] and s["custom_scale"] != "1.0":
        env["VICTORY_RENDER_SCALE"] = s["custom_scale"]
        env["VICTORY_OWN_UPSCALER"] = "1"
    if s["custom_tex"]:
        env["VICTORY_TEXTURE_MAX"] = s["custom_tex"]
    if s["custom_fps"]:
        env["VICTORY_FPS_MAX"] = s["custom_fps"]
        env["VICTORY_MENU_FPS"] = s["custom_fps"]
    for raw in s["custom_extra"].splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        key, _, value = line.partition("=")
        key = key.strip()
        if not KEY.match(key) or "\n" in value:
            notes.append(t("badline", line))
        elif key in WINE_FORCED:
            notes.append(t("forced", key))
        else:
            env[key] = value.strip()
    return env


def play_command(s, exe):
    """play.sh's command line and environment for these settings."""
    notes = []
    mode = s["custom_base"] if s["mode"] == "Custom" else s["mode"]
    cmd = ["bash", str(play_script()), "--mode", mode, "--version", s["version"], "--game", str(exe),
           "--framegen", s["framegen"], "--cheats", "on" if s["cheats"] else "off", "--console", s["console"]]
    if s["output"]:
        cmd += ["--output", s["output"]]
    if s["runner"]:
        cmd += ["--runner", s["runner"]]
    if s["mangohud"]:
        cmd.append("--mangohud")
    if s["gamescope"].strip():
        cmd += ["--gamescope", s["gamescope"].strip()]
    env = dict(os.environ)
    if s["mode"] == "Custom":
        env.update(custom_env(s, notes))
    return cmd, env, notes


def runners():
    """(label, path) of the Protons and Wines play.sh finds, best first."""
    found = []
    try:
        out = subprocess.run(["bash", str(play_script()), "--list-runners"], capture_output=True, text=True, timeout=30).stdout
    except (OSError, subprocess.SubprocessError):
        return found
    for line in out.splitlines():
        parts = line.split("\t")
        if len(parts) == 3:
            found.append(("{0}  ({1})".format(parts[1], parts[0]), parts[2]))
    return found


def open_path(path):
    path.mkdir(parents=True, exist_ok=True)
    for opener in ("xdg-open", "gio"):
        if shutil.which(opener):
            subprocess.Popen([opener] + (["open"] if opener == "gio" else []) + [str(path)], start_new_session=True)
            return


# ------------------------------------------------------------------------------------------------ the window (Tkinter)
def run_tk():
    import tkinter as tk
    from tkinter import filedialog, messagebox, ttk

    s = load_settings()
    rules = game_rules()
    root = tk.Tk()
    root.title("{0} {1} · {2}".format(t("title"), version(), t("by")))
    root.geometry("980x760")
    root.minsize(820, 620)
    BG, CARD, TEXT, SOFT, ACCENT = "#1e1726", "#2a2133", "#f2eaf7", "#b9a8c9", "#ff5fa2"
    root.configure(bg=BG)
    style = ttk.Style(root)
    try:
        style.theme_use("clam")
    except tk.TclError:
        pass
    style.configure(".", background=BG, foreground=TEXT, fieldbackground=CARD)
    style.configure("TLabel", background=BG, foreground=TEXT)
    style.configure("Soft.TLabel", foreground=SOFT)
    style.configure("Head.TLabel", font=("TkDefaultFont", 16, "bold"), foreground=ACCENT)
    style.configure("TCheckbutton", background=BG, foreground=TEXT)
    style.configure("TRadiobutton", background=BG, foreground=TEXT)
    style.configure("TLabelframe", background=BG, foreground=SOFT)
    style.configure("TLabelframe.Label", background=BG, foreground=SOFT)
    style.configure("Play.TButton", font=("TkDefaultFont", 13, "bold"), foreground="#ffffff", background=ACCENT, padding=10)
    style.map("Play.TButton", background=[("disabled", "#6b5876"), ("active", "#ff7db5")])

    v = {k: tk.StringVar(value=str(s[k])) for k in ("game", "mode", "version", "output", "framegen", "console", "gamescope",
                                                     "custom_base", "custom_scale", "custom_tex", "custom_fps")}
    cheats, mango = tk.BooleanVar(value=bool(s["cheats"])), tk.BooleanVar(value=bool(s["mangohud"]))
    state = {"proc": None, "runner": s["runner"], "runners": []}
    lines = queue.Queue()

    top = ttk.Frame(root, padding=(16, 12, 16, 4))
    top.pack(fill="x")
    ttk.Label(top, text=t("title"), style="Head.TLabel").pack(side="left")
    ttk.Label(top, text="  v{0} · {1}".format(version(), t("by")), style="Soft.TLabel").pack(side="left")
    links = ttk.Frame(top)
    links.pack(side="right")
    ttk.Button(links, text=t("discord"), command=lambda: webbrowser.open(DISCORD)).pack(side="left", padx=2)
    ttk.Button(links, text="GitHub", command=lambda: webbrowser.open(REPO)).pack(side="left", padx=2)

    body = ttk.Frame(root, padding=(16, 4))
    body.pack(fill="x")
    body.columnconfigure(1, weight=1)

    # The game folder, checked as the Windows launcher checks it.
    ttk.Label(body, text=t("game")).grid(row=0, column=0, sticky="w", pady=4)
    ttk.Entry(body, textvariable=v["game"]).grid(row=0, column=1, sticky="ew", padx=6)
    ttk.Button(body, text=t("browse"), command=lambda: pick_folder()).grid(row=0, column=2)
    folder_note = ttk.Label(body, text="", style="Soft.TLabel", wraplength=760, justify="left")
    folder_note.grid(row=1, column=1, columnspan=2, sticky="w")
    ttk.Label(body, text="(" + t("own") + ")", style="Soft.TLabel").grid(row=2, column=1, columnspan=2, sticky="w")

    def recheck(*_):
        _exe, notes, ok = check_folder(v["game"].get().strip(), rules)
        folder_note.configure(text="  ".join(notes), foreground="#7ee2a8" if ok else "#ffb86b")

    def pick_folder():
        d = filedialog.askdirectory(initialdir=v["game"].get() or str(Path.home()), title=t("game"))
        if d:
            v["game"].set(d)

    v["game"].trace_add("write", recheck)

    # Mode and version.
    ttk.Label(body, text=t("mode")).grid(row=3, column=0, sticky="w", pady=(10, 4))
    mode_labels = [t("m_" + m) for m in MODES]
    mode_box = ttk.Combobox(body, values=mode_labels, state="readonly")
    mode_box.current(MODES.index(v["mode"].get()) if v["mode"].get() in MODES else 0)
    mode_box.grid(row=3, column=1, sticky="ew", padx=6, pady=(10, 4))
    vers = ttk.Frame(body)
    vers.grid(row=3, column=2, sticky="w", pady=(10, 4))
    ttk.Label(vers, text=t("version") + " ").pack(side="left")
    for val, key in (("1", "v1"), ("2", "v2")):
        ttk.Radiobutton(vers, text=t(key), value=val, variable=v["version"]).pack(side="left")

    # Custom: a base mode and the values over it.
    custom = ttk.LabelFrame(body, text=t("custom"), padding=8)
    ttk.Label(custom, text=t("base")).grid(row=0, column=0, sticky="w")
    ttk.Combobox(custom, values=MODES[:-1], textvariable=v["custom_base"], state="readonly", width=14).grid(row=0, column=1, sticky="w", padx=6)
    ttk.Label(custom, text=t("scale")).grid(row=0, column=2, sticky="w")
    ttk.Combobox(custom, values=SCALES, textvariable=v["custom_scale"], state="readonly", width=10).grid(row=0, column=3, sticky="w", padx=6)
    ttk.Label(custom, text=t("tex")).grid(row=1, column=0, sticky="w", pady=4)
    ttk.Combobox(custom, values=TEXTURES, textvariable=v["custom_tex"], width=14).grid(row=1, column=1, sticky="w", padx=6)
    ttk.Label(custom, text=t("fps")).grid(row=1, column=2, sticky="w")
    ttk.Combobox(custom, values=FPSES, textvariable=v["custom_fps"], width=10).grid(row=1, column=3, sticky="w", padx=6)
    ttk.Label(custom, text=t("extra"), style="Soft.TLabel").grid(row=2, column=0, columnspan=4, sticky="w", pady=(6, 2))
    extra = tk.Text(custom, height=4, bg=CARD, fg=TEXT, insertbackground=TEXT, relief="flat")
    extra.insert("1.0", s["custom_extra"])
    extra.grid(row=3, column=0, columnspan=4, sticky="ew")
    custom.columnconfigure(3, weight=1)

    def mode_changed(*_):
        v["mode"].set(MODES[mode_box.current()])
        if v["mode"].get() == "Custom":
            custom.grid(row=4, column=0, columnspan=3, sticky="ew", pady=6)
        else:
            custom.grid_remove()

    mode_box.bind("<<ComboboxSelected>>", mode_changed)

    # The Play page's choices.
    opts = ttk.Frame(body)
    opts.grid(row=5, column=0, columnspan=3, sticky="ew", pady=(8, 0))
    ttk.Label(opts, text=t("output")).grid(row=0, column=0, sticky="w")
    out_labels = [t("output_")] + OUTPUTS[1:]
    out_box = ttk.Combobox(opts, values=out_labels, state="readonly", width=14)
    out_box.current(OUTPUTS.index(v["output"].get()) if v["output"].get() in OUTPUTS else 0)
    out_box.grid(row=0, column=1, sticky="w", padx=6, pady=3)
    ttk.Label(opts, text=t("fg")).grid(row=0, column=2, sticky="w", padx=(18, 0))
    fg_box = ttk.Combobox(opts, values=[t("fg_" + f) for f in FRAMEGENS], state="readonly", width=40)
    fg_box.current(FRAMEGENS.index(v["framegen"].get()) if v["framegen"].get() in FRAMEGENS else 0)
    fg_box.grid(row=0, column=3, sticky="w", padx=6)
    ttk.Label(opts, text=t("console")).grid(row=1, column=0, sticky="w")
    ttk.Combobox(opts, values=["series-s", "series-x"], textvariable=v["console"], state="readonly", width=14).grid(row=1, column=1, sticky="w", padx=6, pady=3)
    ttk.Label(opts, text=t("runner")).grid(row=1, column=2, sticky="w", padx=(18, 0))
    runner_box = ttk.Combobox(opts, state="readonly", width=40)
    runner_box.grid(row=1, column=3, sticky="w", padx=6)
    ttk.Checkbutton(opts, text=t("cheats"), variable=cheats).grid(row=2, column=0, columnspan=2, sticky="w", pady=3)
    ttk.Checkbutton(opts, text=t("mango"), variable=mango).grid(row=2, column=2, columnspan=2, sticky="w", padx=(18, 0))
    ttk.Label(opts, text=t("gamescope")).grid(row=3, column=0, sticky="w")
    ttk.Entry(opts, textvariable=v["gamescope"], width=48).grid(row=3, column=1, columnspan=3, sticky="w", padx=6, pady=3)

    def fill_runners():
        state["runners"] = runners()
        labels = [t("auto")] + [label for label, _ in state["runners"]] + [t("other")]
        paths = [p for _, p in state["runners"]]
        if state["runner"] and state["runner"] not in paths:
            labels.insert(len(labels) - 1, state["runner"])
            state["runners"].append((state["runner"], state["runner"]))
        runner_box.configure(values=labels)
        idx = 0
        for i, (_label, path) in enumerate(state["runners"]):
            if path == state["runner"]:
                idx = i + 1
        runner_box.current(idx)

    def runner_changed(*_):
        i = runner_box.current()
        if i == 0:
            state["runner"] = ""
        elif i == len(state["runners"]) + 1:
            d = filedialog.askdirectory(title="Proton") or ""
            state["runner"] = d
            fill_runners()
        else:
            state["runner"] = state["runners"][i - 1][1]

    runner_box.bind("<<ComboboxSelected>>", runner_changed)

    # Buttons and the session's output.
    bar = ttk.Frame(root, padding=(16, 8))
    bar.pack(fill="x")
    play_btn = ttk.Button(bar, text=t("play"), style="Play.TButton", command=lambda: play())
    play_btn.pack(side="left")
    stop_btn = ttk.Button(bar, text=t("stop"), command=lambda: stop(), state="disabled")
    stop_btn.pack(side="left", padx=8)
    ttk.Button(bar, text=t("check"), command=lambda: start(["bash", str(play_script()), "--check"], dict(os.environ))).pack(side="left", padx=4)
    ttk.Button(bar, text=t("logs"), command=lambda: open_path(DATA / "logs")).pack(side="left", padx=4)
    ttk.Button(bar, text=t("credits"), command=lambda: show_credits()).pack(side="right")
    out = tk.Text(root, bg="#120d17", fg=TEXT, insertbackground=TEXT, relief="flat", wrap="word", font=("TkFixedFont", 9))
    out.pack(fill="both", expand=True, padx=16, pady=(0, 12))

    def say(text):
        out.insert("end", ANSI.sub("", text) + "\n")
        out.see("end")

    def gather():
        s.update({k: var.get() for k, var in v.items()})
        s["mode"] = MODES[mode_box.current()]
        s["output"] = OUTPUTS[out_box.current()]
        s["framegen"] = FRAMEGENS[fg_box.current()]
        s["cheats"], s["mangohud"], s["runner"] = cheats.get(), mango.get(), state["runner"]
        s["custom_extra"] = extra.get("1.0", "end").strip()
        save_settings(s)

    def start(cmd, env):
        if state["proc"] is not None:
            return
        say("$ " + " ".join(shlex.quote(c) for c in cmd[1:]))
        try:
            state["proc"] = subprocess.Popen(cmd, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                                             errors="replace", start_new_session=True)
        except OSError as e:
            say(str(e))
            return
        play_btn.configure(state="disabled")
        stop_btn.configure(state="normal")

        def pump(proc):
            for line in proc.stdout:
                lines.put(line.rstrip("\n"))
            lines.put(None)

        threading.Thread(target=pump, args=(state["proc"],), daemon=True).start()

    def poll():
        try:
            while True:
                line = lines.get_nowait()
                if line is None:
                    code = state["proc"].wait()
                    state["proc"] = None
                    play_btn.configure(state="normal")
                    stop_btn.configure(state="disabled")
                    say(t("ended", code))
                else:
                    say(line)
        except queue.Empty:
            pass
        root.after(100, poll)

    def play():
        if play_script() is None:
            messagebox.showerror(t("title"), t("noplay"))
            return
        gather()
        exe, notes, _ok = check_folder(s["game"].strip(), rules)
        if exe is None:
            messagebox.showwarning(t("title"), "\n".join(notes))
            return
        cmd, env, warnings = play_command(s, exe)
        for w in warnings:
            say(w)
        say(t("running"))
        start(cmd, env)

    def stop():
        proc = state["proc"]
        if proc is not None:
            try:
                os.killpg(proc.pid, signal.SIGTERM)
            except OSError:
                pass

    def show_credits():
        w = tk.Toplevel(root)
        w.title(t("credits"))
        w.configure(bg=BG)
        txt = tk.Text(w, bg=CARD, fg=TEXT, relief="flat", wrap="word", width=100, height=24)
        txt.insert("1.0", "\n".join([t("title") + " " + t("by") + " (github.com/edupode)", "", t("credits_head")] + credits()
                                    + ["", "Linux: ideas from VIctory-xmem (lobomfz) and xmem-launcher (k-qno1).", "", "Discord: " + DISCORD]))
        txt.configure(state="disabled")
        txt.pack(fill="both", expand=True, padx=10, pady=10)

    def closing():
        gather()
        root.destroy()

    mode_changed()
    recheck()
    fill_runners()
    root.protocol("WM_DELETE_WINDOW", closing)
    if play_script() is None:
        say(t("noplay"))
    root.after(100, poll)
    root.mainloop()


# ------------------------------------------------------------------------------------------------ zenity (no Tkinter)
def zenity(*args):
    r = subprocess.run(["zenity"] + list(args), capture_output=True, text=True)
    return r.returncode, r.stdout.strip()


def run_zenity():
    s = load_settings()
    rules = game_rules()
    title = "{0} {1} · {2}".format(t("title"), version(), t("by"))
    while True:
        rows = [("play", t("play")), ("game", t("game") + ": " + (s["game"] or "-")),
                ("mode", t("mode") + ": " + t("m_" + s["mode"]) + " · " + t("version") + " " + s["version"]),
                ("output", t("output") + ": " + (s["output"] or t("output_"))), ("fg", t("fg") + ": " + t("fg_" + s["framegen"])),
                ("cheats", t("cheats") + ": " + ("on" if s["cheats"] else "off")), ("check", t("check")),
                ("logs", t("logs")), ("discord", t("discord") + " " + DISCORD), ("credits", t("credits"))]
        code, pick = zenity("--list", "--title", title, "--text", t("menu"), "--width", "720", "--height", "520",
                            "--column", "id", "--column", "", "--hide-column", "1", "--print-column", "1",
                            *[x for row in rows for x in row])
        if code != 0:
            save_settings(s)
            return 0
        if pick == "game":
            code, d = zenity("--file-selection", "--directory", "--title", t("game"))
            if code == 0:
                s["game"] = d
            _exe, notes, _ok = check_folder(s["game"], rules)
            zenity("--info", "--title", t("game"), "--text", "\n".join(notes + ["", "(" + t("own") + ")"]))
        elif pick == "mode":
            code, m = zenity("--list", "--title", t("mode"), "--column", "id", "--column", "", "--hide-column", "1",
                             "--print-column", "1", *[x for m in MODES[:-1] for x in (m, t("m_" + m))])
            if code == 0 and m:
                s["mode"] = m
            code, ver = zenity("--list", "--title", t("version"), "--column", "", "1", "2")
            if code == 0 and ver:
                s["version"] = ver
        elif pick == "output":
            code, o = zenity("--list", "--title", t("output"), "--column", "", t("output_"), *OUTPUTS[1:])
            if code == 0:
                s["output"] = o if o in OUTPUTS else ""
        elif pick == "fg":
            code, f = zenity("--list", "--title", t("fg"), "--column", "id", "--column", "", "--hide-column", "1",
                             "--print-column", "1", *[x for f in FRAMEGENS for x in (f, t("fg_" + f))])
            if code == 0 and f:
                s["framegen"] = f
        elif pick == "cheats":
            s["cheats"] = not s["cheats"]
        elif pick == "check":
            out = subprocess.run(["bash", str(play_script()), "--check"], capture_output=True, text=True).stdout
            zenity("--info", "--title", t("check"), "--no-markup", "--text", ANSI.sub("", out) or "-")
        elif pick == "logs":
            open_path(DATA / "logs")
        elif pick == "discord":
            webbrowser.open(DISCORD)
        elif pick == "credits":
            zenity("--info", "--title", t("credits"), "--no-markup", "--width", "760",
                   "--text", "\n".join([t("title") + " " + t("by"), "", t("credits_head")] + credits()))
        elif pick == "play":
            save_settings(s)
            if play_script() is None:
                zenity("--error", "--text", t("noplay"))
                continue
            exe, notes, _ok = check_folder(s["game"], rules)
            if exe is None:
                zenity("--warning", "--text", "\n".join(notes))
                continue
            cmd, env, _notes = play_command(s, exe)
            proc = subprocess.Popen(cmd, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace")
            bar = subprocess.Popen(["zenity", "--progress", "--pulsate", "--auto-close", "--no-cancel", "--title", title,
                                    "--text", t("running")], stdin=subprocess.PIPE, text=True)
            for line in proc.stdout:
                try:
                    bar.stdin.write("# " + ANSI.sub("", line.strip())[:110] + "\n")
                    bar.stdin.flush()
                except (BrokenPipeError, OSError):
                    pass
            code = proc.wait()
            try:
                bar.stdin.write("100\n")
                bar.stdin.close()
            except (BrokenPipeError, OSError):
                pass
            bar.wait()
            zenity("--info", "--text", t("ended", code))


def main():
    if "--zenity" not in sys.argv:
        try:
            import tkinter  # noqa: F401
            if os.environ.get("DISPLAY") or os.environ.get("WAYLAND_DISPLAY"):
                return run_tk()
        except ImportError:
            pass
    if shutil.which("zenity"):
        return run_zenity()
    print(t("notk"), file=sys.stderr)
    return 1


if __name__ == "__main__":
    sys.exit(main() or 0)
