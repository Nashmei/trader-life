#!/usr/bin/env bash
# One-command local Mac build -> TraderLife-unsigned.ipa
# Requirements: macOS + Xcode + Unity 2022.3.45f1 with iOS Build Support.
# Usage:  ./build/build-ios-unsigned.sh
#         UNITY_PATH=/path/to/Unity ./build/build-ios-unsigned.sh
set -euo pipefail
cd "$(dirname "$0")/.."

UNITY_VERSION="2022.3.45f1"
UNITY_PATH="${UNITY_PATH:-/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity}"
if [ ! -x "$UNITY_PATH" ]; then
  echo "ERROR: Unity not found at $UNITY_PATH" >&2
  echo "Install Unity $UNITY_VERSION (with iOS Build Support) via Unity Hub, or set UNITY_PATH." >&2
  exit 1
fi

export TRADERLIFE_BUILD_PATH="$PWD/build/ios-xcode"
rm -rf build/ios-xcode build/derived

echo "==> [1/3] Unity: building iOS Xcode project (unsigned settings)..."
"$UNITY_PATH" -batchmode -quit -nographics \
  -projectPath "$PWD/TraderLife" \
  -buildTarget iOS \
  -executeMethod TraderLife.Editor.TraderLifeSetup.BuildIOSFromCommandLine \
  -logFile "$PWD/build/unity-build.log"

echo "==> [2/3] Xcode: building unsigned .app..."
xcodebuild \
  -project build/ios-xcode/Unity-iPhone.xcodeproj \
  -scheme Unity-iPhone \
  -configuration Release \
  -sdk iphoneos \
  -derivedDataPath build/derived \
  CODE_SIGNING_ALLOWED=NO \
  CODE_SIGNING_REQUIRED=NO \
  CODE_SIGN_IDENTITY="" \
  DEVELOPMENT_TEAM="" \
  build

APP_PATH="$(find build/derived/Build/Products -maxdepth 2 -name '*.app' -type d | head -n 1)"
if [ -z "$APP_PATH" ]; then echo "ERROR: built .app not found" >&2; exit 1; fi

echo "==> [3/3] Packaging TraderLife-unsigned.ipa..."
./build/package-unsigned-ipa.sh "$APP_PATH" TraderLife-unsigned.ipa
echo "DONE: sign TraderLife-unsigned.ipa with your own certificate and install."
