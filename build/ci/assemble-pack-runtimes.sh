#!/usr/bin/env bash
# Assemble the 12-RID runtimes/ tree for Pack from downloaded CI artifacts.
#
# 11 hash-pinned prebuilts (build/ci/zvec-prebuilt.json) + source-built android-x64.
# Missing HARD RIDs fail; RIDs listed in --soft-rids (prebuilts only) are skipped.
# android-x64 can never be soft. Stale tracked runtimes/*/native content is
# removed first so an old 0.7.0 win-x64 DLL can never leak into the package.
#
# Used by .github/workflows/pack.yml; tested by build/ci/tests/test_pack_assembly.py.
#
# Usage:
#   assemble-pack-runtimes.sh [--artifacts DIR] [--runtimes-root DIR] [--soft-rids r1,r2]
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ARTIFACTS="$ROOT/_native_artifacts"
RUNTIMES_ROOT="$ROOT/src/Core/ZVec.NET/runtimes"
SOFT_RIDS="${SOFT_RIDS:-}"

PREBUILT_RIDS=(
  win-x64 win-arm64
  linux-x64 linux-arm64
  linux-musl-x64 linux-musl-arm64
  osx-x64 osx-arm64
  android-arm64
  ios-arm64 iossimulator-arm64
)
SOURCE_RIDS=(android-x64)
ALL_RIDS=("${PREBUILT_RIDS[@]}" "${SOURCE_RIDS[@]}")
MIN_BYTES=1000000

usage() {
  echo "Usage: assemble-pack-runtimes.sh [--artifacts DIR] [--runtimes-root DIR] [--soft-rids r1,r2]" >&2
}

while [ $# -gt 0 ]; do
  case "$1" in
    --artifacts) ARTIFACTS="${2:?missing value for --artifacts}"; shift 2 ;;
    --artifacts=*) ARTIFACTS="${1#*=}"; shift ;;
    --runtimes-root) RUNTIMES_ROOT="${2:?missing value for --runtimes-root}"; shift 2 ;;
    --runtimes-root=*) RUNTIMES_ROOT="${1#*=}"; shift ;;
    --soft-rids) SOFT_RIDS="${2:-}"; shift 2 ;;
    --soft-rids=*) SOFT_RIDS="${1#*=}"; shift ;;
    -h|--help) usage; exit 0 ;;
    *) echo "ERROR: unknown argument: $1" >&2; usage; exit 2 ;;
  esac
done

contains() {
  local needle="$1"; shift
  local item
  for item in "$@"; do
    [ "$item" = "$needle" ] && return 0
  done
  return 1
}

lib_name_for() {
  case "$1" in
    win-*) echo "zvec_c_api.dll" ;;
    linux-*|android-*) echo "libzvec_c_api.so" ;;
    osx-*|ios-*|iossimulator-*) echo "libzvec_c_api.dylib" ;;
    *) return 1 ;;
  esac
}

SOFT=()
if [ -n "${SOFT_RIDS//[[:space:]]/}" ]; then
  IFS=',' read -r -a raw_soft <<< "$SOFT_RIDS"
  for rid in "${raw_soft[@]}"; do
    rid="${rid//[[:space:]]/}"
    [ -n "$rid" ] || continue
    if [ "$rid" = "android-x64" ]; then
      echo "ERROR: android-x64 cannot be a soft RID (it is HARD and source-built)" >&2
      exit 2
    fi
    if ! contains "$rid" "${PREBUILT_RIDS[@]}"; then
      echo "ERROR: unknown soft RID: $rid" >&2
      exit 2
    fi
    SOFT+=("$rid")
  done
fi

if [ ! -d "$ARTIFACTS" ]; then
  echo "ERROR: artifacts directory not found: $ARTIFACTS" >&2
  exit 1
fi

# Reject unexpected artifacts (for example a stale maccatalyst-arm64 upload).
shopt -s nullglob
for dir in "$ARTIFACTS"/zvec-native-*; do
  [ -d "$dir" ] || continue
  rid="${dir##*/zvec-native-}"
  if ! contains "$rid" "${ALL_RIDS[@]}"; then
    echo "ERROR: unexpected native artifact 'zvec-native-$rid' (not one of the 12 shipped RIDs)" >&2
    exit 1
  fi
done

# Clean every RID native dir before extraction (tracked win-x64 is 0.7.0).
mkdir -p "$RUNTIMES_ROOT"
for native in "$RUNTIMES_ROOT"/*/native; do
  [ -d "$native" ] || continue
  rm -rf "$native"
done

ASSEMBLED=()
SOFT_SKIPPED=()
MISSING=()

for rid in "${ALL_RIDS[@]}"; do
  src="$ARTIFACTS/zvec-native-$rid"
  lib="$(lib_name_for "$rid")"
  if [ -d "$src" ]; then
    files=("$src"/*)
    if [ ${#files[@]} -eq 0 ]; then
      if contains "$rid" "${SOFT[@]}"; then
        echo "SOFT_SKIP=$rid (empty artifact)"
        SOFT_SKIPPED+=("$rid")
        continue
      fi
      echo "ERROR: native artifact for HARD RID $rid is empty: $src" >&2
      MISSING+=("$rid")
      continue
    fi
    if [ ${#files[@]} -ne 1 ] || [ "$(basename "${files[0]}")" != "$lib" ]; then
      echo "ERROR: zvec-native-$rid must contain exactly $lib, found: $(basename "${files[@]}")" >&2
      MISSING+=("$rid")
      continue
    fi
    dest="$RUNTIMES_ROOT/$rid/native"
    mkdir -p "$dest"
    cp -f "$src/$lib" "$dest/$lib"
    size="$(wc -c < "$dest/$lib" | tr -d ' ')"
    if [ "$size" -lt "$MIN_BYTES" ]; then
      echo "ERROR: $rid native is only $size bytes (expected a real shared library)" >&2
      MISSING+=("$rid")
      continue
    fi
    echo "Assembled $rid: $lib ($size bytes)"
    ASSEMBLED+=("$rid")
  elif contains "$rid" "${SOFT[@]}"; then
    echo "SOFT_SKIP=$rid (artifact not produced)"
    SOFT_SKIPPED+=("$rid")
  else
    echo "ERROR: Missing HARD RID native artifact: zvec-native-$rid ($src)" >&2
    MISSING+=("$rid")
  fi
done

EXPECTED=$(( ${#ALL_RIDS[@]} - ${#SOFT[@]} ))
if [ ${#MISSING[@]} -gt 0 ]; then
  echo "ERROR: HARD RID assertions failed (missing: ${MISSING[*]})" >&2
  exit 1
fi
if [ ${#ASSEMBLED[@]} -ne "$EXPECTED" ]; then
  echo "ERROR: assembled ${#ASSEMBLED[@]} RIDs, expected $EXPECTED (12 - soft ${#SOFT[@]})" >&2
  exit 1
fi
if [ ${#ASSEMBLED[@]} -lt 11 ]; then
  echo "ERROR: Pack must ship at least the 11 prebuilt RIDs; assembled ${#ASSEMBLED[@]}" >&2
  exit 1
fi

echo "=== Assembled runtimes ==="
find "$RUNTIMES_ROOT" -path '*/native/*' -type f | sort
echo "ASSEMBLED=${#ASSEMBLED[@]}"
echo "ASSEMBLED_RIDS=$(IFS=,; echo "${ASSEMBLED[*]}")"
if [ ${#SOFT_SKIPPED[@]} -gt 0 ]; then
  echo "SOFT_SKIPPED=$(IFS=,; echo "${SOFT_SKIPPED[*]}")"
fi
echo "ASSEMBLE_PACK_OK total=${#ALL_RIDS[@]} hard=$EXPECTED soft=${#SOFT[@]} android_x64=$(contains android-x64 "${ASSEMBLED[@]}" && echo present || echo absent)"
