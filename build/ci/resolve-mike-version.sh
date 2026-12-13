#!/usr/bin/env bash
# Resolve the mike version/alias update for .github/workflows/docs.yml.
# Prints GITHUB_OUTPUT-compatible lines:
#   version=<mike version>
#   update_latest=true|false
#
# Inputs (environment):
#   INPUT_VERSION        workflow_dispatch version (empty = infer)
#   INPUT_UPDATE_LATEST  workflow_dispatch boolean ("true"/"false")
#   GITHUB_REF_TYPE      "tag" or "branch" (GitHub Actions built-in)
#   GITHUB_REF_NAME      tag/branch name (GitHub Actions built-in)
#
# Releases: tag v1.0.0-rc1 -> version 1.0.0-rc1 + latest alias.
set -euo pipefail

INPUT_VERSION="${INPUT_VERSION:-}"
INPUT_UPDATE_LATEST="${INPUT_UPDATE_LATEST:-false}"
REF_TYPE="${GITHUB_REF_TYPE:-}"
REF_NAME="${GITHUB_REF_NAME:-}"

if [ -n "$INPUT_VERSION" ]; then
  VERSION="$INPUT_VERSION"
  UPDATE_LATEST="$INPUT_UPDATE_LATEST"
elif [ "$REF_TYPE" = "tag" ] && [[ "$REF_NAME" == v* ]]; then
  VERSION="${REF_NAME#v}"
  UPDATE_LATEST="true"
else
  VERSION="dev"
  UPDATE_LATEST="false"
fi

if [ -z "$VERSION" ]; then
  echo "ERROR: resolved empty mike version" >&2
  exit 2
fi

echo "version=$VERSION"
echo "update_latest=$UPDATE_LATEST"
