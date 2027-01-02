#!/usr/bin/env bash
# Makes the portable download for game launchers (and for anyone who prefers a zip). Run in Git Bash: bash app/package.sh <version> [output folder]
# It holds the app, recomplauncher.json, and in bundle/ the engine's source and the build tools, so setting up downloads almost nothing.
set -euo pipefail
version="${1:?usage: bash app/package.sh <version> [output folder]}"
out="$(cd "${2:-$(dirname "$0")/..}" && pwd)"
cd "$(dirname "$0")/.."
built="$(sed -n 's/.*AssemblyVersion("\([0-9.]*\)\.0").*/\1/p' app/Window.cs)"
[ "$version" = "$built" ] || { echo "version $version was asked for, but app/Window.cs says $built" >&2; exit 1; }
python app/make-manifest.py
git diff --exit-code -- recomplauncher.json || { echo "recomplauncher.json was not up to date: commit it" >&2; exit 1; }

work="$out/package"
rm -rf "$work"
mkdir -p "$work"
bash app/build.sh "$work"
mv "$work/Ben 10 Setup.exe" "$work/Ben 10 Alien Force.exe"
cp recomplauncher.json README.md LICENSE LICENSE-MIT.txt NOTICE.txt "$work/"
# Files in the folder HAVE, if it is set, are not downloaded again; their checksums are checked all the same
if [ -n "${HAVE:-}" ]; then
    mkdir -p "$work/bundle"
    for file in "$HAVE"/*; do cp "$file" "$work/bundle/$(basename "$file").part"; done
fi
"$work/Ben 10 Alien Force.exe" --bundle "$work/bundle" | cat
test "$(ls "$work/bundle" | wc -l)" = 9

zip="$out/Ben10AlienForceRecomp-v$version-Windows-x64.zip"
rm -f "$zip"
# Stored, not compressed again: nearly everything in it is an archive already
python - "$work" "$zip" <<'PY'
import pathlib, sys, zipfile
work = pathlib.Path(sys.argv[1])
with zipfile.ZipFile(sys.argv[2], 'w') as z:
    for file in sorted(work.rglob('*')):
        if file.is_file(): z.write(file, file.relative_to(work).as_posix())
PY
rm -rf "$work"
ls -l "$zip"
