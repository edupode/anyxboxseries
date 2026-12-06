#!/usr/bin/env bash
# VIctory on Linux and Steam Deck: the Windows programs of a release (Julia's Launcher and the engine, victory.exe)
# through Proton or Wine, with vkd3d-proton as the D3D12. Nothing is installed outside this script's data folder
# (default ~/.local/share/victory-linux): its own Wine prefix, logs and shader caches.
#
#   ./play.sh                       Julia's Launcher for Linux (julia-launcher.py: a native window, no Wine)
#   ./play.sh --mode UltraLow       the game straight away with a mode's settings, no launcher window
#   ./play.sh --check               what this PC has (runner, Vulkan, limits), nothing started
#   ./play.sh --help                every option
#
# The engine finds Wine by itself and sets what is fast and safe there (crates/victory-gpu/src/wine.rs).
# Several ideas here come from lobomfz/VIctory-xmem's env.sh/run.sh (GPL-3.0), the Linux-first VIctory fork: the Proton
# search, GLIBC_TUNABLES and fsync, no winemenubuilder, the free-memory warning, wineserver stopped after the game.
set -uo pipefail

SELF="$(readlink -f "${BASH_SOURCE[0]}")"
HERE="$(cd "$(dirname "$SELF")" && pwd)"
# The programs: beside this script (the Linux package) or one folder up (the repository's linux/ folder).
BIN=""
for d in "$HERE" "$HERE/.."; do
  if [ -f "$d/victory.exe" ]; then BIN="$(cd "$d" && pwd)"; break; fi
done
LAUNCHER_NAME="Julia's Launcher.exe"
DATA="${VI_LINUX_HOME:-${XDG_DATA_HOME:-$HOME/.local/share}/victory-linux}"
MODES=(Recommended Fastest Sharp ModestPC UltraLow)

say()  { printf '\033[1;35m[victory]\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33m[victory] %s\033[0m\n' "$*" >&2; }
die()  { printf '\033[1;31m[victory] %s\033[0m\n' "$*" >&2; exit 1; }

usage() {
  cat <<'EOF'
Usage: play.sh [options]

What to start (default: Julia's Launcher for Linux, the native window beside this script):
  --mode NAME        the game straight away, no launcher window: Recommended, Fastest, Sharp, ModestPC, UltraLow
  --windows-launcher the Windows Julia's Launcher under Wine Mono (its window did not draw in our test)
  --version 1|2      the mode's version (default 2: smoother)
  --console NAME     with --mode: series-s (default, as the launcher) or series-x (the game's own higher outputs,
                     more memory)
  --game PATH        your game folder (or its executable); remembered for the next time
  --output SIZE      with --mode: 720p, 1080p (default: the mode's), 1440p or 2160p
  --framegen WHAT    with --mode: off, vi2, vi3, vi4 (VIctory's own 2X-4X) or smooth (NVIDIA Linux driver)
  --cheats on|off    with --mode: the F8 cheats (Xbox Game Trainer by edupode) in the mods folder (default on)
  --list-modes       the modes and what they are for
  --check            what this PC has (runner, Vulkan, memory map limit); nothing is started

Runner (default: the best Proton found, else the system's Wine):
  --runner PATH      a Proton folder (with its "proton" script) or a wine binary
  --list-runners     the Protons and Wines found, best first
  --no-umu           run Proton directly even when umu-run is installed

Prefix and extras:
  --prefix DIR       the data folder (default ~/.local/share/victory-linux; or VI_LINUX_HOME)
  --dotnet           install Microsoft .NET Framework 4.8 in the prefix with winetricks, for when the launcher's
                     window does not work under Wine Mono (slow, once)
  --winecfg          open winecfg for the prefix
  --nvapi            NVIDIA: expose NVAPI (DLSS) to the game (PROTON_ENABLE_NVAPI=1)
  --smooth-motion    NVIDIA RTX 40/50: the Linux driver's Smooth Motion frame generation (recent drivers only)
  --env-from WHAT    --mode's settings: "launcher" (made by the launcher in the prefix, with your choices and
                     hardware), "package" (the ones shipped in modes/), or "auto" (launcher if it ran before)
  --mangohud         MangoHud's overlay (frame times; MangoHud must be installed)
  --gamescope "ARGS" run inside gamescope with these arguments, e.g. "-w 3840 -h 2160 -W 2560 -H 1440 -f"
  --debug            Wine/Proton logs (slower)

Any VICTORY_* variable already in your environment is kept over the mode's (e.g. VICTORY_FPS_MAX=30).
EOF
}

mode_help() {
  cat <<'EOF'
  Recommended   the launcher's "Beefy PC mode": 720p shown at 1080p, balanced
  Fastest       540p, the most FPS
  Sharp         1080p, the sharpest picture: 12 GB+ cards
  ModestPC      540p, smaller textures and buffers: 6-8 GB cards and 16 GB of RAM
  UltraLow      540p, the least memory: 4-6 GB cards, 8-16 GB of RAM, Steam Deck
EOF
}

# ------------------------------------------------------------------------------------------------ options
MODE=""; VERSION=2; GAME=""; RUNNER=""; USE_UMU=1; DO_CHECK=0; DO_DOTNET=0; DO_WINECFG=0; NVAPI=0; SMOOTH=0; WINDOWS_LAUNCHER=0; ARGC=$#
ENV_FROM=auto; DEBUG=0; LIST_RUNNERS=0; CONSOLE=series-s; MANGO=0; GAMESCOPE=""
OUTPUT=""; FRAMEGEN=""; CHEATS=on
while [ $# -gt 0 ]; do
  case "$1" in
    --mode) MODE="${2:-}"; shift 2 ;;
    --version) VERSION="${2:-}"; shift 2 ;;
    --game) GAME="${2:-}"; shift 2 ;;
    --runner) RUNNER="${2:-}"; shift 2 ;;
    --prefix) DATA="${2:-}"; shift 2 ;;
    --env-from) ENV_FROM="${2:-}"; shift 2 ;;
    --console) CONSOLE="${2:-}"; shift 2 ;;
    --output) OUTPUT="${2:-}"; shift 2 ;;
    --framegen) FRAMEGEN="${2:-}"; shift 2 ;;
    --cheats) CHEATS="${2:-}"; shift 2 ;;
    --gamescope) GAMESCOPE="${2:-}"; shift 2 ;;
    --mangohud) MANGO=1; shift ;;
    --no-umu) USE_UMU=0; shift ;;
    --check) DO_CHECK=1; shift ;;
    --dotnet) DO_DOTNET=1; shift ;;
    --winecfg) DO_WINECFG=1; shift ;;
    --windows-launcher) WINDOWS_LAUNCHER=1; shift ;;
    --nvapi) NVAPI=1; shift ;;
    --smooth-motion) SMOOTH=1; shift ;;
    --debug) DEBUG=1; shift ;;
    --list-modes) mode_help; exit 0 ;;
    --list-runners) LIST_RUNNERS=1; shift ;;
    -h|--help) usage; exit 0 ;;
    *) usage >&2; die "Unknown option: $1" ;;
  esac
done
case "$VERSION" in 1|2) ;; *) die "--version is 1 or 2" ;; esac
case "$ENV_FROM" in auto|launcher|package) ;; *) die "--env-from is auto, launcher or package" ;; esac
case "$CONSOLE" in series-s|series-x) ;; *) die "--console is series-s or series-x" ;; esac
case "$OUTPUT" in ""|720p|1080p|1440p|2160p) ;; *) die "--output is 720p, 1080p, 1440p or 2160p" ;; esac
case "$FRAMEGEN" in ""|off|vi2|vi3|vi4|smooth) ;; *) die "--framegen is off, vi2, vi3, vi4 or smooth" ;; esac
case "$CHEATS" in on|off) ;; *) die "--cheats is on or off" ;; esac
if [ -n "$GAMESCOPE" ] && ! command -v gamescope >/dev/null; then die "--gamescope: gamescope is not installed."; fi
if [ -n "$MODE" ]; then
  ok=0; for m in "${MODES[@]}"; do [ "${m,,}" = "${MODE,,}" ] && MODE="$m" && ok=1; done
  [ $ok = 1 ] || { mode_help >&2; die "Unknown mode: $MODE"; }
fi

# ------------------------------------------------------------------------------------------------ runners
STEAM_ROOTS=("$HOME/.steam/root" "$HOME/.steam/steam" "$HOME/.local/share/Steam"
             "$HOME/.var/app/com.valvesoftware.Steam/data/Steam" "$HOME/snap/steam/common/.local/share/Steam")

steam_root() {
  for r in "${STEAM_ROOTS[@]}"; do [ -d "$r/steamapps" ] && { readlink -f "$r"; return; }; done
}

# Rank: proton-cachyos (what the Linux tests ran on), GE-Proton, Proton Experimental, Proton N; newest first.
rank_of() {
  local n="${1,,}"
  case "$n" in
    *cachyos*) echo 0 ;;
    *ge-proton*|*proton-ge*) echo 1 ;;
    *experimental*) echo 2 ;;
    *) echo 3 ;;
  esac
}

find_protons() {
  local dirs=() seen=" " p real
  for r in "${STEAM_ROOTS[@]}"; do
    dirs+=("$r/compatibilitytools.d" "$r/steamapps/common")
  done
  dirs+=(/usr/share/steam/compatibilitytools.d /usr/local/share/steam/compatibilitytools.d)
  for d in "${dirs[@]}"; do
    [ -d "$d" ] || continue
    for p in "$d"/*/proton; do
      [ -f "$p" ] || continue
      real="$(readlink -f "$(dirname "$p")")"
      case "$seen" in *" $real "*) continue ;; esac
      seen="$seen$real "
      printf '%s\t%s\n' "$(rank_of "$(basename "$real")")" "$real"
    done
  done | sort -t$'\t' -k1,1n -k2,2Vr | cut -f2
}

proton_wine() {
  for w in "$1/files/bin/wine" "$1/dist/bin/wine"; do [ -x "$w" ] && { echo "$w"; return; }; done
}

# Proton's own version line ("<time> proton-9.0-4"), else its folder's name.
proton_version() {
  if [ -f "$1/version" ]; then awk '{print $2}' "$1/version"; else basename "$1"; fi
}

proton_major() {
  local v; v="$(proton_version "$1") $(basename "$1")"
  echo "$v" | grep -oE '[0-9]+(\.[0-9]+)?' | head -n1 | cut -d. -f1
}

if [ $LIST_RUNNERS = 1 ]; then
  # Tab-separated (kind, version, path): Julia's Launcher for Linux reads this list.
  find_protons | while read -r p; do printf 'proton\t%s\t%s\n' "$(proton_version "$p")" "$p"; done
  command -v wine >/dev/null && printf 'wine\t%s\t%s\n' "$(wine --version 2>/dev/null)" "$(command -v wine)"
  command -v umu-run >/dev/null && echo "(umu-run found: Protons run in the Steam Runtime through it)"
  exit 0
fi

KIND=""; PROTON=""; WINE=""
if [ -n "$RUNNER" ]; then
  if [ -d "$RUNNER" ] && [ -f "$RUNNER/proton" ]; then KIND=proton; PROTON="$(readlink -f "$RUNNER")"
  elif [ -f "$RUNNER" ] && [ "$(basename "$RUNNER")" = proton ]; then KIND=proton; PROTON="$(readlink -f "$(dirname "$RUNNER")")"
  elif [ -x "$RUNNER" ] || command -v "$RUNNER" >/dev/null; then KIND=wine; WINE="$(command -v "$RUNNER" || echo "$RUNNER")"
  else die "--runner: neither a Proton folder nor a wine binary: $RUNNER"; fi
else
  PROTON="$(find_protons | head -n1)"
  if [ -n "$PROTON" ]; then KIND=proton
  elif command -v wine >/dev/null; then KIND=wine; WINE="$(command -v wine)"
  fi
fi
[ -n "$KIND" ] || die "No Proton or Wine found. Install Proton 9 or newer in Steam (Steam > Settings > Compatibility, or any Windows game's Properties), or GE-Proton / proton-cachyos, or your distribution's wine with vkd3d-proton."

if [ $KIND = proton ]; then
  WINE="$(proton_wine "$PROTON")"
  RUNNER_NAME="$(proton_version "$PROTON")"
  major="$(proton_major "$PROTON")"
  if [ -n "$major" ] && [ "$major" -lt 9 ] 2>/dev/null && ! [[ "${PROTON,,}" == *experimental* ]]; then
    warn "$RUNNER_NAME is older than Proton 9: the engine is only known to run on Proton 9 or newer (proton-cachyos was tested)."
  fi
  COMPAT="$DATA/proton"
  PREFIX="$COMPAT/pfx"
else
  RUNNER_NAME="$("$WINE" --version 2>/dev/null || echo wine)"
  major="$(echo "$RUNNER_NAME" | grep -oE '[0-9]+' | head -n1)"
  if [ -n "$major" ] && [ "$major" -lt 9 ] 2>/dev/null; then
    warn "$RUNNER_NAME is older than Wine 9: use Proton 9 or newer if the game does not start."
  fi
  PREFIX="$DATA/wine-prefix"
fi
UMU=""
if [ $KIND = proton ] && [ $USE_UMU = 1 ] && command -v umu-run >/dev/null; then UMU="$(command -v umu-run)"; fi

# "/home/deck/Games" as Windows programs see it under Wine (Z: is the Linux root).
winpath() { printf 'Z:%s' "${1//\//\\}"; }

is_deck() {
  [ "$(cat /sys/devices/virtual/dmi/id/board_vendor 2>/dev/null)" = "Valve" ]
}

# ------------------------------------------------------------------------------------------------ checks
# The memory map limit: the engine maps the game's memory in many pieces, and Linux's old default (65530) is too few.
check_maps() {
  local maps; maps="$(cat /proc/sys/vm/max_map_count 2>/dev/null || echo 0)"
  if [ "$maps" -lt 1048576 ] 2>/dev/null; then
    warn "vm.max_map_count is $maps: the game can stop with too few memory maps. Raise it (SteamOS, Fedora, Arch and CachyOS already use 1048576):"
    warn "  echo 'vm.max_map_count = 1048576' | sudo tee /etc/sysctl.d/80-victory.conf && sudo sysctl --system"
    return 1
  fi
  say "vm.max_map_count: $maps"
}

check_system() {
  local bad=0
  say "Runner: $RUNNER_NAME ($KIND${UMU:+, through umu-run})  ${PROTON:-$WINE}"
  say "Prefix: $PREFIX"
  if [ -n "$BIN" ]; then say "Programs: $BIN"; else warn "victory.exe was not found beside this script or one folder up."; bad=1; fi
  check_maps || bad=1
  if command -v vulkaninfo >/dev/null; then
    vulkaninfo --summary 2>/dev/null | grep -E 'deviceName|driverName|driverInfo|apiVersion' | head -n 8 | sed 's/^ */  /'
  else
    say "(vulkaninfo not installed: Vulkan not checked. Packages: vulkan-tools)"
  fi
  if [ $KIND = wine ] && ! command -v winetricks >/dev/null; then
    warn "winetricks is not installed: with the system's Wine it puts vkd3d-proton in the prefix (or use Proton)."
  fi
  is_deck && say "Steam Deck: UltraLow is the mode to start with."
  return $bad
}

# ------------------------------------------------------------------------------------------------ running Windows programs
export_runner_env() {
  mkdir -p "$DATA/logs" "$DATA/vkd3d-cache"
  export VI_LINUX_RUNNER="$RUNNER_NAME"
  # vkd3d-proton's pipeline cache: kept here, not beside the exe or per Proton version.
  export VKD3D_SHADER_CACHE_PATH="$DATA/vkd3d-cache"
  [ $NVAPI = 1 ] && export PROTON_ENABLE_NVAPI=1 DXVK_ENABLE_NVAPI=1
  [ $SMOOTH = 1 ] && export NVPRESENT_ENABLE_SMOOTH_MOTION=1
  [ $MANGO = 1 ] && export MANGOHUD=1
  # As VIctory-xmem runs it: no restartable sequences for Wine's threads (glibc 2.35+), fsync where the kernel has it.
  export GLIBC_TUNABLES="${GLIBC_TUNABLES:-glibc.pthread.rseq=0}"
  export WINEFSYNC="${WINEFSYNC:-1}"
  if [ $DEBUG = 1 ]; then
    export PROTON_LOG=1 PROTON_LOG_DIR="$DATA/logs" VKD3D_DEBUG=warn
  else
    export WINEDEBUG="${WINEDEBUG:--all}"
  fi
  if [ $KIND = proton ]; then
    mkdir -p "$COMPAT"
    export STEAM_COMPAT_DATA_PATH="$COMPAT"
    local sr; sr="$(steam_root)"
    if [ -z "$sr" ]; then sr="$DATA/steam"; mkdir -p "$sr"; fi
    export STEAM_COMPAT_CLIENT_INSTALL_PATH="$sr"
    export SteamAppId=0 SteamGameId=0
  else
    mkdir -p "$PREFIX"
    export WINEPREFIX="$PREFIX"
    # vkd3d-proton and DXVK from the prefix (winetricks put them there), Wine's own otherwise.
    # (No winemenubuilder: no desktop entries or file associations made for the prefix.)
    export WINEDLLOVERRIDES="${WINEDLLOVERRIDES:+$WINEDLLOVERRIDES;}d3d12,d3d12core=n,b;dxgi=n,b;winemenubuilder.exe=d"
  fi
  # Wine needs many open files (esync); take what the system allows.
  ulimit -n "$(ulimit -Hn)" 2>/dev/null || true
}

# Runs a Windows program and waits for it; its exit code is returned.
run_win() {
  local exe="$1"; shift
  local wrap=()
  # gamescope only around the game and the launcher, not around wineboot or winetricks.
  if [ -n "$GAMESCOPE" ] && [ "${NO_WRAP:-0}" != 1 ]; then read -r -a wrap <<< "gamescope $GAMESCOPE --"; fi
  if [ $KIND = proton ]; then
    if [ -n "$UMU" ]; then
      WINEPREFIX="$PREFIX" PROTONPATH="$PROTON" GAMEID="${GAMEID:-umu-default}" "${wrap[@]}" "$UMU" "$exe" "$@"
    else
      "${wrap[@]}" "$PROTON/proton" run "$exe" "$@"
    fi
  else
    "${wrap[@]}" "$WINE" "$exe" "$@"
  fi
}

# Wine's server for this prefix stopped (after the game: nothing left holding the prefix or the card).
stop_wineserver() {
  local server
  server="$(dirname "$WINE")/wineserver"
  if [ ! -x "$server" ] && command -v wineserver >/dev/null; then server="$(command -v wineserver)"; fi
  [ -x "$server" ] && WINEPREFIX="$PREFIX" timeout -k 1s 4s "$server" -k >/dev/null 2>&1 || true
}

# What memory is left: the game wants about 12 GiB of its own besides the card's (VIctory-xmem's measure).
check_memory() {
  local avail; avail="$(awk '/MemAvailable/{print int($2/1024)}' /proc/meminfo 2>/dev/null)"
  if [ -n "$avail" ] && [ "$avail" -lt 12288 ]; then
    warn "Only $avail MiB of RAM are free: below about 12 GiB the game swaps and stutters. What holds the most now:"
    ps -eo rss=,comm= --sort=-rss 2>/dev/null | head -5 | awk '{printf "           %6d MiB  %s\n", $1/1024, $2}' >&2
  fi
}

# winetricks against this prefix and this runner's wine.
run_winetricks() {
  command -v winetricks >/dev/null || die "winetricks is not installed (your distribution's package, or github.com/Winetricks/winetricks)."
  if [ $KIND = proton ]; then
    WINEPREFIX="$PREFIX" WINE="$WINE" WINESERVER="$(dirname "$WINE")/wineserver" winetricks "$@"
  else
    WINEPREFIX="$PREFIX" WINE="$WINE" winetricks "$@"
  fi
}

# The prefix made (Proton makes its own the first time it runs anything) and, with the system's Wine, vkd3d-proton in it.
prepare_prefix() {
  # (Proton makes its prefix on its first run.)
  if [ $KIND = wine ]; then
    if [ ! -d "$PREFIX/drive_c" ]; then
      say "Making the Wine prefix (once): $PREFIX"
      "$WINE" wineboot -u >/dev/null 2>&1 || true
    fi
    local d3d="$PREFIX/drive_c/windows/system32/d3d12.dll"
    if ! { [ -f "$d3d" ] && grep -aq "vkd3d-proton" "$d3d"; }; then
      say "Putting vkd3d-proton and DXVK in the prefix with winetricks (once)..."
      run_winetricks -q vkd3d dxvk || die "winetricks could not install vkd3d-proton: install it by hand, or use Proton 9+."
    fi
  fi
  # Under Wine a D3D12Core.dll beside victory.exe (Microsoft's D3D12 Agility SDK, for Windows 10) would be loaded in place
  # of vkd3d-proton's own: moved aside. (The one in the D3D12 folder is never read by vkd3d-proton.)
  for f in D3D12Core.dll d3d12core.dll d3d12.dll dxgi.dll; do
    if [ -n "$BIN" ] && [ -f "$BIN/$f" ]; then
      mv -f "$BIN/$f" "$BIN/$f.windows" && say "Moved $f aside ($f.windows): vkd3d-proton is the D3D12 under Wine."
    fi
  done
}

# ------------------------------------------------------------------------------------------------ the game straight away
# The game's executable in a folder: the largest .exe at its top (or the file given).
game_exe() {
  if [ -f "$1" ]; then echo "$1"; return; fi
  find "$1" -maxdepth 1 -type f -iname '*.exe' -printf '%s\t%p\n' 2>/dev/null | sort -nr | head -n1 | cut -f2
}

# The Play page's choices over the mode's settings, as Julia's Launcher makes them (Environment2): output size,
# frame generation, the F8 cheats.
apply_choices() {
  case "$OUTPUT" in
    1080p) export VICTORY_DISPLAY_MODE=1920x1080 ;;
    1440p) export VICTORY_DISPLAY_MODE=2560x1440 ;;
    2160p) export VICTORY_DISPLAY_MODE=3840x2160 ;;
    720p)
      # Never a 1280x720 display mode (the game stops on it): a 1080p screen, the world drawn at 720p at most.
      export VICTORY_DISPLAY_MODE=1920x1080
      export VICTORY_RENDER_SCALE="$(awk -v s="${VICTORY_RENDER_SCALE:-1}" 'BEGIN { if (s <= 0 || s > 0.6666667) s = 0.6666667; print s }')"
      export VICTORY_OWN_UPSCALER=1 ;;
  esac
  case "$FRAMEGEN" in
    off|smooth)
      unset VICTORY_VI_FRAMEGEN VICTORY_VI_FRAMEGEN_X
      export VICTORY_MENU_FRAMEGEN=0 VICTORY_MENU_FG_TYPE=auto VICTORY_PANEL_FRAMEGEN=OFF
      if [ "$FRAMEGEN" = smooth ]; then export NVPRESENT_ENABLE_SMOOTH_MOTION=1 VICTORY_PANEL_FRAMEGEN="SMOOTH MOTION"; fi ;;
    vi2|vi3|vi4)
      local x="${FRAMEGEN#vi}"
      export VICTORY_VI_FRAMEGEN=1 VICTORY_VI_FRAMEGEN_X="$x" VICTORY_MENU_FRAMEGEN="$x" VICTORY_MENU_FG_TYPE=vi VICTORY_PANEL_FRAMEGEN="VI ${x}X" ;;
  esac
  # The cheats DLL in this data folder's mods (never beside the engine: the package may be read-only, an AppImage).
  local dll="" mods="$DATA/mods"
  for d in "$HERE/victory_cheats.dll" "$BIN/victory_cheats.dll"; do [ -f "$d" ] && { dll="$d"; break; }; done
  mkdir -p "$mods"
  if [ "$CHEATS" = on ] && [ -n "$dll" ]; then
    cmp -s "$dll" "$mods/victory_cheats.dll" || cp -f "$dll" "$mods/victory_cheats.dll"
  else
    rm -f "$mods/victory_cheats.dll"
    [ "$CHEATS" = on ] && warn "The F8 cheats' DLL is not in this package: the game runs without them."
  fi
  export VICTORY_MODS_DIR="$(winpath "$mods")"
}

play_mode() {
  local game_dir exe env_file="" from envdir stamp log code round
  [ -n "$GAME" ] || { [ -f "$DATA/game-dir" ] && GAME="$(cat "$DATA/game-dir")"; }
  [ -n "$GAME" ] || die "Which game folder? --game /path/to/your/game (your own legally obtained copy)."
  GAME="$(readlink -f "$GAME")"
  exe="$(game_exe "$GAME")"
  [ -n "$exe" ] && [ -f "$exe" ] || die "No game executable in $GAME"
  game_dir="$(dirname "$exe")"
  echo "$GAME" > "$DATA/game-dir"

  # The mode's settings: made by the launcher in this prefix (its choices and what it saw of the PC) or the package's.
  from="$ENV_FROM"
  if [ "$from" = auto ]; then
    from=package
    if [ -n "$(find "$PREFIX/drive_c/users" -path '*/AppData/Local/VIctory/launcher.ini' 2>/dev/null | head -n1)" ]; then from=launcher; fi
  fi
  if [ "$from" = launcher ]; then
    envdir="$DATA/env"
    rm -rf "$envdir"; mkdir -p "$envdir"
    say "The $MODE settings from the launcher (--print-env)..."
    NO_WRAP=1 VI_LINUX_GAME_DIR="$GAME" run_win "$BIN/$LAUNCHER_NAME" --print-env "$(winpath "$envdir")" >/dev/null 2>&1 || true
    env_file="$envdir/$MODE-v$VERSION.env"
    if [ ! -s "$env_file" ]; then warn "The launcher did not write its settings: the package's are used."; from=package; fi
  fi
  if [ "$from" = package ]; then
    env_file="$HERE/modes/$MODE-v$VERSION.env"
    [ -f "$env_file" ] || env_file="$BIN/modes/$MODE-v$VERSION.env"
    [ -f "$env_file" ] || die "No settings for $MODE (modes/$MODE-v$VERSION.env). Run without --mode to use the launcher."
  fi

  # Yours first: VICTORY_* already in the environment stay over the mode's.
  local -A mine=()
  local k v
  while IFS='=' read -r k v; do [ -n "$k" ] && mine["$k"]="$v"; done < <(env | grep -E '^VICTORY_[A-Z0-9_]+=' || true)
  while IFS= read -r line || [ -n "$line" ]; do
    line="${line%$'\r'}"
    [[ "$line" =~ ^VICTORY_[A-Z0-9_]+= ]] || continue
    k="${line%%=*}"; v="${line#*=}"
    export "$k=$v"
  done < "$env_file"
  # Folders of this PC, not the ones the settings were made on.
  mkdir -p "$DATA/cache" "$DATA/data" "$DATA/photos"
  export VICTORY_GAME_DIR="$(winpath "$game_dir")"
  # (F1 shows the console profile the game runs with.)
  export VICTORY_MENU_CONSOLE="$CONSOLE"
  if [ "$from" = package ]; then
    export VICTORY_CACHE_DIR="$(winpath "$DATA/cache")" VICTORY_DATA_DIR="$(winpath "$DATA/data")"
    export VICTORY_MARK_SHOTS="$(winpath "$DATA/photos")"
    for list in "$HERE/rt_off_hashes.txt" "$BIN/rt_off_hashes.txt" "$BIN/scripts/rt_off_hashes.txt"; do
      [ -f "$list" ] && { export VICTORY_SKIP_PIPELINES="@$(winpath "$(readlink -f "$list")")"; break; }
    done
    unset VICTORY_WARMUP_MARK VICTORY_WARMUP_RESTART VICTORY_STREAMLINE_DIR
    # The copy helpers by this PC's cores, as the launcher counts them (WideThreads): 3/4, 4 left to the game, 2-24.
    local n; n="$(nproc 2>/dev/null || echo 8)"
    n=$(( n * 3 / 4 < n - 4 ? n * 3 / 4 : n - 4 )); n=$(( n < 2 ? 2 : n > 24 ? 24 : n ))
    export VICTORY_WIDE_THREADS="$n"
  fi
  apply_choices
  for k in "${!mine[@]}"; do export "$k=${mine[$k]}"; done

  stamp="$(date +%Y%m%d-%H%M%S)"
  log="$DATA/logs/session-$stamp.log"
  check_memory
  say "$MODE (version $VERSION, $CONSOLE, settings from the $from) with $RUNNER_NAME. Log: $log"
  {
    echo "# $RUNNER_NAME ($KIND) $MODE v$VERSION $CONSOLE, settings from the $from"
    env | grep -E '^VICTORY_' | sort | sed 's/^/#   /'
  } > "$log"
  cd "$BIN" || die "No $BIN"
  # The game may end asking to be started again (VICTORY_RESTART_EXIT, the F1 menu's restart): at most three times.
  for round in 0 1 2 3; do
    run_win "$BIN/victory.exe" run "$(winpath "$exe")" --console "$CONSOLE" --execute 2>&1 | tee -a "$log"
    code="${PIPESTATUS[0]}"
    [ "$code" = "${VICTORY_RESTART_EXIT:-75}" ] && [ $round -lt 3 ] || break
    say "The game asked to start again: starting it again."
  done
  stop_wineserver
  say "The game ended (code $code). Log: $log"
  return "$code"
}

# ------------------------------------------------------------------------------------------------ main
if [ $DO_CHECK = 1 ]; then check_system; exit $?; fi
# Nothing asked: the native launcher (it calls this script back with --mode). Without python3 the Windows one.
if [ "$ARGC" -eq 0 ] && [ -f "$HERE/julia-launcher.py" ] && command -v python3 >/dev/null; then
  exec python3 "$HERE/julia-launcher.py"
fi
[ -n "$BIN" ] || die "victory.exe was not found beside this script or one folder up: unpack the whole Linux package."
check_maps >/dev/null || true
export_runner_env
prepare_prefix

if [ $DO_WINECFG = 1 ]; then NO_WRAP=1 run_win winecfg; exit $?; fi
if [ $DO_DOTNET = 1 ]; then
  say "Installing .NET Framework 4.8 in the prefix (slow, once; Wine Mono is set aside for it)..."
  run_winetricks -q --force dotnet48 || die "winetricks dotnet48 failed (see above)."
  say ".NET Framework 4.8 installed. Start ./play.sh again."
  exit 0
fi

if [ -n "$MODE" ]; then
  play_mode; exit $?
fi
if [ ! -f "$BIN/$LAUNCHER_NAME" ]; then
  die "$LAUNCHER_NAME is not beside victory.exe. Use --mode to start the game without it."
fi
say "Julia's Launcher with $RUNNER_NAME. Its window did not open in our first Wine Mono test: if it stays empty, close this (Ctrl+C) and play without it, ./play.sh --mode UltraLow --game <folder>, or try --dotnet once."
[ -n "$GAME" ] && export VI_LINUX_GAME_DIR="$(readlink -f "$GAME")"
cd "$BIN" || exit 1
check_memory
run_win "$BIN/$LAUNCHER_NAME" 2>&1 | tee -a "$DATA/logs/launcher.log"
code="${PIPESTATUS[0]}"
stop_wineserver
exit "$code"
