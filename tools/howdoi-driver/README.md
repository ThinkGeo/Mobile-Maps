# HowDoI test driver (internal)

**This is an internal ThinkGeo test tool, not part of the samples.** You do not need it to
build, run or learn from the HowDoI gallery. It is not in `HowDoISample.sln`, and it is not
compiled into the gallery unless you run the scripts below.

ThinkGeo uses it to rerun regression checks on the gallery: open samples, switch their
choices, leave and come back, and read memory and CPU while doing it.

## What is here

| Path | What it does |
|---|---|
| `HowDoIDriver.cs` | In-app driver (iOS). It starts only when the app is launched with `HOWDOI_DRIVER=1`, then reads commands from a file in the app's sandbox. |
| `ios/build.sh` | Builds the gallery for iOS with the driver compiled in. It copies the driver into `HowDoISample` for that build only and deletes it afterwards. |
| `ios/common.sh` | Shared helpers for simulator and device: install, launch, send a step, screenshot, background the app. |
| `ios/basemap-suite.sh` | Basemap ownership suite, about 20 minutes. See the comment at the top for what each check covers. |
| `ios/vff-soak.sh` | Memory soak: enter/leave Vector File Formats 25 times. |
| `ios/detached-basemap.sh` | Takes the terrain sample's basemap off without disposing it, then leaves while its tiles still load. Needs network. |
| `android/helpers.sh` | Basic adb + uiautomator helpers (tap by text, back, alive, memory). Android has no in-app driver. |

Results go to `tools/howdoi-driver/out/`, which git ignores.

## Requirements

- macOS with Xcode. `simctl` and `devicectl` come with Xcode.
- .NET 10 SDK with the iOS workload (`dotnet workload install ios`).
- Devices only: an Apple Development certificate in the keychain, and a development
  provisioning profile that covers `com.thinkgeo.ioshowdoi` and the device.
- Android only: Android platform-tools (`adb`) and `python3`.

## Running on iOS

Simulator (boot one first):

```sh
tools/howdoi-driver/ios/build.sh
tools/howdoi-driver/ios/basemap-suite.sh
```

Device:

```sh
export HOWDOI_TARGET=device
export HOWDOI_DEVICE_UDID=<from: xcrun devicectl list devices>
export HOWDOI_CODESIGN_KEY="Apple Development: <name> (<id>)"   # security find-identity -v -p codesigning
export HOWDOI_PROVISION=<profile UUID>
tools/howdoi-driver/ios/build.sh
tools/howdoi-driver/ios/basemap-suite.sh
tools/howdoi-driver/ios/vff-soak.sh
```

The device must be unlocked and trusted, with Developer Mode on. Installing replaces any
App Store or TestFlight build of the gallery on that device.

Set `HOWDOI_SIM_UDID` to pick a simulator other than the first booted one, and
`HOWDOI_BUILD_ARGS` to pass extra build arguments (for example `-p:ThinkGeoUseSource=true`).

## Reading the results

- `APP GONE` or `TIMEOUT` means the app crashed or hung. The console log of that run is in
  `out/<run>/console.log`.
- `problems` counts exceptions the driver saw: first-chance `ObjectDisposedException` /
  `InvalidOperationException`, unhandled and unobserved exceptions.
- Look at the screenshots: every switch should draw.
- Memory and CPU are only meaningful on a real device. Memory that rises and falls back is
  caching. Memory that climbs on every round is a leak.

## Driver commands

The scripts write steps to `Library/zz_cmd.txt` in the app's sandbox. Each step is a
sequence number followed by one command per line:

| Command | Does |
|---|---|
| `open <sample title>` | Opens the sample with that title from the menu. |
| `back` | Goes back one page. |
| `cover` | Pushes a plain page over the map. |
| `choose <n>` | Picks option n in the sample's choice strip. |
| `tilt <degrees>` | Tilts the map. |
| `pan`, `zoomin` | Zooms out / in one level. |
| `unsetbasemap` | Takes the basemap off the map without disposing it, as an app replacing its basemap may. |
| `wait <seconds>` | Waits. |
| `state` | Logs the page, the map's tilt, basemap and scale, and the GL views. |
| `mem` | Logs memory: phys_footprint, the number Xcode's gauge shows, and managed heap. |
| `cpu <seconds>` | Logs the app's CPU use over that time. |

The driver finds samples by title and the choice strip by its type name, so it follows the
gallery's menu and `ChoiceStrip`. If those change, update `HowDoIDriver.cs`.
