#!/usr/bin/env bash
# Packs the app with .NET inside for the system it runs on: MultiMessengerAnalytics opens a window of its own,
# MultiMessengerAnalytics.Web the browser. On macOS they come as an app for Applications, elsewhere as a folder; on
# Windows run it in Git Bash. Usage: scripts/package.sh [version]
# macOS and Linux name the archive by uname, for the README's commands to find the right one.
set -euo pipefail
cd "$(dirname "$0")/.."

version=${1:-1.0.0}
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

top=MultiMessengerAnalytics
package="MultiMessengerAnalytics-$(uname -s)-$(uname -m).tar.gz"
case "$(uname -s)" in
    Darwin) top="MultiMessenger Analytics.app" ;;
    Linux) ;;
    MINGW* | MSYS*) package=MultiMessengerAnalytics-win-x64.zip ;;
    *) echo "Windows, macOS or Linux only" >&2; exit 1 ;;
esac
programs="$work/$top"
texts="$work/$top"
if [ "$(uname -s)" = Darwin ]; then
    programs="$work/$top/Contents/MacOS"
    texts="$work/$top/Contents/Resources"
fi

# Into one folder: all but a few files of the two are the same.
mkdir -p "$texts"
for host in Desktop Web; do
    dotnet publish src/$host/$host.csproj --configuration Release --use-current-runtime --self-contained \
        --output "$programs" -p:Version="$version" --nologo --verbosity quiet
done
cp LICENSE THIRD-PARTY-NOTICES.md "$texts"

if [ "$(uname -s)" = Darwin ]; then
    information="$work/$top/Contents/Info.plist"
    oldest=$(otool -l "$programs/MultiMessengerAnalytics" | awk '$1 == "minos" { print $2; exit }')
    cp src/Desktop/Info.plist "$information"
    plutil -insert CFBundleShortVersionString -string "$version" "$information"
    plutil -insert CFBundleVersion -string "$version" "$information"
    plutil -insert LSMinimumSystemVersion -string "$oldest" "$information"

    icons="$work/app.iconset"
    mkdir "$icons"
    for size in 16 32 128 256; do
        sips -z $size $size src/Application/wwwroot/icon.png --out "$icons/icon_${size}x${size}.png" > /dev/null
        sips -z $((size * 2)) $((size * 2)) src/Application/wwwroot/icon.png --out "$icons/icon_${size}x${size}@2x.png" > /dev/null
    done
    iconutil --convert icns --output "$texts/app.icns" "$icons"
fi

if [ "${package##*.}" = zip ]; then
    # PowerShell 7 where there is one: the older writes the paths inside with backslashes, which only Windows reads.
    "$(command -v pwsh || command -v powershell)" -NoProfile -Command "Compress-Archive -Force -Path '$(cygpath -w "$work/$top")' -DestinationPath '$package'"
else
    tar -czf "$package" -C "$work" "$top"
fi
echo "PACKED: $package ($(du -h "$package" | awk '{ print $1 }'))"
