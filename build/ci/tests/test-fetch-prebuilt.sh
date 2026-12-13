#!/usr/bin/env bash
# G2 script smoke tests (Bash / Git Bash / Linux / macOS).
# Run from repo root:
#   bash build/ci/tests/test-fetch-prebuilt.sh
# Set PYTHON=python on Windows if python3 resolves to a broken WindowsApps alias.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$SCRIPT_DIR/../../.." && pwd)"
FETCH="$REPO/build/ci/fetch-prebuilt-natives.sh"
MANIFEST="$REPO/build/ci/zvec-prebuilt.json"
RUNTIMES="$REPO/src/Core/ZVec.NET/runtimes"

PYTHON="${PYTHON:-python}"
export PYTHON

fail() {
    echo "ASSERT FAILED: $*" >&2
    exit 1
}

run_fetch() {
    local out rc
    set +e
    out="$("$FETCH" "$@" 2>&1)"
    rc=$?
    set -e
    printf '%s\n' "$out"
    return $rc
}

echo "== cache hit / subset =="
out="$(run_fetch --rids win-x64)" || fail "cache-hit exited $?: $out"
printf '%s\n' "$out" | grep -q 'RESULT: PASS' || fail "cache-hit did not report PASS: $out"
[ -f "$RUNTIMES/win-x64/native/zvec_c_api.dll" ] || fail "win-x64 native missing"
printf '%s\n' "$out" | grep -q 'Staged: 1' || fail "cache-hit did not stage exactly one RID: $out"

temp="$(mktemp -d)"
trap 'rm -rf "$temp"' EXIT

echo "== stale runtimes tree is cleaned before extract =="
clean_root="$temp/clean-runtimes"
mkdir -p "$clean_root/win-x64/native"
printf 'stale' > "$clean_root/win-x64/native/stale.txt"
printf 'stale' > "$clean_root/win-x64/native/zvec_c_api.dll"
out="$(run_fetch --rids win-x64 --runtimes-root "$clean_root")" || fail "clean-run exited $?: $out"
[ ! -e "$clean_root/win-x64/native/stale.txt" ] || fail "stale file survived clean-before-extract"
[ "$(wc -c < "$clean_root/win-x64/native/zvec_c_api.dll" | tr -d ' ')" -gt 1000000 ] || fail "native was not replaced"

echo "== unknown RID exits 2 =="
set +e
out="$(run_fetch --rids does-not-exist 2>&1)"
rc=$?
set -e
[ "$rc" -eq 2 ] || fail "unknown-rid exit=$rc (expected 2): $out"

echo "== corrupt archive hash exits 1 =="
mkdir -p "$temp/src"
asset='zvec-sdk-windows-amd64.zip'
printf 'not a zip' > "$temp/src/$asset"
base_url="$("$PYTHON" -c 'import pathlib,sys; print(pathlib.Path(sys.argv[1]).as_uri())' "$temp/src")"
"$PYTHON" - "$MANIFEST" "$temp/manifest.json" "$base_url" <<'PY'
import json, sys
manifest, out, base_url = sys.argv[1], sys.argv[2], sys.argv[3]
data = json.load(open(manifest, encoding="utf-8-sig"))
data["releaseBaseUrl"] = base_url
data["cacheVersion"] = "g2t"
data["archives"]["zvec-sdk-windows-amd64.zip"]["sha256"] = "0" * 64
rid = [r for r in data["rids"] if r["rid"] == "win-x64"]
rid[0]["sha256"] = "0" * 64
data["rids"] = rid
data["prebuiltRidCount"] = 1
json.dump(data, open(out, "w", encoding="utf-8"))
PY
set +e
out="$(run_fetch --manifest "$temp/manifest.json" --cache-dir "$temp/cache" --runtimes-root "$temp/runtimes" --rids win-x64 2>&1)"
rc=$?
set -e
[ "$rc" -eq 1 ] || fail "corrupt exit=$rc (expected 1): $out"
printf '%s\n' "$out" | grep -q 'SHA-256 MISMATCH' || fail "corrupt hash message missing: $out"

echo "== soft RID skips, exits 0, and removes stale native =="
mkdir -p "$temp/runtimes/win-x64/native"
printf 'stale-0.7.0' > "$temp/runtimes/win-x64/native/zvec_c_api.dll"
out="$(run_fetch --manifest "$temp/manifest.json" --cache-dir "$temp/cache" --runtimes-root "$temp/runtimes" --rids win-x64 --soft-rids win-x64 2>&1)" \
    || fail "soft RID exited non-zero: $out"
printf '%s\n' "$out" | grep -q 'skipped (soft)' || fail "soft skip message missing: $out"
printf '%s\n' "$out" | grep -q 'Skipped (soft): 1' || fail "soft summary missing: $out"
[ ! -e "$temp/runtimes/win-x64/native/zvec_c_api.dll" ] || fail "stale native survived a SOFT skip"

echo "G2T_BASH_OK"
