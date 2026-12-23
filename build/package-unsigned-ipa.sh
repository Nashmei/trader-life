#!/usr/bin/env bash
# Package an UNSIGNED .app into TraderLife-unsigned.ipa (Payload/<App>.app zip).
# Usage: build/package-unsigned-ipa.sh <path-to-.app> [output.ipa]
# The result has NO signature/identity embedded: sign it with your own
# certificate (Feather / ESign / Scarlet / Sideloadly / Xcode).
set -euo pipefail

APP_PATH="${1:?Usage: package-unsigned-ipa.sh <path-to-.app> [output.ipa]}"
OUTPUT="${2:-TraderLife-unsigned.ipa}"

if [ ! -d "$APP_PATH" ]; then
  echo "ERROR: .app not found at: $APP_PATH" >&2
  exit 1
fi
APP_NAME="$(basename "$APP_PATH")"

# Show the bundle id that will be inside the IPA (must match your profile,
# unless your provisioning profile uses a wildcard App ID).
if [ -f "$APP_PATH/Info.plist" ] && command -v /usr/libexec/PlistBuddy >/dev/null 2>&1; then
  BUNDLE_ID="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$APP_PATH/Info.plist" 2>/dev/null || echo unknown)"
  echo "Bundle ID inside IPA: $BUNDLE_ID"
fi

STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
mkdir -p "$STAGE/Payload"
cp -R "$APP_PATH" "$STAGE/Payload/$APP_NAME"

# Remove any stale signature remnants so the IPA is truly unsigned.
rm -rf "$STAGE/Payload/$APP_NAME/_CodeSignature"
rm -f "$STAGE/Payload/$APP_NAME/embedded.mobileprovision"

case "$OUTPUT" in
  /*) OUTPUT_ABS="$OUTPUT" ;;
  *)  OUTPUT_ABS="$PWD/$OUTPUT" ;;
esac
rm -f "$OUTPUT_ABS"
(cd "$STAGE" && zip -qr "$OUTPUT_ABS" Payload)
OUTPUT="$OUTPUT_ABS"

echo "Created unsigned IPA: $OUTPUT"
ls -lh "$OUTPUT"
