#!/usr/bin/env bash
# Generates the constants listed in tools/constants.spec from the kernel UAPI headers of every
# supported architecture:
#   Sources/linux.common/constants.g.cs           constants with the same value everywhere
#   Sources/linux.specific/constants.g.arch-*.cs  constants whose value depends on the architecture
#
#   tools/generate-constants.sh <headers root>
#     <headers root>/{x86,arm64,arm}: headers from tools/install-kernel-headers.sh <version> <arch> <dir>
#
# Needs clang (it cross-compiles for every architecture without a cross toolchain).
#
# constants.spec:
#   @headers <h> ...  starts a group: the headers its constants come from
#   @type <T>         C# type of the following names: byte, short, ushort, int, uint, long, ulong
#   NAME              a constant
#   NAME=EXPR         a constant named NAME with the value of the C expression EXPR
#   PREFIX*           every object-like macro and enumerator in the group's headers starting with PREFIX
#   !NAME             leaves a name out of the group (non-integer macros, kernel internals)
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
  --exclude='constants.g.*' | awk '{print $4}' | sort -u > "$work/defined"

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

: > "$work/common"; for a in "${archs[@]}"; do : > "$work/specific-$a"; done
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
  while read -r type pattern; do
    if [[ $pattern == *'*' ]]; then
      grep -h "^${pattern%\*}" "$macros" "$enums" | awk -v t="$type" '{print t, $1, $1}' >> "$work/names" || true
    elif [[ $pattern == *=* ]]; then
      echo "$type ${pattern%%=*} ${pattern#*=}" >> "$work/explicit"
    else
      echo "$type $pattern $pattern" >> "$work/names"
    fi
  done < "$work/patterns"
  # drop hand-written names, exclusions (except for NAME=EXPR, which also wins over a pattern) and
  # duplicates (first type wins)
  awk -v x="$work/explicit" -v d="$work/defined" 'FILENAME == d {def[$1] = 1; next} FILENAME != x && FILENAME != ARGV[ARGC - 1] {skip[$1] = 1; next}
    !($2 in def) && !seen[$2]++ && (FILENAME == x || !($2 in skip))' \
    "$work/defined" "$work/excluded" "$work/explicit" "$work/names" > "$work/typed"
  [[ -s $work/typed ]] || return 0
  awk '{print $2, $3}' "$work/typed" > "$work/list"
  for a in "${archs[@]}"; do evaluate "$a" "$work/headers" "$work/list" | sort > "$work/val-$a"; done
  local -A vx=() v64=() v32=()
  local n v
  while read -r n v; do vx[$n]=$v; done < "$work/val-x64"
  while read -r n v; do v64[$n]=$v; done < "$work/val-arm64"
  while read -r n v; do v32[$n]=$v; done < "$work/val-arm32"
  while read -r type name _; do
    if [[ ${vx[$name]} == "${v64[$name]}" && ${vx[$name]} == "${v32[$name]}" ]]; then
      echo "    public static $type $name => $(csharp_value "$type" "${vx[$name]}" "$name");" >> "$work/common"
    else
      echo "    public static $type $name => $(csharp_value "$type" "${vx[$name]}" "$name");" >> "$work/specific-x64"
      echo "    public static $type $name => $(csharp_value "$type" "${v64[$name]}" "$name");" >> "$work/specific-arm64"
      echo "    public static $type $name => $(csharp_value "$type" "${v32[$name]}" "$name");" >> "$work/specific-arm32"
    fi
  done < "$work/typed"
}

type=int
while read -r line; do
  line=${line%%#*}; read -r -a words <<< "$line"
  (( ${#words[@]} )) || continue
  case ${words[0]} in
    @headers)
      flush_group; group=$((group + 1))
      : > "$work/patterns"; : > "$work/excluded"
      { echo '#include <linux/types.h>'; echo '#include <linux/const.h>'; for h in "${words[@]:1}"; do echo "#include <$h>"; done; } > "$work/headers" ;;
    @type) type=${words[1]} ;;
    *) for w in "${words[@]}"; do
         if [[ $w == '!'* ]]; then echo "${w#!}" >> "$work/excluded"; else echo "$type $w" >> "$work/patterns"; fi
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
    echo "namespace ScuroGuardiano.LibC;"
    echo
    echo "public static partial class LibC"
    echo "{"
    cat "$2"
    echo "}"
  } > "$1"
}
write "$sources/linux.common/constants.g.cs" "$work/common"
for a in "${archs[@]}"; do write "$sources/linux.specific/constants.g.arch-$a.cs" "$work/specific-$a"; done
echo "common: $(wc -l < "$work/common"), per architecture: $(wc -l < "$work/specific-x64")"
