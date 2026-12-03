# INTERNAL TEST TOOL - NOT PART OF THE SAMPLES. See tools/howdoi-driver/README.md.
#
# Basic Android helpers: drive the installed gallery through the UI with adb and
# uiautomator (there is no in-app driver on Android). Source it, then e.g.:
#   tap "Offline Tiles"; sleep 8; tap "PMTiles vector"; sleep 5; back; alive
#
# Environment:
#   ANDROID_SERIAL  which device adb talks to, if more than one is connected (adb's own variable)
#   ANDROID_HOME    SDK location; default ~/Library/Android/sdk
#
# Swipes that start at a screen edge become the system back gesture; start them inset.

PATH=$PATH:${ANDROID_HOME:-$HOME/Library/Android/sdk}/platform-tools
APP_ID=com.thinkgeo.androidhowdoi
UI_XML=$(mktemp -t howdoi-ui)

ui() { adb shell uiautomator dump /sdcard/u.xml >/dev/null 2>&1; adb pull /sdcard/u.xml "$UI_XML" >/dev/null 2>&1; }

# Taps the element whose text or content-desc is exactly $1.
tap() {
  ui
  local xy
  xy=$(python3 - "$1" "$UI_XML" <<'PY'
import re, sys
s = open(sys.argv[2]).read()
for m in re.finditer(r'<node [^>]*>', s):
    n = m.group(0)
    t = re.search(r'text="([^"]*)"', n).group(1)
    d = re.search(r'content-desc="([^"]*)"', n).group(1)
    if sys.argv[1] in (t, d):
        a, b, c, e = map(int, re.findall(r'\d+', re.search(r'bounds="([^"]*)"', n).group(1)))
        print((a + c) // 2, (b + e) // 2)
        break
PY
)
  if [ -n "$xy" ]; then adb shell input tap $xy; echo "  tap '$1' at $xy"; else echo "  NOT FOUND '$1'"; fi
}

back() { adb shell input keyevent KEYCODE_BACK; }
alive() { adb shell pidof $APP_ID >/dev/null && echo "  alive" || echo "  APP GONE"; }

# The first 40 texts on screen, to see where you are.
texts() {
  ui
  python3 - "$UI_XML" <<'PY'
import re, sys
print(re.findall(r'text="([^"]+)"', open(sys.argv[1]).read())[:40])
PY
}

# Memory of the app in MB (TOTAL PSS from dumpsys meminfo).
mem() { adb shell dumpsys meminfo $APP_ID | awk '/TOTAL PSS:/ {printf "%.0f\n", $3/1024; exit}'; }
