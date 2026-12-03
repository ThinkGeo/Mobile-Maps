# INTERNAL TEST TOOL - NOT PART OF THE SAMPLES. See tools/howdoi-driver/README.md.
#
# Helpers shared by the iOS test scripts. Source it; do not run it.
#
# Environment:
#   HOWDOI_TARGET       sim (default) or device
#   HOWDOI_SIM_UDID     simulator to use; default: the first booted one
#   HOWDOI_DEVICE_UDID  device to use (required when HOWDOI_TARGET=device)
#   HOWDOI_OUT          where results go; default: tools/howdoi-driver/out
#   HOWDOI_CONFIGURATION  the build to install: Release (default) or Debug

set -u
HOWDOI_TARGET=${HOWDOI_TARGET:-sim}
BUNDLE=com.thinkgeo.ioshowdoi
TOOL_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
REPO_DIR=$(cd "$TOOL_DIR/../.." && pwd)
OUT_ROOT=${HOWDOI_OUT:-$TOOL_DIR/out}
mkdir -p "$OUT_ROOT"

if [ "$HOWDOI_TARGET" = device ]; then
  DEV=${HOWDOI_DEVICE_UDID:?set HOWDOI_DEVICE_UDID (see: xcrun devicectl list devices)}
  APP=$REPO_DIR/HowDoISample/bin/${HOWDOI_CONFIGURATION:-Release}/net10.0-ios/ios-arm64/HowDoISample.app
else
  DEV=${HOWDOI_SIM_UDID:-$(xcrun simctl list devices booted | grep -oE '[0-9A-F-]{36}' | head -1)}
  [ -n "$DEV" ] || { echo "no booted simulator; boot one or set HOWDOI_SIM_UDID"; exit 1; }
  APP=$REPO_DIR/HowDoISample/bin/${HOWDOI_CONFIGURATION:-Release}/net10.0-ios/iossimulator-arm64/HowDoISample.app
fi

SEQ=0; OUT=""; CONSOLE_PID=""; CONTAINER=""

install_app() {
  [ -d "$APP" ] || { echo "no app at $APP; run ios/build.sh first"; exit 1; }
  if [ "$HOWDOI_TARGET" = device ]; then
    xcrun devicectl device install app --device "$DEV" "$APP" -q
  else
    xcrun simctl install "$DEV" "$APP"
  fi
}

# Launches the app with the driver on; console output goes to $OUT/console.log.
start() {
  OUT=$OUT_ROOT/$1; rm -rf "$OUT"; mkdir -p "$OUT"; SEQ=0
  if [ "$HOWDOI_TARGET" = device ]; then
    # Reset the command file first: the last run's steps are still in the sandbox, and the
    # driver would replay them before this run's first step.
    xcrun devicectl device process terminate --device "$DEV" --pid "$(app_pid)" >/dev/null 2>&1
    printf '0\n' > "$OUT_ROOT/.cmd"
    xcrun devicectl device copy to --device "$DEV" --source "$OUT_ROOT/.cmd" --destination Library/zz_cmd.txt \
      --domain-type appDataContainer --domain-identifier $BUNDLE -q --timeout 30 >/dev/null 2>&1
    xcrun devicectl device process launch --device "$DEV" --terminate-existing --console \
      -e '{"HOWDOI_DRIVER":"1","THINKGEO_LOG_LEVEL":"Warning","THINKGEO_LOG_CONSOLE":"1"}' \
      $BUNDLE > "$OUT/console.log" 2>&1 &
  else
    xcrun simctl terminate "$DEV" $BUNDLE 2>/dev/null
    CONTAINER=$(xcrun simctl get_app_container "$DEV" $BUNDLE data)
    rm -f "$CONTAINER/Library/zz_log.txt" "$CONTAINER/Library/zz_cmd.txt"
    SIMCTL_CHILD_HOWDOI_DRIVER=1 SIMCTL_CHILD_THINKGEO_LOG_LEVEL=Warning SIMCTL_CHILD_THINKGEO_LOG_CONSOLE=1 \
      xcrun simctl launch --console-pty "$DEV" $BUNDLE > "$OUT/console.log" 2>&1 &
  fi
  CONSOLE_PID=$!
  for _ in $(seq 1 40); do sleep 1; grep -q "driver up" "$OUT/console.log" && return 0; done
  echo "  driver did not come up (see $OUT/console.log)"; return 1
}

alive() {
  if [ "$HOWDOI_TARGET" = device ]; then kill -0 "$CONSOLE_PID" 2>/dev/null
  else xcrun simctl spawn "$DEV" launchctl list 2>/dev/null | grep -q $BUNDLE; fi
}

# send "cmd" "cmd" ... : one step; waits until the driver reports it done.
send() {
  SEQ=$((SEQ+1))
  { echo $SEQ; printf '%s\n' "$@"; } > "$OUT_ROOT/.cmd"
  if [ "$HOWDOI_TARGET" = device ]; then
    xcrun devicectl device copy to --device "$DEV" --source "$OUT_ROOT/.cmd" --destination Library/zz_cmd.txt \
      --domain-type appDataContainer --domain-identifier $BUNDLE -q --timeout 30 >/dev/null 2>&1 || echo "  (copy $SEQ failed)"
  else
    cp "$OUT_ROOT/.cmd" "$CONTAINER/Library/zz_cmd.txt"
  fi
  for _ in $(seq 1 240); do
    sleep 1
    grep -qE "done $SEQ.?$" "$OUT/console.log" 2>/dev/null && return 0
    alive || { echo "  APP GONE at step $SEQ"; return 1; }
  done
  echo "  TIMEOUT waiting for step $SEQ"; return 1
}

shot() {
  if [ "$HOWDOI_TARGET" = device ]; then
    xcrun devicectl device capture screenshot --device "$DEV" --destination "$OUT/$1.png" -q --timeout 30 >/dev/null 2>&1
  else
    perl -e 'alarm 25; exec @ARGV' xcrun simctl io "$DEV" screenshot "$OUT/$1.png" >/dev/null 2>&1
  fi || echo "  (screenshot $1 failed)"
}

# Sends the app to the background for $1 seconds, then brings it back.
background() {
  if [ "$HOWDOI_TARGET" = device ]; then
    xcrun devicectl device process launch --device "$DEV" com.apple.Preferences -q >/dev/null 2>&1
    sleep "$1"; xcrun devicectl device process launch --device "$DEV" $BUNDLE -q >/dev/null 2>&1
  else
    xcrun simctl launch "$DEV" com.apple.Preferences >/dev/null 2>&1
    sleep "$1"; xcrun simctl launch "$DEV" $BUNDLE >/dev/null 2>&1
  fi
  sleep 5
}

app_pid() { xcrun devicectl device info processes --device "$DEV" 2>/dev/null | grep 'HowDoISample.app/HowDoISample' | awk '{print $1}' | head -1; }

finish() {
  if [ "$HOWDOI_TARGET" = device ]; then
    kill "$CONSOLE_PID" 2>/dev/null
    local pid; pid=$(app_pid)
    [ -n "$pid" ] && xcrun devicectl device process terminate --device "$DEV" --pid "$pid" >/dev/null 2>&1
  else
    cp "$CONTAINER/Library/zz_log.txt" "$OUT/zz_log.txt" 2>/dev/null
    xcrun simctl terminate "$DEV" $BUNDLE 2>/dev/null
  fi
  sleep 2
}

# Lines the driver flags as problems (exceptions, crashes) in the current run.
problems() { grep -hE "FIRSTCHANCE|UNHANDLED|UNOBSERVED|CMD FAILED" "$OUT/console.log" | sort | uniq -c; }

# Footprint readings (MB) of the current run, in order.
mems() { grep -o "footprint=[0-9.]*" "$OUT/console.log" | cut -d= -f2 | tr '\n' ' '; echo; }
