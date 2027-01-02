#!/usr/bin/env bash
# Makes "Ben 10 Setup.exe" with the C# compiler that is part of Windows. Run in Git Bash: bash app/build.sh [output folder]
set -euo pipefail
out="$(cd "${1:-$(dirname "$0")/..}" && pwd -W)"
cd "$(dirname "$0")"
export MSYS2_ARG_CONV_EXCL='*'
"${SYSTEMROOT:-C:/Windows}/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ \
  /win32icon:icon.ico "/out:$out/Ben 10 Setup.exe" \
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll \
  /res:../engine-patches/refresh-120.patch,refresh-120.patch /res:../engine-patches/faster.patch,faster.patch \
  /res:../game-patches/ben10-120fps.pnach,ben10-120fps.pnach /res:../game-patches/ben10-widescreen-2d.pnach,ben10-widescreen-2d.pnach \
  /res:../game-patches/settings-fast.ini,settings-fast.ini \
  Setup.cs Textures.cs Launcher.cs Window.cs
