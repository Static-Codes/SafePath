#!/bin/sh
# Runs ON the target machine (macOS, FreeBSD, Linux/glibc, Linux/musl). POSIX sh only,
# so it works with dash, busybox ash (Alpine), FreeBSD sh and macOS /bin/sh.
#
# Usage: remote-test.sh <pull|push> <host_user> <host_ip> <zip_path> <expect_arch> [filter]
#
# filter (optional) is a comma-separated list of test names, e.g. "Test1,Test2"; each
# name becomes a FullyQualifiedName~<name> clause. A value that already looks like a
# VSTest filter expression (contains =, ~, &, | or a space) is passed to
# `dotnet test --filter` unchanged. Empty/omitted runs every test.
#
# Exit codes (the workflow maps these to a result):
#   10  could not get the zip onto this machine
#   11  could not extract it
#   12  dotnet not found
#   13  this machine's architecture is not the one the workflow expects
#   14  the filter produced no test names at all
#   other: the exit status of `dotnet test` (non-zero = build or test failure)

set -u

TRANSFER=$1
HOST_USER=$2
HOST_IP=$3
ZIP_PATH=$4
EXPECT_ARCH=$5
FILTER=${6:-}

# Non-interactive ssh sessions get a minimal PATH (notably on macOS, where dotnet lives in
# /usr/local/share/dotnet or Homebrew). Append the usual install locations.
PATH="$PATH:$HOME/.dotnet:/usr/local/share/dotnet:/usr/local/bin:/opt/homebrew/bin:/usr/share/dotnet:/usr/lib/dotnet"
export PATH
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
# Don't leave build servers running: they keep files open and slow the next run's cleanup.
export DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1

case "$(uname -m)" in
  x86_64|amd64)  arch=x64 ;;
  aarch64|arm64) arch=arm64 ;;
  *)             arch=$(uname -m) ;;
esac
echo "== $(uname -srm)  (arch: $arch)"
if [ "$arch" != "$EXPECT_ARCH" ]; then
  echo "ERROR: workflow expects $EXPECT_ARCH but this machine is $arch (is the matrix entry / alias right?)"
  exit 13
fi

if ! command -v dotnet >/dev/null 2>&1; then
  echo "ERROR: dotnet not found. PATH=$PATH"
  exit 12
fi
# Version, OS and RID (e.g. linux-musl-arm64) in the log make platform mix-ups obvious.
dotnet --info </dev/null | grep -E '^ *(Version|OS Name|OS Version|RID):' | head -n 6

# A local run (linux-x64 on the host) overrides these two, so that the rm -rf
# below can never touch a real checkout in ~/repos.
REPOS="${SAFEPATH_REPOS_DIR:-$HOME/repos}"
PUSHED_ZIP="${SAFEPATH_PUSHED_ZIP:-$HOME/SafePath.zip}"
mkdir -p "$REPOS" || exit 10
cd "$REPOS" || exit 10

# Always start from a fresh copy so files deleted upstream can't linger and affect results.
rm -rf SafePath SafePath.zip

case "$TRANSFER" in
  pull)
    scp -q -o BatchMode=yes -o ConnectTimeout=15 "$HOST_USER@$HOST_IP:$ZIP_PATH" "$REPOS/SafePath.zip" </dev/null || {
      echo "ERROR: scp from the host failed. This machine needs key-based ssh access to the host (or use transfer=push)."
      exit 10
    }
    ;;
  push)
    if [ -f "$PUSHED_ZIP" ]; then
      mv "$PUSHED_ZIP" "$REPOS/SafePath.zip" || exit 10
    else
      echo "ERROR: $PUSHED_ZIP was not pushed to this machine."
      exit 10
    fi
    ;;
  *)
    echo "ERROR: unknown transfer mode '$TRANSFER'"
    exit 10
    ;;
esac

# bsdtar (macOS, FreeBSD) reads zips; GNU tar and busybox tar do not, so prefer unzip.
if command -v unzip >/dev/null 2>&1; then
  unzip -q -o SafePath.zip </dev/null || { echo "ERROR: unzip failed"; exit 11; }
else
  tar -xf SafePath.zip || unzip "SafePath.zip" && rm "SafePath.zip" || { echo "ERROR: tar could not extract SafePath.zip"; exit 11; }
fi
rm -f SafePath.zip
cd SafePath || exit 11

# --- test filter -------------------------------------------------------------
# "Test1, Test2" -> FullyQualifiedName~Test1|FullyQualifiedName~Test2
VSTEST_FILTER=""
if [ -n "$FILTER" ]; then
  case "$FILTER" in
    # Already an expression (Priority=1, FullyQualifiedName~Foo, a & b, a phrase with spaces...)
    *[=]*) VSTEST_FILTER=$FILTER ;;
    *[~]*) VSTEST_FILTER=$FILTER ;;
    *"[&]"*) VSTEST_FILTER=$FILTER ;;
    *[|]*) VSTEST_FILTER=$FILTER ;;
    *"[ ]"*) VSTEST_FILTER=$FILTER ;;
    *)
      old_ifs=$IFS
      set -f                       # the split words must not glob
      IFS=','
      # shellcheck disable=SC2086  # splitting on commas is the whole point
      set -- $FILTER
      IFS=$old_ifs
      set +f
      for name do
        name=${name%%[! ]*}        # trim leading spaces
        name=${name##*[! ]}        # trim trailing spaces
        [ -n "$name" ] || continue
        if [ -n "$VSTEST_FILTER" ]; then
          VSTEST_FILTER="$VSTEST_FILTER|FullyQualifiedName~$name"
        else
          VSTEST_FILTER="FullyQualifiedName~$name"
        fi
      done
      ;;
  esac
  if [ -z "$VSTEST_FILTER" ]; then
    echo "ERROR: filter '$FILTER' contains no test names"
    exit 14
  fi
  echo "== test filter: $VSTEST_FILTER"
fi

# dotnet test may need one extra option; POSIX sh has no arrays, so park it in "$@".
# ("$@" with no parameters expands to zero words, so an empty filter adds nothing.)
set --
[ -n "$VSTEST_FILTER" ] && set -- --filter "$VSTEST_FILTER"

dotnet test SafePath.Tests/SafePath.Tests.csproj \
  --nologo \
  --logger "console;verbosity=normal" \
  -p:UseSharedCompilation=false \
  "$@" \
  </dev/null
rc=$?

dotnet build-server shutdown >/dev/null 2>&1 </dev/null || true
exit "$rc"
