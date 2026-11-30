#!/bin/bash
# INTERNAL TEST TOOL - NOT PART OF THE SAMPLES. See tools/howdoi-driver/README.md.
#
# Memory soak: enter/leave Vector File Formats 25 times, rest 30 s, then Offline Tiles 10
# times. A leak climbs steadily; caches level off and drop back when idle. Use a device.

DIR=$(cd "$(dirname "$0")" && pwd); . "$DIR/common.sh"
install_app
start soak; send "mem"
for _ in $(seq 1 25); do send "open Vector File Formats" "wait 9" "back" "wait 4" "mem" || break; done
send "wait 30" "mem"
for _ in $(seq 1 10); do send "open Offline Tiles" "wait 9" "back" "wait 4" "mem" || break; done
finish
echo "problems: $(problems | wc -l | tr -d ' ')"
echo "memory MB (start, 25 x VFF, after rest, 10 x Offline Tiles): $(mems)"
