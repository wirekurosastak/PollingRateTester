#!/bin/bash
# Builds everything for a release into dist/: a single .exe for Windows, and .rpm, .deb and .tar.gz for Linux. All of it can
# be built on one computer. Needs .NET, and nfpm or podman (docker).
#
#   tools/package.sh                       Windows and Linux for this kind of processor
#   tools/package.sh win-x64 linux-arm64   only these
set -euo pipefail
cd "$(dirname "$0")/.."
[ $# -gt 0 ] || set -- win-x64 "linux-$([ "$(uname -m)" = aarch64 ] && echo arm64 || echo x64)"

VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
export VERSION
rm -rf dist
mkdir dist
for target; do
    dotnet publish src/Wireinput -c Release -r "$target" -o "dist/$target" -v q --nologo
    if [[ $target == win-* ]]; then
        mv "dist/$target/Wireinput.exe" "dist/Wireinput-$VERSION-$target.exe"
        rmdir "dist/$target"
        continue
    fi
    export MACHINE=${target#linux-}
    ARCH=$([ "$MACHINE" = x64 ] && echo amd64 || echo "$MACHINE")
    export ARCH
    if command -v nfpm > /dev/null; then
        nfpm=(nfpm)
    else
        engine=$(command -v podman || command -v docker) || { echo "nfpm, podman or docker is needed." >&2; exit 3; }
        nfpm=("$engine" run --rm --security-opt label=disable -v "$PWD:/work" -w /work -e ARCH -e VERSION -e MACHINE ghcr.io/goreleaser/nfpm)
    fi
    for kind in rpm deb; do
        "${nfpm[@]}" package --config packaging/linux/nfpm.yaml --packager "$kind" --target dist/ > /dev/null
    done
    cp LICENSE THIRD-PARTY.md "dist/$target/"
    tar -C dist --transform "s,^$target,wireinput," -czf "dist/wireinput-$VERSION-$target.tar.gz" "$target"
    rm -r "dist/${target:?}"
done
ls -lh dist
