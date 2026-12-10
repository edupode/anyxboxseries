# The mod catalog

*Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode.*

`mods.json` lists the mods the trainer's **Mods** window offers; `mods.json.sig` is its Ed25519 signature. The
launcher shows nothing from a catalog whose signature does not match one of the keys in `launcher/Catalog.cs`, and it
keeps the copy it already had when the downloaded one is older or of a newer format.

**Do not edit these files by hand.** A release does it: push a tag `mod-<id>-v<x.y.z>` and
`.github/workflows/mods.yml` builds `mods/<id>`, releases `<id>.dll`, writes the mod into `mods.json`
(`tools/CatalogTool set`), signs it with the `CATALOG_SIGNING_KEY` secret, commits both files to `main` and announces
the mod on Discord.

Each entry: `id`, `version`, `name` and `description` by language, `author`, `license`, `source`, `file` (always a
release of this repository), `sha256`, `size`, `game_exe`, `min_launcher`, `conflicts`. The launcher checks the
downloaded DLL against `sha256` and `size` before it writes anything.

To replace the key: `target\CatalogTool.exe keygen` (build it with `tools\build.cmd`) prints the new seed on stdout:
pipe it into `gh secret set CATALOG_SIGNING_KEY`, add the public key to `Catalog.Keys` next to the old one, release
the launcher, and only remove the old key once that release is out.
