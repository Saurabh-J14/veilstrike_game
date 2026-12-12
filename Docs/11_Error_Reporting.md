# Automatic error reporting

Every error or crash in the game, on any phone, is recorded and sent to your Firebase project. On your PC, one command turns those reports into a ranked list that points to the exact code to fix.

## What the game sends
`Scripts/Core/ErrorReporter.cs` sends one record per kind of error. The same message from the same code line counts as the same kind, and repeats are counted. Each record holds:

- the message, the stack trace and the code line where it happened
- the scene, the mission, the app version, the device model, the OS and the RAM
- the last 25 log lines before it, which show what the player was doing

No names, accounts or locations are sent, only a random install id. Reports wait in a file on the phone and are sent when it's online.

## One-time setup (after the Remote Config setup in `10_Remote_Config.md`)
1. **Create the database.** In the Firebase console, open **Build → Realtime Database → Create database**. Pick a location close to your players and start in **locked mode**.
2. **Set the rules.** On the **Rules** tab, paste the contents of `Tools/ErrorReports/database.rules.json` and click **Publish**. Phones can then add reports but can't read or change anything.
3. **Refresh the config file.** Download **`google-services.json`** again (Project settings → Your apps), because it now contains the database URL. Replace the copy in `Game/Assets/_Project/Resources/`.
4. **Get an admin key for your PC.** Go to **Project settings → Service accounts → Generate new private key**. Save the file **outside the repo**, e.g. `D:\Keys\veilstrike-firebase.json`. Never commit it.
5. **Install the tool's packages:**
   ```powershell
   pip install google-auth requests
   ```
   ```powershell
   setx VEILSTRIKE_FIREBASE_KEY "D:\Keys\veilstrike-firebase.json"
   ```
   Open a new terminal afterwards, so the variable is picked up.

## Using it
```powershell
python Tools/ErrorReports/error_report.py --since 7
```
- It prints the top 10 errors and writes `Tools/ErrorReports/ErrorReport.md`. Errors are ranked by players affected, then by how often they happened. The file is not committed.
- **To fix them:** open Claude Code and say "fix the errors in ErrorReport.md". Each entry has the file and line, the stack and what the player did just before.
- **After the fix ships:** put the fixed signatures in `Tools/ErrorReports/fixed.txt`, then run:
  ```powershell
  python Tools/ErrorReports/error_report.py --clear-fixed
  ```
  That clears them, so only new problems show up.

### Optional: run it automatically
A scheduled Claude Code task can run this report every morning, fix what it can on a new branch and tell you what it changed. You review and merge as usual: nothing reaches players without your approval.

## Limits
- **A game can't safely change its own code on players' phones.** Google Play doesn't allow it either. Fixes always go through you: report → fix → build → release.
- **Native crashes** (the whole app dying at the engine level) aren't captured here. For those, add Firebase Crashlytics later.
- **Release builds** (IL2CPP) show method names without line numbers. The tool then points to the method inside the file.
