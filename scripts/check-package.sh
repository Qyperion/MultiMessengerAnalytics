#!/usr/bin/env bash
# Starts both programs of a package of scripts/package.sh over made-up chats: the browser one counts every chat, which
# takes the storage, the providers and the native library, and answers at its own address; the window shows the chats.
# Usage: scripts/check-package.sh <archive>
# Linux needs WebKitGTK 4.1 and libnotify for the window, and xvfb-run where there is no screen.
set -euo pipefail
cd "$(dirname "$0")/.."

name=MultiMessengerAnalytics
work=$(mktemp -d)
work=$(cd "$work" && pwd -P)
data="$work/data"
log="$data/diagnostics.log"
app=
stop() {
    [ -z "$app" ] || kill "$app" 2> /dev/null || true
    [ -z "$app" ] || wait "$app" 2> /dev/null || true
    app=
}
trap 'stop; rm -rf "$work" 2> /dev/null || true' EXIT
fail() { echo "PACKAGE FAILED: $package, $1"; cat "$work/out" "$log" 2> /dev/null || true; exit 1; }
wait_for() { for _ in $(seq "$1"); do if "${@:2}"; then return 0; fi; sleep 1; done; return 1; }

package=$1
case "$package" in
    *.zip) "$(command -v pwsh || command -v powershell)" -NoProfile -Command "Expand-Archive -Path '$package' -DestinationPath '$(cygpath -w "$work")'" ;;
    *) tar -xzf "$package" -C "$work" ;;
esac
programs="$work/$name"
[ "$(uname -s)" != Darwin ] || programs="$work/MultiMessenger Analytics.app/Contents/MacOS"
case "$(uname -s)" in MINGW* | MSYS*) export Storage__RootDirectory="$(cygpath -w "$data")" ;; *) export Storage__RootDirectory="$data" ;; esac
dotnet run --project tests/DemoExport --configuration Release -- --data "$Storage__RootDirectory" --size Small

# As a demo it signs everyone in and opens each chat by itself.
Demo__Enabled=true "$programs/$name.Web" --urls http://localhost:5088 > "$work/out" 2>&1 &
app=$!
is_counted() { grep -q "chats are counted" "$work/out"; }
wait_for 90 is_counted || fail "the chats were not counted"
grep "chats are counted" "$work/out"
! grep -qE "was not counted| (ERR|FTL)\]" "$work/out" || fail "a chat was not counted"
curl --silent --fail --output /dev/null http://localhost:5088/dashboard || fail "the demo does not answer"
stop

# Started bare, as a click starts it: a container of .NET names a port of its own.
unset ASPNETCORE_HTTP_PORTS
"$programs/$name.Web" > "$work/out" 2>&1 < /dev/null &
app=$!
answers() { curl --silent --fail --output /dev/null http://localhost:7733/login; }
wait_for 30 answers || fail "nothing answers at the app's own address"
files=$(curl --silent http://localhost:7733/login | grep -oE '(href|src)="[^"]+\.(css|js)"' | cut -d'"' -f2)
[ -n "$files" ] || fail "its page names no styles and scripts"
for file in $files; do
    curl --silent --fail --output /dev/null "http://localhost:7733/$file" || fail "its page lacks $file"
done
echo "$(wc -w <<< "$files" | tr -d ' ') styles and scripts of the page are in their place"
grep "is open in your browser" "$work/out" || fail "it does not say where it is open"
"$programs/$name.Web" | grep "runs already" || fail "a second start is not sent to the first"
stop

: > "$log"
start=()
if [ "$(uname -s)" = Darwin ]; then
    # As a click starts it, by its Info.plist.
    open --env Storage__RootDirectory="$data" "$work/MultiMessenger Analytics.app"
else
    [ "$(uname -s)" != Linux ] || [ -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ] || start=(xvfb-run --auto-servernum)
    ${start[@]+"${start[@]}"} "$programs/$name" > "$work/out" 2>&1 &
    app=$!
fi
is_shown() { grep -q 'The window shows' "$log" && grep -qE 'MainDashboard.*finished' "$log"; }
wait_for 60 is_shown || fail "the window does not show the chats"
! grep -qE " (ERR|FTL)\]" "$log" || fail "the window's log has an error"
case "$(uname -s)" in
    MINGW* | MSYS*) stop ;;
    *)
        pkill -TERM -f "$programs/$name" && app=
        is_closed() { ! pgrep -f "$programs/$name" > /dev/null; }
        if ! wait_for 20 is_closed; then
            # What each thread waits in tells a program that hangs from one that is slow to end.
            [ "$(uname -s)" != Darwin ] || sample "$(pgrep -f "$programs/$name" | head -1)" 2 -file /dev/stdout 2> /dev/null | sed '/^Binary Images/,$d' | head -200 || true
            ! wait_for 20 is_closed || echo "It closed later, within 20 s more."
            fail "the window does not close"
        fi
        ;;
esac
echo "PACKAGE OK: $package"
