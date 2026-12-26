# Security policy

## Reporting a vulnerability

Please report a vulnerability privately: open the repository's **Security** tab and choose **Report a vulnerability**
(GitHub's private vulnerability reporting). Do not open a public issue for it. Say what an attacker can do, and how to
reproduce it with made-up data; never attach a real export or a session file.

Only the latest release is supported: it is what `main` holds. A fix is made on `develop` and comes with the next release.

## What counts

The app runs on the user's own computer and keeps their chats there, encrypted. Worth a report:

- anything that lets another user of the computer, or a program without your user's rights, read the chats, the session
  or its token;
- on Windows, a copy of the data folder that opens under another user or on another computer;
- the app sending anything to an address other than the messenger's (the pages are held to a Content-Security-Policy,
  and `OutboundAddressGuardTests` lists every address the code may name);
- a message text, a name or an export file that makes the pages run script or the app write outside its data folder and your
  Downloads;
- a way past the sign-in to a session the user did not open;
- a web site in the user's browser that reads the app's pages or acts in them.

Not a vulnerability:

- a program you run yourself reads what you can read, the data folder and its keys included;
- on Linux and macOS the keys lie in the data folder unprotected. The app makes the folder for its user alone, but a copy of
  it is only as private as it is kept;
- the name, number and photo of an account, which the sign-in page shows, and the chat names in the diagnostics log lie in the
  data folder unencrypted;
- while the browser form of the app runs (`MultiMessengerAnalytics.Web`), “Continue as” on its sign-in page opens a saved
  account to any user of the computer: the README says to run it only where no one else does. The window form has to let in
  its own window alone;
- the Telegram API ID and hash in `src/ConversationProvider.Telegram/telegramSettings.json`. They introduce the app to
  Telegram and are published on purpose; they give no access to any account.
