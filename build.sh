#!/usr/bin/env bash
set -euo pipefail

OS="${1:-}"
ENV="${2:-}"

if [[ -z "$OS" || -z "$ENV" ]]; then
  echo "Usage: ./build.sh <windows|macos|linux> <prod|dev>"
  exit 1
fi

case "$OS" in
  windows) RID="win-x64" ;;
  macos)   RID="osx-x64" ;;   # switch to osx-arm64 if desired
  linux)   RID="linux-x64" ;;
  *)
    echo "Unknown OS: $OS (expected windows|macos|linux)"
    exit 1
    ;;
esac

case "$ENV" in
  prod) CONFIG="Release"; DEFINE="PROD" ;;
  dev)  CONFIG="Debug";   DEFINE="DEV"  ;;
  *)
    echo "Unknown ENV: $ENV (expected prod|dev)"
    exit 1
    ;;
esac

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$ROOT_DIR/PersistLauncher.App/PersistLauncher.App.csproj"

OUTDIR="$ROOT_DIR/artifacts/$OS/$ENV/publish"
mkdir -p "$OUTDIR"

echo "Building PersistLauncher: OS=$OS RID=$RID ENV=$ENV CONFIG=$CONFIG -> $OUTDIR"

dotnet restore "$PROJECT"

dotnet publish "$PROJECT"   -c "$CONFIG"   -r "$RID"   --self-contained false   -p:DefineConstants="$DEFINE"   -p:DebugType=portable   -o "$OUTDIR"

echo "Publish complete: $OUTDIR"
