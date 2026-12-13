#!/usr/bin/env bash
# Copy one CI native artifact directory into the SDK runtimes tree and fail fast
# when the artifact is empty or the expected library is missing/truncated.
#
# Used by .github/workflows/build-managed.yml (Pack path and standalone PR path)
# and tested by build/ci/tests/test_pack_assembly.py.
#
# Usage:
#   deploy-native-artifact.sh <rid> <artifact-dir> [runtimes-root]
set -euo pipefail

RID="${1:?Usage: deploy-native-artifact.sh <rid> <artifact-dir> [runtimes-root]}"
ARTIFACT_DIR="${2:?Usage: deploy-native-artifact.sh <rid> <artifact-dir> [runtimes-root]}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
RUNTIMES_ROOT="${3:-$ROOT/src/Core/ZVec.NET/runtimes}"

case "$RID" in
  win-*) LIB="zvec_c_api.dll" ;;
  linux-*|android-*) LIB="libzvec_c_api.so" ;;
  osx-*|ios-*|iossimulator-*) LIB="libzvec_c_api.dylib" ;;
  *) echo "ERROR: unsupported RID: $RID" >&2; exit 2 ;;
esac

if [ ! -d "$ARTIFACT_DIR" ]; then
  echo "ERROR: native artifact directory not found: $ARTIFACT_DIR" >&2
  exit 1
fi

shopt -s nullglob
files=("$ARTIFACT_DIR"/*)
if [ ${#files[@]} -eq 0 ]; then
  echo "ERROR: native artifact is empty for $RID: $ARTIFACT_DIR" >&2
  exit 1
fi

DEST="$RUNTIMES_ROOT/$RID/native"
rm -rf "$DEST"
mkdir -p "$DEST"
cp -f "${files[@]}" "$DEST/"

if [ ! -f "$DEST/$LIB" ]; then
  echo "ERROR: $RID artifact did not contain $LIB" >&2
  ls -la "$ARTIFACT_DIR" >&2 || true
  exit 1
fi
SIZE="$(wc -c < "$DEST/$LIB" | tr -d ' ')"
if [ "$SIZE" -lt 1000000 ]; then
  echo "ERROR: $RID native is only $SIZE bytes (expected a real shared library)" >&2
  exit 1
fi

echo "Deployed $RID: $DEST/$LIB ($SIZE bytes)"
