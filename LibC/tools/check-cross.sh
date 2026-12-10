#!/usr/bin/env bash

# ====================================
# ====== AI TRANSPARENCY NOTICE ======
# This file was created by an AI
#
# Model: Claude Opus 5.5
# Model: Gemini 4 Neon
# ====================================

# Checks the platform assembly of an architecture this machine cannot run, against that architecture's
# glibc and kernel headers: struct layouts and SizeOf, constants, syscall numbers, and that every
# P/Invoke symbol exists in its glibc.
#
#   tools/check-cross.sh <x64|arm64|arm32> <kernel headers> [net11.0|netstandard2.0]
#     <kernel headers>: tools/install-kernel-headers.sh <version> <x86|arm64|arm> <dir>
#
# Needs clang and the cross glibc of the target (Debian/Ubuntu: libc6-dev-armhf-cross,
# libc6-dev-arm64-cross).
set -euo pipefail

arch=$1
kernel=$(cd "$2" && pwd)
tfm=${3:-net11.0}
here=$(cd "$(dirname "$0")" && pwd)
root=$here/..
case $arch in
  x64)   ptr=8; target=x86_64-linux-gnu;      triple=x86_64-linux-gnu;   rid=linux-x64;   extra=() ;;
  arm64) ptr=8; target=aarch64-linux-gnu;     triple=aarch64-linux-gnu;  rid=linux-arm64; extra=() ;;
  arm32) ptr=4; target=armv7-linux-gnueabihf; triple=arm-linux-gnueabihf; rid=linux-arm;  extra=(-D_FILE_OFFSET_BITS=64) ;;
  *) echo "unknown architecture $arch" >&2; exit 2 ;;
esac
# the cross glibc, or the native one when checking the host architecture
sysroot=/usr/$triple
[[ -d $sysroot/include ]] || sysroot=/usr
includes=(-isystem "$sysroot/include")
[[ -d /usr/include/$triple ]] && includes+=(-isystem "/usr/include/$triple")

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# BlueZ headers do not depend on the architecture: borrow the host's (libbluetooth-dev)
if [[ -d /usr/include/bluetooth && ! -d $sysroot/include/bluetooth ]]; then
  mkdir "$work/bluez" && ln -s /usr/include/bluetooth "$work/bluez/bluetooth"
  includes+=(-isystem "$work/bluez")
fi

dotnet build "$root/ScuroGuardiano.LibC.$rid" -c Release -v q -nologo >/dev/null
dotnet build "$here/CrossCheck" -c Release -v q -nologo >/dev/null
dll=$root/ScuroGuardiano.LibC.$rid/bin/Release/$tfm/ScuroGuardiano.LibC.dll
check() { dotnet "$here/CrossCheck/bin/Release/net11.0/CrossCheck.dll" "$@"; }

check layouts "$dll" "$ptr" "$root/ScuroGuardiano.LibC.Tests/StructTests.cs" "$work/c"
check constants "$dll" "$root/ScuroGuardiano.LibC.Tests/ConstantsTests.cs" "$work/c"

failed=0
for c in "$work"/c/*.c; do
  # kernel headers first: they are newer than the C library's
  if ! clang --target="$target" -nostdinc -isystem "$(clang -print-resource-dir)/include" -isystem "$kernel" \
      "${includes[@]}" "${extra[@]}" -fsyntax-only -Wno-everything "$c" 2> "$work/err"; then
    grep -oE '(static assertion failed|error):.*' "$work/err" | sed "s|^|$(basename "$c" .c): |" >&2
    failed=$((failed + 1))
  fi
done
echo "$arch ($tfm): $(ls "$work"/c/*.c | wc -l) programs, $failed failed"

libs=()
for soname in libc.so.6 libdl.so.2 libpthread.so.0; do
  if [[ -f $sysroot/lib/$soname ]]; then
    libs+=("$sysroot/lib/$soname")
  elif [[ -f /lib/$triple/$soname ]]; then
    libs+=("/lib/$triple/$soname")
  fi
done
readelf -W --dyn-syms "${libs[@]}" | awk '$7 != "UND" { sub(/@.*/, "", $8); print $8 }' | sort -u > "$work/symbols"
check imports "$dll" | sort -u > "$work/imports"
missing=$(awk '$1 ~ /^lib(c|dl|pthread)/ { print $2 }' "$work/imports" | grep -vxFf "$work/symbols" || true)
echo "$arch ($tfm): $(wc -l < "$work/imports") imports, missing from glibc: ${missing:-none}"
[[ -z $missing ]] || failed=$((failed + 1))

exit $(( failed > 0 ))
