#!/bin/bash
# Records the App Store App Previews (three videos) on a simulator, then joins them.
# usage: record-previews.sh iphone|ipad <simulator-udid> [out-dir]
#
# Build the gallery with the driver first (ios/build.sh). The iPhone videos are 886x1920
# (an iPhone 17 simulator works), the iPad ones 1200x1600 (iPad Pro 13-inch). Not every
# simulator delivers frames to recordVideo: record a 5-second test clip on a new device first.
#
#   1  Terrain and Hillshade: half a turn on raster, half a turn on vector
#   2  Globe (raster, then vector, North America to Europe), Weather Grids, Live Flights
#   3  Edit Features, Shape Operations, Heatmap zooming in and out
set -m
KIND=$1; SIM=$2
[ "$KIND" = iphone ] || [ "$KIND" = ipad ] || { echo "usage: $0 iphone|ipad <udid> [out-dir]"; exit 1; }
[ -n "$SIM" ] || { echo "usage: $0 iphone|ipad <udid> [out-dir]"; exit 1; }
HERE=$(cd "$(dirname "$0")" && pwd)
OUTD=${3:-$HERE/../out/previews-$KIND}; mkdir -p "$OUTD/clips"; OUTD=$(cd "$OUTD" && pwd)
C=$OUTD/clips
if [ "$KIND" = iphone ]; then W=886; H=1920; GLOBE=1.9; else W=1200; H=1600; GLOBE=1.3; fi
# simctl recordVideo cannot write to some external volumes, so clips are recorded in a
# temporary folder and moved.
TMPD=$(mktemp -d); LOG=$TMPD/rec.log
SC=$(xcrun -f simctl)   # the binary itself, so SIGINT reaches a backgrounded recorder

xcrun simctl boot "$SIM" 2>/dev/null; xcrun simctl bootstatus "$SIM" -b >/dev/null 2>&1
xcrun simctl status_bar "$SIM" override --time "9:41" --batteryState charged --batteryLevel 100 --wifiBars 3 --cellularBars 4
export HOWDOI_SIM_UDID=$SIM
source "$HERE/../ios/common.sh"
install_app
start "previews-$KIND" || exit 1

# The recorder starts on the first frame that changes, so a still map starts it with the
# first camera move. stop checks that the clip started, stopped and was written.
# Never take a simctl screenshot while a recording runs: it blocks.
rec() { CUR=$1; "$SC" io "$SIM" recordVideo --codec=h264 --force "$TMPD/$1.mov" 2>"$LOG" & RP=$!; sleep 0.3; }
stop() {
  grep -q "Recording started" "$LOG" || echo "REC $CUR NOT STARTED"
  kill -INT $RP; for _ in $(seq 1 60); do kill -0 $RP 2>/dev/null || break; sleep 0.5; done
  kill -0 $RP 2>/dev/null && { echo "REC $CUR NOT STOPPED"; kill -9 $RP; }
  if [ -s "$TMPD/$CUR.mov" ]; then mv "$TMPD/$CUR.mov" "$C/"; echo "clip $CUR"; else echo "REC $CUR EMPTY"; fi
}

TERRAIN="center -13554295 5919720"
NA="-10909310 5621521"; MID="-5009377 5780349"; EU="1113195 5942074"

# A first pass over every sample fills the tile caches, so the recorded pass has no blanks.
send "open Terrain and Hillshade" "wait 8" "$TERRAIN" "tilt 66" "wait 6" "anim 6 360 66" "wait 3" "toggle" "wait 6" "anim 6 360 66" "wait 3" "back" "wait 1"
send "open Globe and Projections" "wait 10" "scalemul $GLOBE" "panto $NA 0.2" "wait 5" "panto $MID 2" "wait 3" "choose2 1" "wait 5" "panto $EU 2" "wait 4" "back" "wait 1"
send "open Weather Grids" "wait 10" "back" "wait 1"
send "open Live Flights" "wait 10" "slider 400" "wait 5" "back" "wait 1"
send "open Edit Features" "wait 10" "back" "wait 1"
send "open Shape Operations" "wait 10" "choose 2" "wait 4" "back" "wait 1"
send "open Heatmap" "wait 10" "zoomanim 0.4 2" "wait 2" "zoomanim 2.5 2" "wait 2" "back" "wait 1"

send "open Terrain and Hillshade" "wait 6" "$TERRAIN" "tilt 66" "wait 8"
rec 1b; send "anim 4.5 180 66"; stop; send "toggle" "wait 7"; rec 1c; send "anim 4.5 180 66"; stop; send "back" "wait 1"
send "open Globe and Projections" "wait 10" "scalemul $GLOBE" "panto $NA 0.2" "wait 6"
rec 2g; send "wait 0.6" "panto $MID 2.4" "wait 0.2"; stop; send "choose2 1" "wait 5"
rec 2h; send "wait 0.3" "panto $EU 2.4" "wait 0.5"; stop; send "back" "wait 1"
send "open Weather Grids" "wait 10"; rec 2w; send "slider 0" "wait 6.8"; stop; send "back" "wait 1"
send "open Live Flights" "wait 10" "slider 400" "wait 3"; rec 2b; send "wait 4"; stop; send "back" "wait 1"
send "open Edit Features" "wait 9"
rec 3a; send "editdrag 0 2 1500 -1300 1.8" "wait 0.3" "editdrag 0 -1 -700 900 1.4" "wait 0.3" "editdrag 2 0 900 600 1.2" "wait 0.7"; stop; send "back" "wait 1"
send "open Shape Operations" "wait 9"; rec 3b; send "wait 1.6" "choose 2" "wait 3.3"; stop; send "back" "wait 1"
send "open Heatmap" "wait 10"; rec 3c; send "wait 0.25" "zoomanim 0.4 2.2" "wait 0.25" "zoomanim 2.5 2.2" "wait 0.3"; stop; send "back"
finish 2>/dev/null
xcrun simctl status_bar "$SIM" clear
rm -rf "$TMPD"

# Join. A clip is path[^skip][@seconds][~slower]: skip its first seconds, keep the next
# seconds, play it that many times slower. App Store previews must be 15 to 30 seconds.
JD=$(mktemp -d); JOIN=$JD/appvideo   # the joiner reads silence.m4a from its own folder
swiftc -O "$HERE/appvideo.swift" -o "$JOIN" || exit 1
cp "$HERE/silence.m4a" "$JD/"
if [ "$KIND" = iphone ]; then G="$C/2g.mov@1.4 $C/2h.mov@5.4"; else G="$C/2g.mov $C/2h.mov"; fi
"$JOIN" "$OUTD/$KIND-preview-1.mp4" $W $H "$C/1b.mov" "$C/1c.mov"
"$JOIN" "$OUTD/$KIND-preview-2.mp4" $W $H $G "$C/2w.mov@5.7" "$C/2b.mov@3.4"
"$JOIN" "$OUTD/$KIND-preview-3.mp4" $W $H "$C/3a.mov@6.2" "$C/3b.mov~1.15" "$C/3c.mov^0.35@5.35"
rm -rf "$JD"
echo "DONE: $OUTD"
