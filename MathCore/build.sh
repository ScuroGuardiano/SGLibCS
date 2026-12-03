#!/usr/bin/env bash
# Usage: ./build.sh [build|test|pack|publish-demo]
set -euo pipefail
cd "$(dirname "$0")"

rustup target list --installed | grep -qx wasm32-wasip1 || rustup target add wasm32-wasip1

case "${1:-build}" in
  build)
    dotnet build MathCore.slnx -c Release
    ;;
  test)
    (cd native && cargo test --locked)
    dotnet test MathCore.slnx
    ;;
  pack)
    dotnet pack ScuroGuardiano.Ports.MathCore -c Release -o artifacts
    ;;
  publish-demo)
    dotnet publish ScuroGuardiano.Ports.MathCore.Demo -c Release -r "${RID:-linux-x64}"
    ;;
  *)
    echo "usage: $0 [build|test|pack|publish-demo]" >&2
    exit 2
    ;;
esac
