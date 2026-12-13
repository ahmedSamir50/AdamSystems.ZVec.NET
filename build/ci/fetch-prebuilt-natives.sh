#!/usr/bin/env bash
#
# Fetch hash-pinned upstream ZVec prebuilt native libraries into the SDK runtimes tree.
#
# Reads build/ci/zvec-prebuilt.json, downloads (or reuses) the pinned upstream
# v0.9.0 archives in _prebuilt_cache/v0.9.0, verifies the ARCHIVE SHA-256 before
# extraction, extracts exactly one zvec_c_api.{dll,so,dylib} per RID into
# src/Core/ZVec.NET/runtimes/{rid}/native/, then validates the binary:
#   * PE   : no imports of zvec.dll / zvec_core.dll / zvec_ailego.dll
#   * ELF  : no DT_NEEDED on libzvec.so / libzvec_core.so / libzvec_ailego.so
#   * Mach-O: no LC_LOAD_DYLIB on libzvec[ _core|_ailego].dylib
#   * android-arm64: every ELF PT_LOAD p_align >= 16384 (Android 15 16 KB pages)
# It also lists NOTICE/LICENSE files present in each archive.
#
# android-x64 is NOT a prebuilt RID: it is source-built by
# build/ci/build-android.sh (x86_64, NDK r26d, API 34) in G6.
#
# Usage:
#   ./build/ci/fetch-prebuilt-natives.sh [--rids all|rid1,rid2]
#                                        [--soft-rids rid1,rid2]
#                                        [--force] [--cache-dir DIR]
#                                        [--runtimes-root DIR] [--manifest FILE]
#
# Environment:
#   RIDS, SOFT_RIDS  Defaults for --rids / --soft-rids.
#   PYTHON           Python 3 executable override.
#
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"

MANIFEST="$SCRIPT_DIR/zvec-prebuilt.json"
CACHE_DIR="$REPO_ROOT/_prebuilt_cache"
RUNTIMES_ROOT="$REPO_ROOT/src/Core/ZVec.NET/runtimes"
RIDS="${RIDS:-all}"
SOFT_RIDS="${SOFT_RIDS:-}"
FORCE=0
TOOL="$SCRIPT_DIR/zvec-prebuilt-tool.py"

usage() {
    cat <<'EOF'
Usage:
  fetch-prebuilt-natives.sh [--rids all|rid1,rid2] [--soft-rids rid1,rid2]
                            [--force] [--cache-dir DIR]
                            [--runtimes-root DIR] [--manifest FILE]

Environment:
  RIDS, SOFT_RIDS  Defaults for --rids / --soft-rids.
  PYTHON           Python 3 executable override.

android-x64 is source-built (build/ci/build-android.sh) and is not fetched here.
EOF
}

while [ $# -gt 0 ]; do
    case "$1" in
        --rids) RIDS="${2:?missing value for --rids}"; shift 2 ;;
        --rids=*) RIDS="${1#*=}"; shift ;;
        --soft-rids) SOFT_RIDS="${2:-}"; shift 2 ;;
        --soft-rids=*) SOFT_RIDS="${1#*=}"; shift ;;
        --cache-dir) CACHE_DIR="${2:?missing value for --cache-dir}"; shift 2 ;;
        --runtimes-root) RUNTIMES_ROOT="${2:?missing value for --runtimes-root}"; shift 2 ;;
        --manifest) MANIFEST="${2:?missing value for --manifest}"; shift 2 ;;
        --force) FORCE=1; shift ;;
        -h|--help) usage; exit 0 ;;
        *)
            echo "ERROR: unknown argument: $1" >&2
            usage >&2
            exit 2
            ;;
    esac
done

find_python() {
    local candidate
    for candidate in "${PYTHON:-}" python3 python; do
        if [ -n "$candidate" ] && command -v "$candidate" >/dev/null 2>&1; then
            if "$candidate" -c 'import sys; sys.exit(0 if sys.version_info >= (3, 8) else 1)' >/dev/null 2>&1; then
                echo "$candidate"
                return 0
            fi
        fi
    done
    return 1
}

if ! PY="$(find_python)"; then
    echo "ERROR: Python 3.8+ not found. Install python3 or set PYTHON." >&2
    exit 2
fi

if [ ! -f "$MANIFEST" ]; then
    echo "ERROR: manifest not found: $MANIFEST" >&2
    exit 2
fi

INFO="$("$PY" "$TOOL" info --manifest "$MANIFEST")" || exit 2
ZVEC_VERSION="$(printf '%s\n' "$INFO" | sed -n '1p')"
RELEASE_BASE_URL="$(printf '%s\n' "$INFO" | sed -n '2p')"
CACHE_VERSION="$(printf '%s\n' "$INFO" | sed -n '3p')"
CACHE_VERSION_DIR="$CACHE_DIR/$CACHE_VERSION"

PLAN="$("$PY" "$TOOL" plan --manifest "$MANIFEST" --rids "$RIDS" --soft-rids "$SOFT_RIDS")" || exit 2
if [ -z "$PLAN" ]; then
    echo "ERROR: manifest plan returned no RIDs" >&2
    exit 2
fi

mkdir -p "$CACHE_VERSION_DIR"

sha256_of() {
    if command -v sha256sum >/dev/null 2>&1; then
        sha256sum "$1" | awk '{print $1}'
    elif command -v shasum >/dev/null 2>&1; then
        shasum -a 256 "$1" | awk '{print $1}'
    else
        "$PY" -c 'import hashlib,sys; print(hashlib.sha256(open(sys.argv[1],"rb").read()).hexdigest())' "$1"
    fi
}

# Optional independent cross-check when platform tooling is present. The Python
# validator is authoritative; this only adds readelf -d / otool -L confirmation.
cross_check_dependencies() {
    local file="$1"
    local format="$2"
    local forbidden_re='libzvec(_core|_ailego)?\.(so|dylib)'
    local output

    if [ "$format" = "elf" ]; then
        if command -v readelf >/dev/null 2>&1; then
            output="$(readelf -d "$file" 2>/dev/null | grep -E '\(NEEDED\)' || true)"
            if printf '%s\n' "$output" | grep -Eq "$forbidden_re"; then
                echo "ERROR: readelf reports a forbidden DT_NEEDED dependency:" >&2
                printf '%s\n' "$output" | grep -E "$forbidden_re" >&2
                return 1
            fi
            echo "    readelf cross-check: PASS"
        else
            echo "    readelf cross-check: SKIPPED (readelf not available on this host; Python validator used)"
        fi
    elif [ "$format" = "macho" ]; then
        if command -v otool >/dev/null 2>&1; then
            output="$(otool -L "$file" 2>/dev/null || true)"
            if printf '%s\n' "$output" | grep -Eq "$forbidden_re"; then
                echo "ERROR: otool reports a forbidden LC_LOAD_DYLIB dependency:" >&2
                printf '%s\n' "$output" | grep -E "$forbidden_re" >&2
                return 1
            fi
            echo "    otool cross-check: PASS"
        else
            echo "    otool cross-check: SKIPPED (otool not available on this host; Python validator used)"
        fi
    fi
    return 0
}

# download_archive <asset> <expected-sha256> <destination>
download_archive() {
    local asset="$1"
    local expected="$2"
    local destination="$3"
    local actual

    if [ -f "$destination" ] && [ "$FORCE" -eq 0 ]; then
        actual="$(sha256_of "$destination")"
        if [ "$actual" = "$expected" ]; then
            echo "    cache hit: $destination"
            return 0
        fi
        echo "WARNING: cached archive hash mismatch (expected $expected, got $actual); re-downloading" >&2
        rm -f "$destination"
    fi

    echo "    downloading $RELEASE_BASE_URL/$asset"
    if command -v curl >/dev/null 2>&1; then
        curl -fsSL --retry 4 --retry-delay 2 --connect-timeout 30 \
            -o "$destination" "$RELEASE_BASE_URL/$asset" || { rm -f "$destination"; return 1; }
    elif command -v wget >/dev/null 2>&1; then
        wget -q -O "$destination" "$RELEASE_BASE_URL/$asset" || { rm -f "$destination"; return 1; }
    else
        "$PY" -c 'import sys,urllib.request; urllib.request.urlretrieve(sys.argv[1], sys.argv[2])' \
            "$RELEASE_BASE_URL/$asset" "$destination" || { rm -f "$destination"; return 1; }
    fi

    actual="$(sha256_of "$destination")"
    if [ "$actual" != "$expected" ]; then
        rm -f "$destination"
        echo "ERROR: ARCHIVE SHA-256 MISMATCH for $asset (expected $expected, got $actual); extraction refused" >&2
        return 1
    fi
    echo "    archive sha256 verified: $expected"
    return 0
}

# stage_rid <rid> <asset> <sha256> <extract-path> <format> <machine>
stage_rid() {
    local rid="$1"
    local asset="$2"
    local sha256="$3"
    local extract_path="$4"
    local format="$5"
    local machine="$6"
    local archive="$CACHE_VERSION_DIR/$asset"
    local native_dir="$RUNTIMES_ROOT/$rid/native"
    local name
    local native_file
    local count
    local size

    # Clean before any download/license/extract step: a SOFT skip must leave no
    # stale/0.7.0 native behind for the Pack upload step to pick up.
    rm -rf "$native_dir"
    mkdir -p "$native_dir"

    download_archive "$asset" "$sha256" "$archive" || return 1

    if [ ! -f "$LICENSE_MARKER_DIR/$asset.done" ]; then
        mkdir -p "$LICENSE_MARKER_DIR"
        "$PY" "$TOOL" licenses --archive "$archive" --extract-to "$CACHE_VERSION_DIR/licenses/$asset" \
            | tee "$LICENSE_MARKER_DIR/$asset.log" || return 1
        if grep -q '^licenses: none' "$LICENSE_MARKER_DIR/$asset.log"; then
            echo "    WARNING: no NOTICE/LICENSE file in $asset (archive may ship include/ + lib/ only)" >&2
        fi
        : > "$LICENSE_MARKER_DIR/$asset.done"
    fi

    "$PY" "$TOOL" extract --archive "$archive" --extract-path "$extract_path" --dest-dir "$native_dir" || return 1

    name="$(basename "$extract_path")"
    native_file="$native_dir/$name"
    if [ ! -f "$native_file" ]; then
        echo "ERROR: expected extracted binary not found: $native_file" >&2
        return 1
    fi

    if [ "$rid" = "android-arm64" ]; then
        "$PY" "$TOOL" validate --rid "$rid" --file "$native_file" \
            --expect-format "$format" --expect-machine "$machine" --min-load-align 16384 || return 1
    else
        "$PY" "$TOOL" validate --rid "$rid" --file "$native_file" \
            --expect-format "$format" --expect-machine "$machine" || return 1
    fi
    cross_check_dependencies "$native_file" "$format" || return 1

    count=0
    staged_name=""
    for candidate in "$native_dir"/*; do
        [ -e "$candidate" ] || continue
        count=$((count + 1))
        staged_name="$(basename "$candidate")"
    done
    if [ "$count" -ne 1 ] || [ "$staged_name" != "$name" ]; then
        echo "ERROR: unexpected staging contents in $native_dir (expected exactly $name)" >&2
        ls -la "$native_dir" >&2 || true
        return 1
    fi

    size="$(wc -c < "$native_file" | tr -d ' ')"
    echo "    staged $name ($size bytes)"
    STAGED_ROWS="${STAGED_ROWS}${rid}|${size}|staged
"
    return 0
}

STAGED_ROWS=""
FAILURES=""
SKIPPED=""
LICENSE_MARKER_DIR="$CACHE_VERSION_DIR/.licenses"

echo ""
echo "ZVec v$ZVEC_VERSION prebuilt fetch"
echo "  manifest   : $MANIFEST"
echo "  cache      : $CACHE_VERSION_DIR"
echo "  runtimes   : $RUNTIMES_ROOT"
echo ""

PLAN_COUNT=0
while IFS=$'\t' read -r rid asset sha256 extract_path soft format machine; do
    [ -n "${rid:-}" ] || continue
    rid="${rid%$'\r'}"
    asset="${asset%$'\r'}"
    sha256="${sha256%$'\r'}"
    extract_path="${extract_path%$'\r'}"
    soft="${soft%$'\r'}"
    format="${format%$'\r'}"
    machine="${machine%$'\r'}"
    PLAN_COUNT=$((PLAN_COUNT + 1))
    echo "==> $rid ($asset)"
    if stage_rid "$rid" "$asset" "$sha256" "$extract_path" "$format" "$machine"; then
        :
    elif [ "$soft" = "1" ]; then
        echo "    WARNING: $rid is SOFT; skipping after failure" >&2
        SKIPPED="${SKIPPED}${rid}
"
        STAGED_ROWS="${STAGED_ROWS}${rid}|0|skipped (soft)
"
    else
        FAILURES="${FAILURES}${rid}
"
        STAGED_ROWS="${STAGED_ROWS}${rid}|0|FAILED
"
    fi
    echo ""
done <<< "$PLAN"

echo "=== Summary ==="
printf '%s' "$STAGED_ROWS" | while IFS='|' read -r rid size status; do
    [ -n "${rid:-}" ] || continue
    printf '%-24s %12s  %s\n' "$rid" "$size" "$status"
done

STAGED_COUNT="$(printf '%s' "$STAGED_ROWS" | grep -c '|staged$' || true)"
SKIPPED_COUNT="$(printf '%s' "$STAGED_ROWS" | grep -c '|skipped (soft)$' || true)"
FAILED_COUNT="$(printf '%s' "$STAGED_ROWS" | grep -c '|FAILED$' || true)"
echo "Staged: $STAGED_COUNT  Skipped (soft): $SKIPPED_COUNT  Failed: $FAILED_COUNT"

if [ "$RIDS" = "all" ] && [ "$SKIPPED_COUNT" -eq 0 ] && [ "$STAGED_COUNT" -ne 11 ]; then
    echo "ERROR: expected 11 prebuilt RIDs, staged $STAGED_COUNT" >&2
    exit 1
fi
if [ -n "$FAILURES" ]; then
    echo "Non-SOFT failures:" >&2
    printf '%s' "$FAILURES" | sed 's/^/  - /' >&2
    exit 1
fi
if [ -n "$SKIPPED" ]; then
    SKIPPED_LIST="$(printf '%s' "$SKIPPED" | tr '\n' ',' | sed 's/,$//')"
    echo "SOFT RIDs skipped (allowed): $SKIPPED_LIST"
fi
exit 0
