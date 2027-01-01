#!/usr/bin/env bash
# Local replacement for .github/workflows/platform-tests.yml.
# Zips the repo (--head: committed HEAD; --current: working tree), then runs
# `dotnet test` on each ssh target, one after another. An x86_64 glibc Linux host
# is also tested locally, as dotnet rid linux-x64.
# Logs go to <repo>/test-results/<alias>.log. Exit status is non-zero if any target is not PASS.
#
# Usage: run-platform-tests.sh (--head | --current) [-t pull|push] [-o target,target,...]
#                              [-f|--filter test1,test2,...] | -l|--list
#   --head     test the committed HEAD (zip built with git archive; previous behavior)
#   --current  delete and rebuild <repo>/../SafePath.zip from the working tree
#              (uncommitted changes included) and scp it to each target
#   -t  pull = each target scp's the zip from this machine (needs HOST_USERNAME / HOST_IP)
#       push = this machine scp's the zip to each target (default; needs nothing extra)
#   -o  only run these targets; each item is an ssh alias or a dotnet rid
#       (e.g. -o ssh2mac,linux-arm64)
#   -f, --filter  only run these tests, as a comma-separated list of test names
#              (--filter Test1,Test2). A value that already looks like a VSTest expression
#              (contains =, ~, &, | or a space) is passed to `dotnet test --filter`
#              unchanged. Default: run all tests.
#   -l, --list  list the targets with ssh status and exit (no mode needed)
#
# HOST_USERNAME and HOST_IP are only needed for pull; set them in the environment, e.g.
#   HOST_USERNAME=X HOST_IP=Y ./run-platform-tests.sh --head -t pull
#
# Works with macOS's bash 3.2. Needs git, xargs, ssh and scp.

set -uo pipefail

# alias | kind (posix|windows) | platform | arch | dotnet rid
TARGETS=(
  "ssh2win|windows|Windows 11 IoT|x64|win-x64" 
  "ssh2hac|posix|macOS 15|x64|osx-x64"
  "ssh2mac|posix|macOS 26|arm64|osx-arm64"
  "ssh2bsd|posix|FreeBSD 15|x64|freebsd-x64"
  "ssh2bsd64|posix|FreeBSD 15|arm64|freebsd-arm64"
  "ssh2deb64|posix|Debian 13 (glibc)|arm64|linux-arm64"
  "ssh2musl|posix|Alpine 3.25 (musl)|x64|linux-musl-x64"
  "ssh2musl64|posix|Alpine 3.25 (musl)|arm64|linux-musl-arm64"
  "ssh2wsl|posix|WSL (Ubuntu 24.04)|x64|wsl"
)

TRANSFER=push
ONLY=""
FILTER=""
MODE=""
HOST_USERNAME=${HOST_USERNAME:-}
HOST_IP=${HOST_IP:-}

# getopts can't parse long options or options whose value is a separate argument, so pull
# --head/--current/--list/--filter out of "$@" first.
LIST=0
REST=()
argc=$#
argv=("$@")
i=0
while [ "$i" -lt "$argc" ]; do
  arg=${argv[$i]}
  case "$arg" in
    --head)
      [ -n "$MODE" ] && { echo "pass either --head or --current, not both" >&2; exit 2; }
      MODE=head ;;
    --current)
      [ -n "$MODE" ] && { echo "pass either --head or --current, not both" >&2; exit 2; }
      MODE=current ;;
    --list) LIST=1 ;;
    --filter)
      i=$((i + 1))
      [ "$i" -lt "$argc" ] || { echo "--filter needs a value, e.g. --filter TestA,TestB" >&2; exit 2; }
      FILTER=${argv[$i]} ;;
    --filter=*) FILTER=${arg#--filter=} ;;
    *) REST+=("$arg") ;;
  esac
  i=$((i + 1))
done
set -- ${REST[@]+"${REST[@]}"}

while getopts "t:o:f:lh" opt; do
  case "$opt" in
    t) TRANSFER=$OPTARG ;;
    o) ONLY=$OPTARG ;;
    f) FILTER=$OPTARG ;;
    l) LIST=1 ;;
    *) sed -n '2,26p' "$0"; exit 2 ;;
  esac
done

# Prints one ssh alias's status. BatchMode stops ssh from ever prompting.
probe_status() {
  local err rc
  err=$(ssh -n -o BatchMode=yes -o ConnectTimeout=5 -o ConnectionAttempts=1 \
        -o ServerAliveInterval=5 -o ServerAliveCountMax=2 "$1" "exit 0" 2>&1 >/dev/null)
  rc=$?
  # ssh itself exits 255 on failure; any other code came from the remote shell.
  if [ "$rc" -ne 255 ]; then
    echo "Online [Keyless Access Available]"
    return
  fi
  case "$err" in
    *"Host key verification failed"*|*"REMOTE HOST IDENTIFICATION HAS CHANGED"*)
      echo "Online [SSH Key Rejected]" ;;
    # The server still offers a password-style login.
    *"Permission denied ("*password*|*"Permission denied ("*keyboard-interactive*)
      echo "Online [No Keyless Access]" ;;
    *"Permission denied ("*|*"Too many authentication failures"*)
      echo "Online [SSH Key Rejected]" ;;
    *)
      echo "Offline" ;;
  esac
}

# Prints this machine's platform name, but only if it is linux-x64 with glibc.
host_glibc_platform() {
  [ "$(uname -s)" = Linux ] && [ "$(uname -m)" = x86_64 ] || return 1
  # GNU_LIBC_VERSION only exists on glibc; musl's getconf rejects it.
  getconf GNU_LIBC_VERSION >/dev/null 2>&1 || return 1
  (
    NAME="" VERSION_ID=""
    if [ -r /etc/os-release ]; then . /etc/os-release; fi
    NAME=${NAME:-Linux}
    echo "${NAME% GNU/Linux}${VERSION_ID:+ $VERSION_ID} (glibc)"
  )
}

# Quote a value for the remote POSIX shell (ssh hands the whole line to it).
shq() {
  local escaped
  escaped=$(printf '%s' "$1" | sed "s/'/'\\\\''/g")
  printf "'%s'" "$escaped"
}

# Quote a value for the remote Windows command line (powershell -File ... -Filter "x").
winq() {
  printf '"%s"' "$(printf '%s' "$1" | sed 's/"/\\"/g')"
}

host_platform=$(host_glibc_platform) || host_platform=""

# Listing needs no mode, so handle it before requiring --head or --current.
if [ "$LIST" -eq 1 ]; then
  probes=$(mktemp -d) || exit 1
  trap 'rm -rf "$probes"' EXIT
  # Probe all targets at once, so offline boxes don't add up their timeouts.
  for t in "${TARGETS[@]}"; do
    alias=${t%%|*}
    probe_status "$alias" > "$probes/$alias" &
  done
  wait
  # Widen the platform column if this host's name is longer than the others.
  width=18
  [ "${#host_platform}" -le "$width" ] || width=${#host_platform}
  fmt="%-11s | %-20s | %-${width}s | %-5s | %-16s | %s\n"
  printf "$fmt" "alias" "kind (posix|windows)" "platform" "arch" "dotnet rid" "status"
  printf "$fmt" "-----------" "--------------------" "$(printf "%${width}s" "" | tr ' ' -)" "-----" "----------------" "---------------------------------"
  for t in "${TARGETS[@]}"; do
    IFS='|' read -r alias kind platform arch rid <<< "$t"
    printf "$fmt" "$alias" "$kind" "$platform" "$arch" "$rid" "$(cat "$probes/$alias")"
  done
  if [ -n "$host_platform" ]; then
    printf "$fmt" "N/A" "posix" "$host_platform" "x64" "linux-x64" "Online [This Host]"
  fi
  exit 0
fi

if [ -z "$MODE" ]; then
  echo "run-platform-tests.sh requires exactly one of --head or --current." >&2
  sed -n '2,26p' "$0"
  exit 2
fi

case "$TRANSFER" in pull|push) ;; *) echo "transfer must be pull or push" >&2; exit 2 ;; esac
if [ -n "$ONLY" ]; then
  IFS=',' read -r -a wanted <<< "$ONLY"
  for w in ${wanted[@]+"${wanted[@]}"}; do
    found=0
    for t in "${TARGETS[@]}"; do
      IFS='|' read -r alias kind platform arch rid <<< "$t"
      if [ "$w" = "$alias" ] || [ "$w" = "$rid" ]; then found=1; fi
    done
    if [ "$w" = linux-x64 ] && [ -n "$host_platform" ]; then found=1; fi
    [ "$found" -eq 1 ] || { echo "unknown alias or rid: '$w' (see -l)" >&2; exit 2; }
  done
fi
if [ "$TRANSFER" = pull ] && { [ -z "$HOST_USERNAME" ] || [ -z "$HOST_IP" ]; }; then
  echo "pull mode needs HOST_USERNAME and HOST_IP in the environment (or use -t push)." >&2
  exit 2
fi

SCRIPT_DIR=$(cd "$(dirname "$0")" && pwd)
ROOT_PATH=$(git -C "$SCRIPT_DIR" rev-parse --show-toplevel) || exit 1
RESULTS="$ROOT_PATH/test-results"
TMP=$(mktemp -d)
LOCAL_WORK=""
trap 'rm -rf "$TMP" ${LOCAL_WORK:+"$LOCAL_WORK"}' EXIT
mkdir -p "$RESULTS"

if [ "$MODE" = head ]; then
  # The committed tree under a top-level SafePath/ folder, with no bin, obj or docs
  # dirs at any depth. (`git archive` ignores exclude pathspecs, so ls-files picks
  # the files and archive packs exactly those.)
  ZIP_PATH="$TMP/SafePath.zip"
  (
    cd "$ROOT_PATH" || exit 1
    git ls-files -z -- . ':(exclude,glob)**/bin/**' ':(exclude,glob)**/obj/**' ':(exclude,glob)**/docs/**' \
      | GIT_LITERAL_PATHSPECS=1 xargs -0 git archive --format=zip --prefix=SafePath/ -o "$ZIP_PATH" HEAD --
  ) || { echo "failed to build the zip" >&2; exit 1; }
  echo "Zipped HEAD ($(git -C "$ROOT_PATH" rev-parse --short HEAD)) -> $ZIP_PATH"
  if [ -n "$(git -C "$ROOT_PATH" status --porcelain --untracked-files=no)" ]; then
    echo "NOTE: uncommitted changes are NOT included; only HEAD is tested."
  fi
else
  # --current: delete and rebuild <repo>/../SafePath.zip on the host from the
  # working tree, uncommitted changes included. A throwaway index snapshots the
  # tree (staged + unstaged + untracked, respecting .gitignore) so `git archive`
  # can pack it with the same SafePath/ prefix and the same bin/obj/docs
  # exclusions as the HEAD zip. ZIP_PATH then points at it, so the existing
  # per-target scp/ssh logic ships it unchanged via the keyless ssh aliases.
  CURRENT_ZIP="$(dirname "$ROOT_PATH")/SafePath.zip"
  if [ -f "$CURRENT_ZIP" ]; then
    echo "Removing existing $CURRENT_ZIP"
    rm -f "$CURRENT_ZIP" || { echo "failed to remove $CURRENT_ZIP" >&2; exit 1; }
  fi
  TREE=$(
    cd "$ROOT_PATH" || exit 1
    export GIT_INDEX_FILE="$TMP/index"
    git read-tree HEAD &&
    git add -A -- . ':(exclude,glob)**/bin/**' ':(exclude,glob)**/obj/**' ':(exclude,glob)**/docs/**' &&
    git write-tree
  ) || { echo "failed to snapshot the working tree" >&2; exit 1; }
  ( cd "$ROOT_PATH" && git archive --format=zip --prefix=SafePath/ -o "$CURRENT_ZIP" "$TREE" -- ) \
    || { echo "failed to build $CURRENT_ZIP" >&2; exit 1; }
  echo "Recreated $CURRENT_ZIP from the working tree ($(git -C "$ROOT_PATH" rev-parse --short HEAD) + uncommitted changes)"
  ZIP_PATH="$CURRENT_ZIP"
fi

[ -n "$FILTER" ] && echo "Test filter: $FILTER"

SSH_OPTS=(
  -o BatchMode=yes
  -o ConnectTimeout=15
  -o ServerAliveInterval=30
  -o ServerAliveCountMax=10
  -o ControlMaster=no
  -o ControlPath=none
)

SUMMARY=()
failed=0

run_target() {
  local alias=$1 kind=$2 platform=$3 arch=$4 rid=$5
  local name=$alias
  [ "$kind" != local ] || name=local   # "N/A" is not a usable file name
  local log="$RESULTS/$name.log" script remote_script remote_cmd

  if [ "$kind" = windows ]; then
    script="$SCRIPT_DIR/remote-test.ps1"; remote_script=remote-test.ps1
    remote_cmd="powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $remote_script -Transfer $TRANSFER -HostUser ${HOST_USERNAME:-none} -HostIp ${HOST_IP:-none} -ZipPath $ZIP_PATH -ExpectArch $arch"
    [ -n "$FILTER" ] && remote_cmd="$remote_cmd -Filter $(winq "$FILTER")"
  elif [ "$kind" = posix ]; then
    script="$SCRIPT_DIR/remote-test.sh"; remote_script=remote-test.sh
    remote_cmd="sh $remote_script $TRANSFER ${HOST_USERNAME:-none} ${HOST_IP:-none} $ZIP_PATH $arch"
    [ -n "$FILTER" ] && remote_cmd="$remote_cmd $(shq "$FILTER")"
  fi

  echo
  echo "=== $name  $platform $arch${FILTER:+  (filter: $FILTER)}"
  (
    echo "== $name | $platform $arch | $(git -C "$ROOT_PATH" rev-parse HEAD)${FILTER:+ | filter: $FILTER}"
    if [ "$kind" = local ]; then
      # No ssh: run the same test script here, on a copy of the zip.
      cp "$ZIP_PATH" "$LOCAL_WORK/pushed.zip" || exit 20
      SAFEPATH_REPOS_DIR="$LOCAL_WORK/repos" SAFEPATH_PUSHED_ZIP="$LOCAL_WORK/pushed.zip" \
        sh "$SCRIPT_DIR/remote-test.sh" push none none none "$arch" "$FILTER" </dev/null
      exit
    fi
    scp "${SSH_OPTS[@]}" "$script" "$alias:$remote_script" </dev/null || exit 255
    if [ "$TRANSFER" = push ]; then
      scp "${SSH_OPTS[@]}" "$ZIP_PATH" "$alias:SafePath.zip" </dev/null || exit 20
    fi
    ssh -n "${SSH_OPTS[@]}" "$alias" "$remote_cmd"
  ) 2>&1 | tee "$log"
  local rc=${PIPESTATUS[0]} result tests

  case "$rc" in
    0)              result=PASS ;;
    255)            result=UNREACHABLE ;;
    10|11|12|13|14|20) result=SETUP-ERROR ;;
    *)              result=FAIL ;;
  esac
  tests=$(tr -d '\r' < "$log" | grep -E '^(Passed|Failed)!' | tail -n 1 | sed -E 's/ - [^ ]*\.dll.*$//; s/ +/ /g')
  [ -n "$tests" ] || tests="-"

  SUMMARY+=("$alias|$platform|$arch|$result|$rid")
  printf '%s\t%s\t%s\t%s\t%s\n' "$platform" "$arch" "$alias" "$result" "$rid" > "$RESULTS/$name.status"
  [ "$result" = PASS ] || failed=1
}

ran=0
for t in "${TARGETS[@]}"; do
  IFS='|' read -r alias kind platform arch rid <<< "$t"
  if [ -n "$ONLY" ]; then
    case ",$ONLY," in *",$alias,"*|*",$rid,"*) ;; *) continue ;; esac
  fi
  run_target "$alias" "$kind" "$platform" "$arch" "$rid"
  ran=$((ran + 1))
done

if [ -n "$host_platform" ]; then
  case ",${ONLY:-linux-x64}," in
    *",linux-x64,"*)
      # Under $HOME rather than /tmp, to match where the remote targets build.
      LOCAL_WORK=$(mktemp -d "$HOME/safepath-local.XXXXXX") || exit 1
      run_target "N/A" local "$host_platform" x64 "linux-x64"
      ran=$((ran + 1)) ;;
  esac
fi

if [ "$ran" -eq 0 ]; then
  echo "No targets matched '$ONLY' (see -l)." >&2
  exit 2
fi

echo
echo "=== Summary (logs in $RESULTS)"
w_alias=5; w_plat=8; w_arch=4; w_res=6
for row in "${SUMMARY[@]}"; do
  IFS='|' read -r s_alias s_plat s_arch s_res s_tests <<< "$row"
  [ "${#s_alias}" -le "$w_alias" ] || w_alias=${#s_alias}
  [ "${#s_plat}"  -le "$w_plat"  ] || w_plat=${#s_plat}
  [ "${#s_arch}"  -le "$w_arch"  ] || w_arch=${#s_arch}
  [ "${#s_res}"   -le "$w_res"   ] || w_res=${#s_res}
done
sum_fmt="%-${w_alias}s | %-${w_plat}s | %-${w_arch}s | %-${w_res}s | %s\n"
printf "$sum_fmt" "alias" "platform" "arch" "result" "dotnet rid"
printf "$sum_fmt" \
  "$(printf '%*s' "$w_alias" '' | tr ' ' -)" \
  "$(printf '%*s' "$w_plat"  '' | tr ' ' -)" \
  "$(printf '%*s' "$w_arch"  '' | tr ' ' -)" \
  "$(printf '%*s' "$w_res"   '' | tr ' ' -)" \
  "----------"
for row in "${SUMMARY[@]}"; do
  IFS='|' read -r s_alias s_plat s_arch s_res s_rid <<< "$row"
  printf "$sum_fmt" "$s_alias" "$s_plat" "$s_arch" "$s_res" "$s_rid"
done
[ -n "$FILTER" ] && printf 'filter: %s\n' "$FILTER"

exit "$failed"
