# Runs the SafePath tests on one machine reachable through an ssh alias, then brings the results home.
#
#   usage: run-target.sh <alias> <posix|powershell> <os/arch/libc> <Debug|Release> <source.tar.gz> <results_dir>
#
# Everything goes through the alias in ~/.ssh/config of the user running this script, using ssh and sftp only:
#   1. sftp: upload the source archive and the runner script into ~/safepath-ci on the target
#   2. ssh : run remote/run.sh (or run.ps1), which restores, builds and tests, and writes result.env
#   3. sftp: fetch ~/safepath-ci/out into <results_dir>
# The target never needs credentials for this machine: the connection only ever goes host -> target.
#
# Exit code: 0 only when STATUS=PASS. Results are always written, even if the target was unreachable.
set -uo pipefail

if [ "$#" -ne 6 ]; then
  sed -n '3,4p' "${BASH_SOURCE[0]}" >&2
  exit 64
fi
ALIAS="$1"; KIND="$2"; EXPECT="$3"; CONFIG="$4"; ARCHIVE="$5"; DEST="$6"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# These end up in a remote command line; keep them boring.
for v in "$ALIAS" "$EXPECT" "$CONFIG"; do
  [[ "$v" =~ ^[A-Za-z0-9._/-]+$ ]] || { echo "::error::refusing unsafe argument '$v'"; exit 64; }
done
case "$KIND" in posix|powershell) ;; *) echo "::error::shell kind must be posix or powershell"; exit 64 ;; esac
[ -f "$ARCHIVE" ] || { echo "::error::archive $ARCHIVE not found"; exit 64; }

SSH_OPTS=(-o BatchMode=yes -o ConnectTimeout=20 -o ServerAliveInterval=15 -o ServerAliveCountMax=4)
rm -rf "$DEST"; mkdir -p "$DEST"
BATCH="$(mktemp)"; trap 'rm -f "$BATCH"' EXIT

synthesize() {   # synthesize <REASON>: a result.env for when the target never produced one
  local rc="$1" reason="$2"
  {
    echo "STATUS=ERROR"; echo "REASON=$reason"
    echo "TOTAL=0"; echo "EXECUTED=0"; echo "PASSED=0"; echo "FAILED=0"; echo "SKIPPED=0"
    echo "TEST_EXIT_CODE=$rc"; echo "CONFIG=$CONFIG"; echo "OS="; echo "ARCH="; echo "LIBC="
    echo "OS_VERSION="; echo "LIBC_VERSION="; echo "DOTNET="; echo "DURATION_SEC=0"
  } > "$DEST/result.env"
}

conclude() {
  { echo "ALIAS=$ALIAS"; echo "EXPECTED_PLATFORM=$EXPECT"; echo "SSH_EXIT_CODE=${SSH_RC:-}"; } >> "$DEST/result.env"
  local status reason
  status="$(sed -n 's/^STATUS=//p' "$DEST/result.env" | head -n 1)"
  reason="$(sed -n 's/^REASON=//p' "$DEST/result.env" | head -n 1)"
  if [ -s "$DEST/failed-tests.txt" ]; then
    echo "Failed tests on $ALIAS:"; sed 's/^/  - /' "$DEST/failed-tests.txt"
  fi
  case "$status" in
    PASS) echo "::notice title=$ALIAS::PASS: $reason"; exit 0 ;;
    FAIL) echo "::error title=$ALIAS::FAIL: $reason"; exit 1 ;;
    *)    echo "::error title=$ALIAS::ERROR: $reason"; exit 1 ;;
  esac
}

# A typo or a runner service running as the wrong user shows up as "ssh2foo resolves to ssh2foo".
resolved="$(ssh -G "$ALIAS" 2>/dev/null | sed -n 's/^hostname //p' | head -n 1)"
if [ "$resolved" = "$ALIAS" ]; then
  echo "::warning title=$ALIAS::ssh resolves '$ALIAS' to itself; it is probably not defined in ~/.ssh/config of $(id -un) (the user the runner service runs as)"
fi

echo "::group::[$ALIAS] upload"
cat > "$BATCH" <<BATCH_EOF
-mkdir safepath-ci
put "$ARCHIVE" safepath-ci/safepath.tar.gz
put "$HERE/remote/run.sh" safepath-ci/run.sh
put "$HERE/remote/run.ps1" safepath-ci/run.ps1
BATCH_EOF
sftp "${SSH_OPTS[@]}" -b "$BATCH" "$ALIAS" < /dev/null
UP_RC=$?
echo "::endgroup::"
if [ "$UP_RC" -ne 0 ]; then
  synthesize "$UP_RC" "could not upload to $ALIAS (sftp exit $UP_RC): host down, alias wrong, or key not accepted"
  conclude
fi

echo "::group::[$ALIAS] run ($KIND, $CONFIG)"
if [ "$KIND" = powershell ]; then
  REMOTE_CMD="powershell -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File safepath-ci/run.ps1 -Configuration $CONFIG -Expect $EXPECT"
else
  REMOTE_CMD="sh safepath-ci/run.sh $CONFIG $EXPECT"
fi
ssh "${SSH_OPTS[@]}" "$ALIAS" "$REMOTE_CMD" < /dev/null 2>&1 | tee "$DEST/ssh-session.log"
SSH_RC="${PIPESTATUS[0]}"
echo "::endgroup::"

echo "::group::[$ALIAS] fetch results"
cat > "$BATCH" <<BATCH_EOF
get -r safepath-ci/out .
BATCH_EOF
( cd "$DEST" && sftp "${SSH_OPTS[@]}" -b "$BATCH" "$ALIAS" < /dev/null )
echo "::endgroup::"
if [ -d "$DEST/out" ]; then
  cp -R "$DEST/out/." "$DEST/" && rm -rf "$DEST/out"
fi

if [ ! -s "$DEST/result.env" ]; then
  if [ "$SSH_RC" -eq 255 ]; then
    synthesize "$SSH_RC" "ssh to $ALIAS failed or dropped (exit 255)"
  else
    synthesize "$SSH_RC" "no result.env came back from $ALIAS (remote command exited $SSH_RC); see ssh-session.log"
  fi
fi
conclude