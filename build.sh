#!/usr/bin/env bash
set -euo pipefail

OS="${1:-}"
ENV="${2:-}"

if [[ -z "$OS" || -z "$ENV" ]]; then
  echo "Usage: ./build.sh <windows|macos|linux> <prod|dev>"
  echo ""
  echo "macOS signing/notarization (optional, macos only):"
  echo "  SIGN=1 ./build.sh macos prod"
  echo "  Env vars:"
  echo "    SIGN               1 to sign+notarize after publish (default 0)"
  echo "    APP_BUNDLE         path to the .app to sign (default: first *.app under the publish dir)"
  echo "    SIGN_IDENTITY      codesign identity (default: auto-detected Developer ID Application)"
  echo "    TEAM_ID            Apple Developer Team ID (default: BE294M7T72)"
  echo "    KEYCHAIN_PROFILE   notarytool profile name (default: PersistOnlineNotary)"
  echo "    KEYCHAIN_PATH      keychain holding the cert + notary profile"
  echo "                       (default: \$HOME/Library/Keychains/PersistOnlineNotary.keychain-db)"
  echo "    ENTITLEMENTS       optional path to an entitlements plist"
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

# --- macOS signing & notarization (optional) -------------------------------
# Only runs for macos builds when SIGN=1. Requires Apple tooling (codesign,
# xcrun notarytool, xcrun stapler) and therefore a macOS build host.
if [[ "$OS" == "macos" && "${SIGN:-0}" == "1" ]]; then
  TEAM_ID="${TEAM_ID:-BE294M7T72}"
  KEYCHAIN_PROFILE="${KEYCHAIN_PROFILE:-PersistOnlineNotary}"
  KEYCHAIN_PATH="${KEYCHAIN_PATH:-$HOME/Library/Keychains/PersistOnlineNotary.keychain-db}"

  # Resolve the .app bundle to sign.
  APP_BUNDLE="${APP_BUNDLE:-}"
  if [[ -z "$APP_BUNDLE" ]]; then
    APP_BUNDLE="$(find "$OUTDIR" -maxdepth 2 -name '*.app' -type d | head -n1 || true)"
  fi
  if [[ -z "$APP_BUNDLE" || ! -d "$APP_BUNDLE" ]]; then
    echo "SIGN=1 but no .app bundle found under $OUTDIR."
    echo "Set APP_BUNDLE=/path/to/YourApp.app (build.sh publishes binaries, it does not create the bundle)."
    exit 1
  fi

  # Resolve the codesign identity (auto-detect a Developer ID Application cert).
  SIGN_IDENTITY="${SIGN_IDENTITY:-}"
  if [[ -z "$SIGN_IDENTITY" ]]; then
    SIGN_IDENTITY="$(security find-identity -v -p codesigning "$KEYCHAIN_PATH" \
      | grep 'Developer ID Application' | head -n1 | sed -E 's/^ *[0-9]+\) [0-9A-F]+ "(.*)"$/\1/')"
  fi
  if [[ -z "$SIGN_IDENTITY" ]]; then
    echo "No 'Developer ID Application' identity found in $KEYCHAIN_PATH."
    echo "Set SIGN_IDENTITY explicitly, or import the cert into that keychain."
    exit 1
  fi

  echo "Signing: $APP_BUNDLE"
  echo "  identity: $SIGN_IDENTITY"
  echo "  keychain: $KEYCHAIN_PATH"

  security unlock-keychain "$KEYCHAIN_PATH" || true

  CODESIGN_ARGS=(--force --deep --timestamp --options runtime
    --sign "$SIGN_IDENTITY" --keychain "$KEYCHAIN_PATH")
  if [[ -n "${ENTITLEMENTS:-}" ]]; then
    CODESIGN_ARGS+=(--entitlements "$ENTITLEMENTS")
  fi
  codesign "${CODESIGN_ARGS[@]}" "$APP_BUNDLE"

  echo "Verifying signature..."
  codesign --verify --deep --strict --verbose=2 "$APP_BUNDLE"

  ZIP_PATH="${APP_BUNDLE%.app}.zip"
  echo "Zipping for notarization -> $ZIP_PATH"
  ditto -c -k --keepParent "$APP_BUNDLE" "$ZIP_PATH"

  echo "Submitting to Apple notary service (this waits for the result)..."
  xcrun notarytool submit "$ZIP_PATH" \
    --keychain-profile "$KEYCHAIN_PROFILE" \
    --keychain "$KEYCHAIN_PATH" \
    --wait

  echo "Stapling ticket..."
  xcrun stapler staple "$APP_BUNDLE"
  xcrun stapler validate "$APP_BUNDLE"

  echo "Signed, notarized, and stapled: $APP_BUNDLE"
fi
