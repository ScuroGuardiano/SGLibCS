#!/usr/bin/env bash
# ====================================
# ====== AI TRANSPARENCY NOTICE ======
# This file was created by an AI
#
# Model: Claude Opus 5.5
# Model: Gemini 4 Neon
# ====================================

# Generates the constants listed in tools/constants.spec from the kernel UAPI headers of every
# supported architecture:
#   Sources/linux.common/<header>.g.cs           constants with the same value everywhere
#   Sources/linux.specific/<header>.g.arch-*.cs  constants whose value depends on the architecture
# where <header> is the @file the constant is listed under (sys/mman.h -> sys/mman.g.cs).
#
#   tools/generate-constants.sh <headers root>
#     <headers root>/{x86,arm64,arm}: headers from tools/install-kernel-headers.sh <version> <arch> <dir>
#
# Needs clang (it cross-compiles for every architecture without a cross toolchain).
#
# constants.spec:
#   @headers <h> ...  starts a group: the headers its constants come from
#   @type <T>         C# type of the following names: byte, short, ushort, int, uint, long, ulong
#   @file <h>         the header the following names are written to, as in #include <h>: the glibc header
#                     that defines most of them, or the kernel header if glibc has none of them
#   NAME              a constant
#   NAME=EXPR         a constant named NAME with the value of the C expression EXPR
#   PREFIX*           every object-like macro and enumerator in the group's headers starting with PREFIX
#   !NAME, !PREFIX*   removes matching names from earlier wildcard expansions in the group
# Names already defined in Sources/ (outside the generated files) are skipped: those are hand-written.
set -euo pipefail
export LC_ALL=C # stable sort order: the output is committed

root=$(cd "$1" && pwd)
here=$(cd "$(dirname "$0")" && pwd)
sources=$here/../Sources
spec=$here/constants.spec
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

declare -A triple=([x64]=x86_64-linux-gnu [arm64]=aarch64-linux-gnu [arm32]=armv7-linux-gnueabihf)
declare -A hdrs=([x64]=$root/x86 [arm64]=$root/arm64 [arm32]=$root/arm)
archs=(x64 arm64 arm32)

# Names written by hand.
grep -rhoE 'public static [A-Za-z0-9_*]+ [A-Za-z_][A-Za-z0-9_]* =>' "$sources" --include=*.cs \
  --exclude='*.g.cs' --exclude='*.g.arch-*.cs' | awk '{print $4}' | sort -u > "$work/defined"

# Prints the value of every name for one architecture: "NAME VALUE" (64-bit, signed).
evaluate() { # <arch> <headers file> <names file>
  local c=$work/eval.c
  # two 32-bit halves: awk and the assemblers do not all handle 64-bit values the same way
  { cat "$2"; awk '{printf "const unsigned int __lo_%s = (unsigned int)(unsigned long long)(%s);\n", $1, $2; printf "const unsigned int __hi_%s = (unsigned int)((unsigned long long)(%s) >> 32);\n", $1, $2}' "$3"; } > "$c"
  clang --target="${triple[$1]}" -nostdinc -ffreestanding -isystem "$(clang -print-resource-dir)/include" \
    -isystem "${hdrs[$1]}" -O0 -S -o "$work/eval.s" "$c" 2>"$work/err" || {
    echo "error evaluating constants for $1:" >&2; grep error "$work/err" | head -20 >&2
    grep -oE "eval.c:[0-9]+" "$work/err" | cut -d: -f2 | sort -un | head -20 | while read -r l; do sed -n "${l}p" "$c"; done >&2; exit 1; }
  awk '/^__(lo|hi)_[A-Za-z0-9_]+:/ { label = substr($1, 1, length($1) - 1); next }
       label != "" && ($1 == ".long" || $1 == ".word") { print label, $2; label = ""; next }
       label != "" && $1 == ".zero" { print label, 0; label = "" }' "$work/eval.s" > "$work/halves"
  local -A half=()
  local label value name
  while read -r label value; do half[$label]=$value; done < "$work/halves"
  while read -r name _; do
    [[ -n ${half[__lo_$name]:-} && -n ${half[__hi_$name]:-} ]] || { echo "no value for $name on $1" >&2; exit 1; }
    echo "$name $(( ((${half[__hi_$name]} & 0xFFFFFFFF) << 32) | (${half[__lo_$name]} & 0xFFFFFFFF) ))"
  done < "$3"
}

csharp_value() { # <type> <value> <name> -> C# expression
  local t=$1 v=$2 hex
  hex=$(printf '0x%X' "$v")
  # hexadecimal, except for small values and syscall numbers
  local lit=$v
  if (( v < 0 || v >= 256 )) && [[ $3 != SYS_* ]]; then lit=$hex; fi
  case $t in
    int)
      if (( v >= -2147483648 && v <= 2147483647 )); then
        (( v < 0 )) && echo "$v" || echo "$lit"
      elif (( v >= 0 && v <= 4294967295 )); then echo "unchecked((int)$hex)"
      else echo "value $v does not fit int" >&2; return 1; fi ;;
    uint) (( v >= 0 && v <= 4294967295 )) || { echo "value $v does not fit uint" >&2; return 1; }; echo "${lit}U" ;;
    short) (( v >= -32768 && v <= 32767 )) || { echo "value $v does not fit short" >&2; return 1; }; echo "$v" ;;
    ushort) (( v >= 0 && v <= 65535 )) || { echo "value $v does not fit ushort" >&2; return 1; }; echo "$lit" ;;
    byte) (( v >= 0 && v <= 255 )) || { echo "value $v does not fit byte" >&2; return 1; }; echo "$lit" ;;
    long) (( v < 0 )) && echo "${v}L" || echo "${lit}L" ;;
    ulong) (( v < 0 )) && echo "${hex}UL" || echo "${lit}UL" ;;
    *) echo "unknown type $t" >&2; return 1 ;;
  esac
}

mkdir "$work/out"
group=0
flush_group() {
  (( group > 0 )) || return 0
  # expand patterns against the macros and enumerators of the group's headers (x86 headers)
  local macros=$work/macros enums=$work/enums
  clang --target=x86_64-linux-gnu -nostdinc -ffreestanding -isystem "$(clang -print-resource-dir)/include" \
    -isystem "${hdrs[x64]}" -E -dM -x c "$work/headers" 2>/dev/null \
    | awk '$1 == "#define" && $2 !~ /\(/ && $2 !~ /^_/ {print $2}' | sort -u > "$macros"
  : > "$enums"
  for h in $(sed -n 's/^#include <\(.*\)>$/\1/p' "$work/headers"); do
    awk '/^enum[^;]*$/ {e = 1; next} e && /^};/ {e = 0} e && match($0, /^[ \t]+[A-Z][A-Za-z0-9_]*[ \t]*([=,]|$)/) {s = substr($0, RSTART, RLENGTH); gsub(/[ \t=,]/, "", s); print s}' "${hdrs[x64]}/$h"
  done | sort -u > "$enums"
  : > "$work/names"; : > "$work/explicit"
  while read -r type file pattern; do
    if [[ $type == '!' ]]; then
      if [[ $pattern == *'*' ]]; then
        local prefix=${pattern%\*}
        awk -v p="$prefix" '$5 != "w" || substr($2, 1, length(p)) != p' "$work/names" > "$work/names.tmp"
      else
        awk -v n="$pattern" '$5 != "w" || $2 != n' "$work/names" > "$work/names.tmp"
      fi
      mv "$work/names.tmp" "$work/names"
    elif [[ $pattern == *'*' ]]; then
      grep -h "^${pattern%\*}" "$macros" "$enums" | awk -v t="$type" -v f="$file" '{print t, $1, $1, f, "w"}' >> "$work/names" || true
    elif [[ $pattern == *=* ]]; then
      echo "$type ${pattern%%=*} ${pattern#*=} $file e" >> "$work/explicit"
    else
      echo "$type $pattern $pattern $file e" >> "$work/names"
    fi
  done < "$work/patterns"
  # drop hand-written names and duplicates (NAME=EXPR wins over patterns; first type wins)
  awk -v d="$work/defined" 'FILENAME == d {def[$1] = 1; next}
    !($2 in def) && !seen[$2]++ {print $1, $2, $3, $4}' \
    "$work/defined" "$work/explicit" "$work/names" > "$work/typed"
  [[ -s $work/typed ]] || return 0
  awk '{print $2, $3}' "$work/typed" > "$work/list"
  for a in "${archs[@]}"; do evaluate "$a" "$work/headers" "$work/list" | sort > "$work/val-$a"; done
  local -A vx=() v64=() v32=()
  local n v
  while read -r n v; do vx[$n]=$v; done < "$work/val-x64"
  while read -r n v; do v64[$n]=$v; done < "$work/val-arm64"
  while read -r n v; do v32[$n]=$v; done < "$work/val-arm32"
  # $work/out/<file>/{common,arch-<a>}: one directory per header (sys/mman.h -> sys/mman)
  local out
  while read -r type name _ file; do
    out=$work/out/${file%.h}
    mkdir -p "$out"
    if [[ ${vx[$name]} == "${v64[$name]}" && ${vx[$name]} == "${v32[$name]}" ]]; then
      echo "    public static $type $name => $(csharp_value "$type" "${vx[$name]}" "$name");" >> "$out/common"
    else
      echo "    public static $type $name => $(csharp_value "$type" "${vx[$name]}" "$name");" >> "$out/arch-x64"
      echo "    public static $type $name => $(csharp_value "$type" "${v64[$name]}" "$name");" >> "$out/arch-arm64"
      echo "    public static $type $name => $(csharp_value "$type" "${v32[$name]}" "$name");" >> "$out/arch-arm32"
    fi
  done < "$work/typed"
}

type=int
file=
while read -r line; do
  line=${line%%#*}; read -r -a words <<< "$line"
  (( ${#words[@]} )) || continue
  case ${words[0]} in
    @headers)
      flush_group; group=$((group + 1)); file=
      : > "$work/patterns"
      { echo '#include <linux/types.h>'; echo '#include <linux/const.h>'; for h in "${words[@]:1}"; do echo "#include <$h>"; done; } > "$work/headers" ;;
    @type) type=${words[1]} ;;
    @file) file=${words[1]} ;;
    *) for w in "${words[@]}"; do
         if [[ $w == '!'* ]]; then echo "! - ${w#!}" >> "$work/patterns"; continue; fi
         [[ -n $file ]] || { echo "constants.spec: no @file for $w" >&2; exit 1; }
         echo "$type $file $w" >> "$work/patterns"
       done ;;
  esac
done < "$spec"
flush_group

write() { # <file> <body>
  {
    echo "// <auto-generated>"
    echo "// Generated by tools/generate-constants.sh from tools/constants.spec and the Linux UAPI headers. Do not edit."
    echo "// </auto-generated>"
    echo
    echo "// ===================================="
    echo "// ====== AI TRANSPARENCY NOTICE ======"
    echo "// This file was created by an AI"
    echo "//"
    echo "// Model: Claude Opus 5.5"
    echo "// Model: Gemini 4 Neon"
    echo "// ===================================="
    echo
    echo "namespace ScuroGuardiano.LibC;"
    echo
    echo "public static partial class LibC"
    echo "{"
    cat "$2"
    echo "}"
  } > "$1"
}
# Generated files that are no longer produced go away.
find "$sources/linux.common" "$sources/linux.specific" \( -name '*.g.cs' -o -name '*.g.arch-*.cs' \) -delete
common=0 specific=0 files=0
while IFS= read -r out; do
  name=${out#"$work/out/"}
  mkdir -p "$(dirname "$sources/linux.common/$name")" "$(dirname "$sources/linux.specific/$name")"
  if [[ -f $out/common ]]; then
    write "$sources/linux.common/$name.g.cs" "$out/common"; common=$((common + $(wc -l < "$out/common"))); files=$((files + 1))
  fi
  if [[ -f $out/arch-x64 ]]; then
    for a in "${archs[@]}"; do write "$sources/linux.specific/$name.g.arch-$a.cs" "$out/arch-$a"; done
    specific=$((specific + $(wc -l < "$out/arch-x64"))); files=$((files + 1))
  fi
done < <(find "$work/out" \( -name common -o -name 'arch-x64' \) -print0 | xargs -0 -r -n1 dirname | sort -u)
echo "common: $common, per architecture: $specific, in $files files"
