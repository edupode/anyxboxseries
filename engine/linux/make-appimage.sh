#!/usr/bin/env bash
# The Linux package as an AppImage (.github/workflows/release.yml, on Linux): everything of VIctory-Linux-<v>.tar.gz
# inside, Julia's Launcher for Linux (julia-launcher.py) as what it opens. It uses the system's python3 (with Tkinter,
# else zenity); `<AppImage> play.sh ...` runs play.sh itself. Games, prefix and logs stay in ~/.local/share/victory-linux,
# as with the tar.gz.
#
#   linux/make-appimage.sh dist/VIctory-Linux-0.3.58.tar.gz dist/VIctory-Linux-0.3.58-x86_64.AppImage
#
# appimagetool comes from $APPIMAGETOOL (default: appimagetool on the PATH).
set -euo pipefail
tgz="$1"; out="$2"
tool="${APPIMAGETOOL:-appimagetool}"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
tar -xzf "$tgz" -C "$work"
pkg="$(find "$work" -mindepth 1 -maxdepth 1 -type d -name 'VIctory-Linux-*' | head -n1)"
[ -n "$pkg" ] || { echo "no VIctory-Linux-* folder in $tgz" >&2; exit 1; }
app="$work/AppDir"
mkdir -p "$app/usr/share"
mv "$pkg" "$app/usr/share/victory-linux"

cat > "$app/AppRun" <<'EOF'
#!/bin/sh
# Julia's Launcher for Linux (AppImage). "play.sh" as the first argument runs play.sh with the rest.
here="$(dirname "$(readlink -f "$0")")/usr/share/victory-linux"
if [ "${1:-}" = play.sh ]; then shift; exec bash "$here/play.sh" "$@"; fi
if command -v python3 >/dev/null 2>&1; then exec python3 "$here/julia-launcher.py" "$@"; fi
msg="Julia's Launcher needs python3 (with Tkinter, or zenity). Without it: $APPIMAGE play.sh --mode UltraLow --game /path/to/your/game"
if command -v zenity >/dev/null 2>&1; then zenity --error --no-markup --text "$msg"; else echo "$msg" >&2; fi
exit 1
EOF
chmod 755 "$app/AppRun"

cat > "$app/julia-launcher.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=Julia's Launcher
Comment=VIctory through Proton or Wine, by edupode
Exec=AppRun
Icon=julia-launcher
Categories=Game;
Terminal=false
EOF
cp "$app/usr/share/victory-linux/icon.png" "$app/julia-launcher.png"
ln -sf julia-launcher.png "$app/.DirIcon"

ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$tool" --no-appstream "$app" "$out"
echo "$out: $(stat -c %s "$out") bytes"
