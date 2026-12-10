#!/usr/bin/env bash

# ====================================
# ====== AI TRANSPARENCY NOTICE ======
# This file was created by an AI
#
# Model: Claude Opus 5.5
# Model: Gemini 4 Neon
# ====================================

# Usage: ./build.sh [build|test|pack|publish-demo]
set -euo pipefail
cd "$(dirname "$0")"

cmd="${1:-build}"
case "$cmd" in
  build|test|pack|publish-demo)
    ;;
  *)
    echo "usage: $0 [build|test|pack|publish-demo]" >&2
    exit 2
    ;;
esac

rustup target list --installed | grep -qx wasm32-wasip1 || rustup target add wasm32-wasip1

case "$cmd" in
  build)
    dotnet build MathCore.slnx -c Release
    ;;
  test)
    (cd rust && cargo test --locked --workspace && cargo test --locked --workspace --release)
    dotnet test --project ScuroGuardiano.Ports.MathCore.Tests
    ;;
  pack)
    # The Native package gets only this machine's library; CI packs all platforms.
    for p in ScuroGuardiano.Ports.MathCore ScuroGuardiano.Ports.MathCore.Native ScuroGuardiano.Ports.MathCore.Wasm; do
      dotnet pack "$p" -c Release -o artifacts
    done
    ;;
  publish-demo)
    dotnet publish ScuroGuardiano.Ports.MathCore.Demo -c Release -r "${RID:-linux-x64}"
    ;;
esac
