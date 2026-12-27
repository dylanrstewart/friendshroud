#!/usr/bin/env bash
# Download Kiln 0.2.0-dev.33.36 SDK packages into .kiln-feed (gitignored).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
FEED="$ROOT/.kiln-feed"
VERSION="0.2.0-dev.33.36"
BASE="https://frostdev.io/kiln/downloads/${VERSION}/sdk"
mkdir -p "$FEED"
cd "$FEED"
for pkg in Kiln.Sdk Kiln.Api Kiln.Templates Kiln.TestKit; do
  file="${pkg}.${VERSION}.nupkg"
  echo "Downloading $file"
  curl -fsSL -o "$file" "$BASE/$file"
done
echo "Verifying SHA-256 against the published 0.2.0-dev.33.36 hashes"
sha256sum -c <<'EOF'
3eec4e650e95460cf9629b4ee07707fae20db5269383b4965465255961a6b8da  Kiln.Sdk.0.2.0-dev.33.36.nupkg
351da36b599f7eda5dfe1cdc479b82a71e9eb1eea93d4b807b57e4e45973d958  Kiln.Api.0.2.0-dev.33.36.nupkg
60a2b34bd83dce397f592d8c381ade33ea809be956d148273ec55addefda53ad  Kiln.Templates.0.2.0-dev.33.36.nupkg
875f5fd2b63247ad616bb8a97f2e74bba054632770b00fd2eda8e6088f9c5b2b  Kiln.TestKit.0.2.0-dev.33.36.nupkg
EOF
echo "Feed ready: $FEED"
