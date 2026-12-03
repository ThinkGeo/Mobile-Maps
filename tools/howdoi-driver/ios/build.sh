#!/bin/bash
# INTERNAL TEST TOOL - NOT PART OF THE SAMPLES. See tools/howdoi-driver/README.md.
#
# Builds HowDoISample for iOS with the test driver compiled in. The driver file is copied
# into HowDoISample for this build only and removed afterwards, even if the build fails.
#
# Environment:
#   HOWDOI_TARGET         sim (default) or device
#   HOWDOI_CODESIGN_KEY   device only: signing identity, e.g. "Apple Development: Name (ID)"
#                         (see: security find-identity -v -p codesigning)
#   HOWDOI_PROVISION      device only: UUID of a development provisioning profile that
#                         covers com.thinkgeo.ioshowdoi and the device
#   HOWDOI_BUILD_ARGS     extra dotnet build arguments, e.g. -p:ThinkGeoUseSource=true
#   HOWDOI_CONFIGURATION  Release (default) or Debug; Debug gives full stack traces

set -u
TARGET=${HOWDOI_TARGET:-sim}
TOOL_DIR=$(cd "$(dirname "$0")/.." && pwd)
PROJ_DIR=$(cd "$TOOL_DIR/../../HowDoISample" && pwd)
COPY=$PROJ_DIR/ZzHowDoIDriver.cs
LOG=${HOWDOI_OUT:-$TOOL_DIR/out}/build.log
mkdir -p "$(dirname "$LOG")"

if [ "$TARGET" = device ]; then
  RID=ios-arm64
  SIGN=("-p:CodesignKey=${HOWDOI_CODESIGN_KEY:?set HOWDOI_CODESIGN_KEY}" "-p:CodesignProvision=${HOWDOI_PROVISION:?set HOWDOI_PROVISION}")
else
  RID=iossimulator-arm64
  SIGN=()
fi

trap 'rm -f "$COPY"' EXIT
cp "$TOOL_DIR/HowDoIDriver.cs" "$COPY"
cd "$PROJ_DIR"
CONFIG=${HOWDOI_CONFIGURATION:-Release}
rm -rf obj/$CONFIG/net10.0-ios bin/$CONFIG/net10.0-ios
echo "building $TARGET ($RID), log: $LOG"
# ValidateXcodeVersion=false: the iOS workload may lag the installed Xcode.
dotnet build HowDoISample.csproj -f net10.0-ios -c $CONFIG -r $RID \
  -p:ValidateXcodeVersion=false -nodeReuse:false ${SIGN[@]+"${SIGN[@]}"} ${HOWDOI_BUILD_ARGS:-} > "$LOG" 2>&1
if grep -q "Build succeeded" "$LOG"; then
  echo "ok: $(ls -d bin/$CONFIG/net10.0-ios/$RID/HowDoISample.app)"
else
  echo "BUILD FAILED"; grep -E " error " "$LOG" | sort -u | head -10; exit 1
fi
