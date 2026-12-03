#!/bin/bash
# Takes the App Store screenshots that the driver can set up (Weather Grids, Edit Features)
# on one or more simulators, one pair per App Store display type.
# usage: store-screenshots.sh <out-dir> <display-type>=<simulator-udid> [...]
#   e.g. store-screenshots.sh shots APP_IPHONE_67=<udid> APP_IPAD_PRO_3GEN_129=<udid>
# Build the gallery with the driver first (ios/build.sh). For the iPhone Duo outer screen,
# add --display=1 to the simctl screenshot.
HERE=$(cd "$(dirname "$0")" && pwd)
O=${1:?usage: $0 <out-dir> <type>=<udid> ...}; shift; mkdir -p "$O"
for arg in "$@"; do
  T=${arg%%=*}; SIM=${arg#*=}
  xcrun simctl boot "$SIM" 2>/dev/null; xcrun simctl bootstatus "$SIM" -b >/dev/null 2>&1
  xcrun simctl status_bar "$SIM" override --time "9:41" --batteryState charged --batteryLevel 100 --wifiBars 3 --cellularBars 4
  export HOWDOI_SIM_UDID=$SIM
  source "$HERE/../ios/common.sh"
  install_app
  start "shots-$T" || { echo "$T: driver did not start"; continue; }
  send "open Weather Grids" "wait 20"
  xcrun simctl io "$SIM" screenshot "$O/$T-Weather-Grids.png" >/dev/null 2>&1
  send "back" "wait 2" "open Edit Features" "wait 14"
  xcrun simctl io "$SIM" screenshot "$O/$T-Edit-Features.png" >/dev/null 2>&1
  send "back"
  finish 2>/dev/null
  xcrun simctl status_bar "$SIM" clear
  echo "$T: $(ls "$O" | grep -c "^$T-")"
done
