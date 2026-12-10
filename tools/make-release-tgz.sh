#!/bin/bash
# Deep Space 8K Unity Starter Kit — for maintainers.
# Makes the release file of the Unity package, for "Package Manager › + › Add package from tarball…":
#   Builds/com.yenchunlin.deepspace8k-starterkit-<version>.tgz
# Unity expects every file of a package tarball inside one top folder called "package/" (package/package.json, …),
# the same layout as `npm pack`. The file is made with `git archive` from a COMMIT (default HEAD), so only committed
# files are in it (no Library files, no local leftovers). The version comes from that commit's package.json.
#
# Usage (Git Bash on Windows, or a terminal on macOS / Linux), from anywhere inside the repository:
#   bash tools/make-release-tgz.sh            # from HEAD
#   bash tools/make-release-tgz.sh v1.0.0     # from a tag or commit
# Then upload the .tgz to the GitHub release of that version (by hand; this script never uploads anything).
set -euo pipefail

COMMIT="${1:-HEAD}"
PACKAGE_DIR="Packages/com.yenchunlin.deepspace8k-starterkit"
cd "$(git rev-parse --show-toplevel)"

# "version": "1.0.0" from package.json of that commit
VERSION=$(git show "$COMMIT:$PACKAGE_DIR/package.json" | sed -n 's/^ *"version": *"\([^"]*\)".*/\1/p' | head -n 1)
if [ -z "$VERSION" ]; then echo "No version found in $PACKAGE_DIR/package.json at $COMMIT" >&2; exit 1; fi

mkdir -p Builds
OUT="Builds/com.yenchunlin.deepspace8k-starterkit-$VERSION.tgz"
git archive --format=tar.gz --prefix=package/ -o "$OUT" "$COMMIT:$PACKAGE_DIR"

echo "Made $OUT ($(wc -c < "$OUT") bytes) from $COMMIT"
# quick check: the package description must be at package/package.json
tar -tzf "$OUT" | grep -qx "package/package.json" && echo "OK: package/package.json is in place" \
  || { echo "ERROR: package/package.json missing in $OUT" >&2; exit 1; }
