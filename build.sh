#!/bin/sh
# Builds PaperheadSandbox.dll against an installed copy of PAPERHEAD.
#
#   sh build.sh              build out/PaperheadSandbox.dll
#   sh build.sh --install    build, then copy it into the game's BepInEx/plugins folder
#   sh build.sh --package    build, then make the release zips in dist/
#
# Environment:
#   PAPERHEAD_DIR  the game folder (default: the usual Steam library on Linux)
#   DOTNET         path to the dotnet executable of a .NET SDK (default: ~/.dotnet/dotnet, then dotnet on PATH)
#   BEPINEX_DIR    folder with an unmodified BepInEx 5 (win x64) install to bundle (default: the game folder)
set -e
HERE=$(cd "$(dirname "$0")" && pwd)
GAME="${PAPERHEAD_DIR:-$HOME/.local/share/Steam/steamapps/common/PAPERHEAD}"
MANAGED="$GAME/PAPERHEAD_Data/Managed"

if [ -z "$DOTNET" ]; then
  if [ -x "$HOME/.dotnet/dotnet" ]; then DOTNET="$HOME/.dotnet/dotnet"; else DOTNET=$(command -v dotnet || true); fi
fi
[ -n "$DOTNET" ] || { echo "No .NET SDK found. Install one, or set DOTNET=/path/to/dotnet." >&2; exit 1; }
[ -d "$MANAGED" ] || { echo "PAPERHEAD not found at $GAME. Set PAPERHEAD_DIR to the game folder." >&2; exit 1; }
[ -f "$GAME/BepInEx/core/BepInEx.dll" ] || { echo "BepInEx is not installed in $GAME (see README)." >&2; exit 1; }

# Roslyn ships with the SDK; resolve symlinks so we find the real install.
DOTNET_HOME=$(dirname "$(readlink -f "$DOTNET")")
CSC=$(ls -d "$DOTNET_HOME"/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | tail -1)
[ -n "$CSC" ] || { echo "csc.dll not found under $DOTNET_HOME/sdk" >&2; exit 1; }

mkdir -p "$HERE/out"
RSP="$HERE/out/build.rsp"
{
  echo "-nologo -nostdlib+ -target:library -optimize+ -warn:1"
  echo "-out:\"$HERE/out/PaperheadSandbox.dll\""
  for dll in "$MANAGED"/*.dll; do echo "-reference:\"$dll\""; done
  echo "-reference:\"$GAME/BepInEx/core/BepInEx.dll\""
  echo "-reference:\"$GAME/BepInEx/core/0Harmony.dll\""
  for src in "$HERE"/src/*.cs; do echo "\"$src\""; done
} > "$RSP"
"$DOTNET" "$CSC" "@$RSP"
echo "built $HERE/out/PaperheadSandbox.dll"

case "$1" in
--install)
  mkdir -p "$GAME/BepInEx/plugins/PaperheadSandbox"
  cp "$HERE/out/PaperheadSandbox.dll" "$GAME/BepInEx/plugins/PaperheadSandbox/"
  echo "installed into $GAME/BepInEx/plugins/PaperheadSandbox"
  ;;
--package)
  VERSION=$(sed -n 's/.*Version = "\([^"]*\)".*/\1/p' "$HERE/src/Plugin.cs")
  BEPINEX="${BEPINEX_DIR:-$GAME}"
  DIST="$HERE/dist"
  STAGE="$DIST/stage"
  rm -rf "$STAGE"
  PLUGIN="BepInEx/plugins/PaperheadSandbox"

  # Plugin-only zip, for people who already have BepInEx.
  mkdir -p "$STAGE/plugin/$PLUGIN"
  cp "$HERE/out/PaperheadSandbox.dll" "$HERE/LICENSE" "$STAGE/plugin/$PLUGIN/"
  cp "$HERE/INSTALL.txt" "$STAGE/plugin/$PLUGIN/README.txt"

  # Everything-in-one zip: BepInEx plus the plugin, extracted straight into the game folder.
  mkdir -p "$STAGE/full/BepInEx/core" "$STAGE/full/$PLUGIN/licenses"
  cp "$BEPINEX/winhttp.dll" "$BEPINEX/doorstop_config.ini" "$BEPINEX/.doorstop_version" "$BEPINEX/changelog.txt" "$STAGE/full/"
  cp "$BEPINEX"/BepInEx/core/* "$STAGE/full/BepInEx/core/"
  cp "$STAGE/plugin/$PLUGIN/"* "$STAGE/full/$PLUGIN/"
  cp "$HERE/THIRD-PARTY-NOTICES.md" "$STAGE/full/$PLUGIN/"
  cp "$HERE"/licenses/* "$STAGE/full/$PLUGIN/licenses/"

  rm -f "$DIST"/*.zip
  (cd "$STAGE/plugin" && zip -qrX "$DIST/PaperheadSandbox-$VERSION-plugin-only.zip" BepInEx)
  (cd "$STAGE/full" && zip -qrX "$DIST/PaperheadSandbox-$VERSION-with-BepInEx.zip" winhttp.dll doorstop_config.ini .doorstop_version changelog.txt BepInEx)
  rm -rf "$STAGE"
  ls -l "$DIST"
  ;;
esac
