#!/bin/bash
# INTERNAL TEST TOOL - NOT PART OF THE SAMPLES. See tools/howdoi-driver/README.md.
#
# Basemap ownership regression suite (Offline Tiles, Vector File Formats). About 20 minutes.
#   C1  Offline Tiles: 32 archive switches, then back to the menu
#   C2  Vector File Formats: 11 format switches, then back
#   F   the short switch-then-back sequences that used to crash (thinkgeosdk 271ad4637)
#   C3  tilt 55 degrees, then switch
#   C4  enter/leave Offline Tiles 6 times and Vector File Formats 8 times (memory)
#   C5  CPU with the map visible, covered by another page, and after 30 s in the background
# Pass: no "APP GONE"/"TIMEOUT", no problem lines, every screenshot draws, memory does not
# keep climbing. CPU and memory numbers only mean something on a real device.

DIR=$(cd "$(dirname "$0")" && pwd); . "$DIR/common.sh"
install_app
report() { echo "  problems: $(problems | wc -l | tr -d ' ')"; echo "  memory MB: $(mems)"; }

echo "C1: Offline Tiles, 32 switches"; start c1
send "mem" "open Offline Tiles" "wait 10" "mem"; shot c1-00
for n in $(seq 1 32); do send "choose 2" "wait 5" "mem"; [ $n -le 12 ] && shot c1-$(printf %02d $n); done
send "back" "wait 8" "state" "mem" && echo "  back survived"; finish; report

echo "C2: Vector File Formats, 11 switches"; start c2
send "open Vector File Formats" "wait 10" "mem"; shot c2-00
for n in $(seq 1 11); do send "choose 2" "wait 5" "mem"; shot c2-$(printf %02d $n); done
send "back" "wait 8" "state" "mem" && echo "  back survived"; finish; report

for run in 1 2 3; do
  echo "F-A$run: Vector File Formats, 2 switches, back"; start fA$run
  send "open Vector File Formats" "wait 8" "choose 2" "wait 5" "choose 1" "wait 5" && send "back" "wait 8" "state" && echo "  survived"
  finish; report
done
echo "F-C: Offline Tiles, 3 switches, back"; start fC
send "open Offline Tiles" "wait 8" "choose 1" "wait 5" "choose 2" "wait 5" "choose 3" "wait 5" && send "back" "wait 8" "state" && echo "  survived"
finish; report

start rest
echo "C3: tilt, then switch"
send "open Offline Tiles" "wait 10" "tilt 55" "wait 4" "state"; shot c3-0
for n in 1 2 3 4; do send "choose 2" "wait 6" "state"; shot c3-$n; done
send "back" "wait 4" "mem"
echo "C4: enter/leave Offline Tiles 6 times"
for n in $(seq 1 6); do send "open Offline Tiles" "wait 9" "state"; shot c4-$n; send "back" "wait 4" "mem"; done
echo "C4b: enter/leave Vector File Formats 8 times"
for n in $(seq 1 8); do send "open Vector File Formats" "wait 9"; shot c4b-$n; send "back" "wait 4" "mem"; done
echo "C5: CPU visible / covered / back"
send "open Offline Tiles" "wait 10" "cpu 8" "cover" "wait 2" "state" "cpu 28" "back" "wait 3" "state" "cpu 8"
send "pan" "wait 3"; shot c5-pan; send "zoomin" "wait 4" "state"; shot c5-zoom
echo "C5b: 30 s in the background"
background 32
send "state" "cpu 6" "pan" "wait 3"; shot c5-bg-pan; send "zoomin" "wait 4" "state" "mem"; shot c5-bg-zoom
send "back" "wait 3" "mem"
echo "  app restarted during the run: $([ "$(grep -c 'driver up' "$OUT/console.log")" -gt 1 ] && echo yes || echo no)"
finish; report
grep -hE "CPU " "$OUT/console.log" | sed 's/.*\[ZZ\] [0-9:.]* /  /'
echo "results: $OUT_ROOT"
