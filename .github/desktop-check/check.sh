#!/usr/bin/env bash
# Starts the desktop app of a package on macOS over made-up chats, lets probe.js walk it from inside and does to its window
# what a user does. Usage: check.sh <the .app> <data folder> <results folder> <export>
# It judges nothing: everything it saw is printed and kept. macOS ships bash 3.2, so nothing newer here.
set -uo pipefail

bundle=$1; app="$bundle/Contents/MacOS"; data=$2; out=$3; export_file=$4; exe="$app/MultiMessengerAnalytics"; name=MultiMessengerAnalytics
mkdir -p "$out"
log="$out/app.log"; : > "$log"
pid=

say() { echo; echo "=== $*"; }
shot() { screencapture -x "$out/$1.png" 2>> "$out/screencapture.log" || echo "  no screenshot $1"; }
start() { Storage__RootDirectory="${1:-$data}" "$exe" >> "$log" 2>&1 & pid=$!; }
running() { kill -0 "$pid" 2> /dev/null; }
# Waits until the log has the text more often than before: $1 text, $2 seconds, $3 how often it was there.
count() { grep -c -- "$1" "$log"; }
wait_for() { local i; for i in $(seq $(($2 * 5))); do [ "$(count "$1")" -gt "${3:-0}" ] && return 0; sleep 0.2; done; return 1; }
wait_end() { local i; for i in $(seq $(($1 * 10))); do running || { wait "$pid"; echo "  ended, exit code $?, after about $((i / 10)).$((i % 10)) s"; return; }; sleep 0.1; done; echo "  STILL RUNS after $1 s"; kill -KILL "$pid"; wait "$pid" 2> /dev/null; }
script() { osascript -e "$1" 2>&1; }
# A click of the mouse itself: System Events only presses what an app lists among its controls.
click() { osascript -l JavaScript -e "ObjC.import('CoreGraphics'); for (const kind of [\$.kCGEventMouseMoved, \$.kCGEventLeftMouseDown, \$.kCGEventLeftMouseUp]) { \$.CGEventPost(\$.kCGHIDEventTap, \$.CGEventCreateMouseEvent(\$(), kind, { x: $1, y: $2 }, \$.kCGMouseButtonLeft)); delay(0.1); }" 2>&1; }
saved() { echo "  in Downloads:"; (cd ~/Downloads && for f in *; do [ -f "$f" ] && echo "    $(stat -f '%z bytes' "$f"), $(file -b "$f" | cut -c1-70): $f"; done; for f in *.json; do [ -f "$f" ] && python3 -c 'import json, sys; print("    messages in it:", len(json.load(open(sys.argv[1]))["messages"]))' "$f"; done); }
window() { script "tell application \"System Events\" to tell (first process whose unix id is $pid) to get {title, position, size} of windows"; }
# A slow Mac takes its time to open one. What the app does instead goes to a file: a call that never returns shows there.
wait_dialog() {
    local i
    for i in $(seq 60); do
        case "$(script "with timeout of 5 seconds
            tell application \"System Events\" to tell (first process whose unix id is $pid) to get (count of windows) + (count of sheets of window 1)
        end timeout")" in 0 | 1) ;; [2-9]) echo "  a dialog after about $((i - 1)) s"; sleep 2; return ;; esac
        [ "$i" -eq 20 ] && sample "$pid" 2 -file "$out/no-dialog-$1.txt" > /dev/null 2>&1
        sleep 1
    done
    echo "  NO DIALOG"
}
front() { lsappinfo info -only name "$(lsappinfo front)" 2>&1; }

say "Computer"
sw_vers; uname -m; sysctl -n hw.memsize machdep.cpu.brand_string
system_profiler SPDisplaysDataType 2> /dev/null | grep -E "Resolution|Main Display|Metal"
file "$exe"; codesign -dv "$exe" 2>&1 | grep -E "Signature|flags|Identifier"; codesign -dv "$app/PhotinoX.Native.dylib" 2>&1 | grep -E "Signature|TeamId"
otool -l "$app/PhotinoX.Native.dylib" | grep -A3 LC_BUILD_VERSION | grep -E "minos|sdk"
du -sm "$app"

say "Start"
began=$(date +%s)
start
if wait_for "The window shows" 60; then echo "  the server answers after about $(($(date +%s) - began)) s"; else echo "  NO WINDOW"; tail -40 "$log"; fi
sleep 6; shot start
echo "  window: $(window)"; echo "  in front: $(front)"

say "The walk"
# A step may leave the window with a page that is not the app's: then the probe falls silent, and the app starts anew.
last=0; quiet=0; restarts=0
for i in $(seq 170); do
    sleep 1
    seen=$(count "/probe?")
    [ $((i % 6)) -eq 0 ] && shot "walk-$(printf %03d "$i")"
    if [ "$(count 'what=done')" -gt 0 ]; then break; fi
    if [ "$seen" -gt "$last" ]; then last=$seen; quiet=0; else quiet=$((quiet + 1)); fi
    if [ "$quiet" -ge 25 ] || ! running; then
        running && echo "  silent for $quiet s after: $(grep -- '/probe?' "$log" | tail -1 | grep -o 'what=[^" ]*')" || echo "  THE APP ENDED"
        shot "silent-$restarts"; echo "  window: $(window)"
        kill -TERM "$pid" 2> /dev/null; wait_end 10
        restarts=$((restarts + 1)); [ "$restarts" -gt 5 ] && break
        quiet=0; start; sleep 5
    fi
done
grep -o '/probe?[^" ]*' "$log" | grep -v what=alive | sed 's/^.probe.what=/  /; s/%20/ /g; s/%2F/\//g; s/%E2%80%94/-/g; s/+/ /g'
saved
echo "  browsers started: $(ps -axo comm= | grep -cE 'MacOS/(Safari|Google Chrome|firefox|Microsoft Edge)$')"

say "Memory after the walk"
ps -axo rss=,comm= | grep -E "$name|WebKit" | awk '{ printf "  %d MB %s\n", $1 / 1024, $2 }'
echo "  files of the window outside the data folder:"; ls -d ~/Library/WebKit/*ulti* ~/Library/Caches/*ulti* ~/Library/HTTPStorages/*ulti* 2> /dev/null | sed 's/^/    /'

running || { start; sleep 8; }

say "A second start"
open -a Finder; sleep 2; echo "  in front before: $(front)"
Storage__RootDirectory="$data" "$exe" > "$out/second.log" 2>&1; echo "  exit code $?"
sleep 2; echo "  in front after: $(front), apps running: $(pgrep -x "$name" | wc -l | tr -d ' ')"; shot second

say "The page's process dies"
before=$(count "lost its page"); alive=$(count what=alive)
pkill -KILL -f com.apple.WebKit.WebContent; echo "  killed: $?"
if wait_for "lost its page" 20 "$before"; then echo "  the host noticed"; else echo "  THE HOST DID NOT NOTICE"; fi
if wait_for what=alive 20 "$alive"; then echo "  the page is back"; else echo "  THE PAGE IS NOT BACK"; fi
sleep 2; shot recovered

say "Cmd+Q"
script "tell application \"System Events\" to set frontmost of (first process whose unix id is $pid) to true"
script 'tell application "System Events" to keystroke "q" using command down'
wait_end 10

say "The close button"
start; sleep 6
script "tell application \"System Events\" to tell (first process whose unix id is $pid) to click (first button of window 1 whose subrole is \"AXCloseButton\")"
wait_end 10

say "SIGTERM, SIGTERM at once"
start; sleep 5; kill -TERM "$pid"; wait_end 10
shown=$(count "The window shows"); start; wait_for "The window shows" 20 "$shown"; kill -TERM "$pid"; wait_end 10

say "An export through the file dialog"
start "$data-fresh"
if wait_for "what=choose" 30; then
    place=$(grep -o 'what=choose&x=[0-9]*&y=[0-9]*' "$log" | tail -1); x=${place#*x=}; x=${x%%&*}; y=${place##*y=}
    corner=$(script "tell application \"System Events\" to tell (first process whose unix id is $pid) to get position of window 1"); echo "  window at $corner, button at $x, $y"
    # 28 points of title bar lie above the page.
    click $((${corner%%,*} + x)) $((${corner##*, } + 28 + y))
    wait_dialog import; shot dialog
    script 'tell application "System Events" to keystroke "g" using {command down, shift down}'; sleep 4
    script "tell application \"System Events\" to keystroke \"$export_file\""; sleep 4; shot dialog-path
    script 'tell application "System Events" to key code 36'; sleep 4
    script 'tell application "System Events" to key code 36'
    if wait_for "what=imported" 40; then grep -o 'what=imported[^" ]*' "$log" | sed 's/^/  /'; else echo "  NOT IMPORTED"; fi
    shot imported
else
    echo "  THE SIGN-IN PAGE DID NOT SHOW THE BUTTON"; shot dialog
fi
kill -TERM "$pid"; wait_end 10

say "A server that does not start"
Kestrel__Endpoints__Http__Url=http://203.0.113.5:80 Storage__RootDirectory="$data" "$exe" >> "$log" 2>&1 & pid=$!
wait_dialog failure; shot failure; echo "  window: $(window)"
script 'tell application "System Events" to key code 36'
wait_end 8

# Until here the program ran as the terminal's own. Opened as a click opens it, macOS holds the app to its Info.plist.
say "Opened as an app"
plutil -p "$bundle/Contents/Info.plist"; file -b "$bundle/Contents/Resources/app.icns"
bundled() { grep -o '/probe?what=[^" ]*' "$data/diagnostics.log" | tail -n +$((before + 1)); }
before=$(grep -c '/probe?what=' "$data/diagnostics.log")
open --env Storage__RootDirectory="$data" "$bundle"; echo "  open: $?"
for i in $(seq 30); do sleep 1; [ "$i" -eq 12 ] && shot bundle-saving; bundled | grep -q 'end&step=saveMessages' && break; done
sleep 1; shot bundle; pid=$(pgrep -x "$name" | head -1); echo "  running: ${pid:-no}; window: $(window)"
bundled | grep -v 'what=alive' | sed 's/^/  /'
saved
kill -TERM "$pid"; sleep 2; pkill -KILL -x "$name"

say "Problems in the app's log"
grep -E " (WRN|ERR|FTL)\]" "$data/diagnostics.log" | grep -vE "Overriding HTTP|DataProtection|encryptor" | cut -c1-220 | sort | uniq -c | tail -30
cp "$data/diagnostics.log" "$out"
exit 0
