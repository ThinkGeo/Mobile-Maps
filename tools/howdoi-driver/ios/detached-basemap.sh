#!/bin/bash
# INTERNAL TEST TOOL - NOT PART OF THE SAMPLES. See tools/howdoi-driver/README.md.
#
# A basemap taken off its map without being disposed, then the page closed while its
# terrain (DEM) and imagery tiles are still loading. Those tiles landing afterwards used to
# crash the app (ArgumentOutOfRangeException from MapUtil.GetScale, map width 0).
# Ten rounds at different delays; pass = the app survives all of them. Needs network.

DIR=$(cd "$(dirname "$0")" && pwd); . "$DIR/common.sh"
install_app
start detached
for delay in 0.5 1 1.5 2 3 0.5 1 1.5 2 3; do
  echo "round: unset after ${delay}s"
  send "open Terrain and Hillshade" "wait $delay" "unsetbasemap" "back" "wait 8" "state" "mem" || break
done
finish
echo "problems: $(problems | wc -l | tr -d ' ')"
problems
