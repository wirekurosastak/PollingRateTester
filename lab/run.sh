#!/bin/bash
# Lets Wireinput measure devices with known behaviour, in virtual machines with Fedora's kernel. Needs podman (or docker),
# .NET and /dev/kvm. Nothing of it touches your own mouse.
#
#   lab/run.sh                  everything
#   lab/run.sh usb gamepad      only these scenarios (see guest.py)
set -euo pipefail
cd "$(dirname "$0")/.."

all=(rates fast missed buttons gamepad usb permission window)
[ $# -gt 0 ] && scenarios=("$@") || scenarios=("${all[@]}")
engine=$(command -v podman || command -v docker) || { echo "podman or docker is needed." >&2; exit 3; }
[ -w /dev/kvm ] || { echo "/dev/kvm is needed: turn on virtualisation in the BIOS." >&2; exit 3; }

work=lab/out
mkdir -p "${work:?}/results"
rm -rf "${work:?}/root"
rm -f "${work:?}"/results/* "${work:?}"/*.log "${work:?}"/*.png
"$engine" build -q -t wireinput-lab lab > /dev/null
dotnet publish src/Wireinput -c Release -r linux-x64 -o "$work/root/usr/lib/wireinput" -v q --nologo
mkdir -p "$work/root/usr/bin" "$work/root/usr/share/polkit-1/actions"
ln -sf ../lib/wireinput/Wireinput "$work/root/usr/bin/wireinput"
cp packaging/linux/io.github.wirekurosastak.wireinput.policy "$work/root/usr/share/polkit-1/actions/"
cp lab/guest.py "$work/"
"$engine" run --rm --security-opt label=disable -v "$PWD:/source:ro" -v "$PWD/$work:/work" wireinput-lab \
    g++ -std=c++20 -O2 -Wall -Wextra -o /work/root/usr/bin/fakedevice /source/lab/fakedevice.cpp

machine() {
    local name=$1
    timeout 150 "$engine" run --rm --security-opt label=disable --device /dev/kvm -v "$PWD/$work:/work" wireinput-lab \
        sh -c 'cp -r /work/root/. / && exec vng -r /lib/modules/*/vmlinuz --force-9p --user root --rwdir /work --overlay-rwdir /etc --overlay-rwdir /run --cpus 4 --memory 2G -- python3 /work/guest.py "$1"' \
        lab "$name" > "$work/$name.log" 2>&1 || true
    grep -v '^$' "$work/$name.log"
}

# Measuring time needs machines that aren't in each other's way.
jobs=${LAB_JOBS:-$(( $(nproc) / 4 > 0 ? $(nproc) / 4 : 1 ))}
for name in "${scenarios[@]}"; do
    while [ "$(jobs -rp | wc -l)" -ge "$jobs" ]; do wait -n || true; done
    machine "$name" &
done
wait

failed=()
for name in "${scenarios[@]}"; do
    [ "$(cat "$work/results/$name" 2> /dev/null)" = passed ] || failed+=("$name")
done
echo
if [ ${#failed[@]} -gt 0 ]; then
    echo "Failed: ${failed[*]}. Logs: $work/<name>.log"
    exit 1
fi
echo "All ${#scenarios[@]} scenarios passed."
