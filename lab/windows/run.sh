#!/bin/bash
# Tries the Windows version without Windows: under Wine, in a container without a screen, sound or network. Needs podman (or
# docker) and .NET. It shows that Raw Input is read right. It can't show how evenly Windows itself delivers the reports.
set -euo pipefail
cd "$(dirname "$0")/../.."
engine=$(command -v podman || command -v docker) || { echo "podman or docker is needed." >&2; exit 3; }
out=$PWD/lab/out
mkdir -p "$out"
rm -f "${out:?}"/windows-*
"$engine" build -q -t wireinput-lab-windows lab/windows > /dev/null
dotnet publish src/Wireinput -c Release -r win-x64 -o "$out/windows" -v q --nologo
"$engine" run --rm --network none --shm-size 1g --security-opt label=disable -v "$PWD:/source:ro" -v "$out:/work" wireinput-lab-windows \
    timeout 150 python3 /source/lab/windows/guest.py
