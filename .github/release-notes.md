Every package holds the app in two forms over the same chats: `MultiMessengerAnalytics` opens a window of its own, `MultiMessengerAnalytics.Web` opens your browser at `http://localhost:7733`.

**Windows.** Unpack the ZIP and start `MultiMessengerAnalytics.exe` or `MultiMessengerAnalytics.Web.exe`. The app isn't signed, so Windows may stop it the first time: choose *More info*, then *Run anyway*.

**macOS.** Paste this into the terminal instead of downloading a file below: macOS stops an unsigned app that a browser downloaded.

```bash
curl -L https://github.com/Qyperion/MultiMessengerAnalytics/releases/latest/download/\
MultiMessengerAnalytics-Darwin-$(uname -m).tar.gz | tar xz -C /Applications
open "/Applications/MultiMessenger Analytics.app"
```

For the browser: `"/Applications/MultiMessenger Analytics.app/Contents/MacOS/MultiMessengerAnalytics.Web"`.

**Linux.** The window needs WebKitGTK 4.1 and libnotify (`sudo apt install libwebkit2gtk-4.1-0 libnotify4` on Ubuntu and Debian). For the browser start `MultiMessengerAnalytics.Web` from the same folder.

```bash
curl -L https://github.com/Qyperion/MultiMessengerAnalytics/releases/latest/download/\
MultiMessengerAnalytics-Linux-$(uname -m).tar.gz | tar xz
./MultiMessengerAnalytics/MultiMessengerAnalytics
```

**Updating.** Close the app and put the new version in place of the old one; the commands above do it, on Linux when run in the same folder. Your chats lie in a folder of their own and stay.

What to know before the first start: [Quick start](https://github.com/Qyperion/MultiMessengerAnalytics#-quick-start).
