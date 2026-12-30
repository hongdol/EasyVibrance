# EasyVibrance technical transparency

**English** | [한국어](TRANSPARENCY.ko.md) | [日本語](TRANSPARENCY.ja.md) | [Русский](TRANSPARENCY.ru.md) | [README](README.md)

**Scope** | Windows x64 1.5.2 | [VERSION](VERSION) | [build.ps1](build.ps1)

> **1.4.0** | On a temporary connection failure, the app rechecks the saved ZIP against the SHA-256 obtained during this session. You can view and copy the hash in the app. Release history ships with the app. The new version summary comes from the existing GitHub update response and is displayed as plain text. The GitHub button opens the selected release in your browser. A postponed version is saved as `deferredUpdate` in `profiles.json` and will not install on exit. A matching ZIP SHA-256 verifies file integrity. It does not authenticate the publisher. [ReleaseFeed.cs](src/ReleaseFeed.cs) [UpdatePanel.cs](src/UpdatePanel.cs)

> **1.3.0** | The optional HDR mode uses the same Windows gamma ramp calls on confirmed HDR outputs. It checks the returned values and keeps HDR recovery data separate from SDR. Matching values do not guarantee a visible effect. [Output.cs](src/Output.cs) [Recovery.cs](src/Recovery.cs)

EasyVibrance changes the color output of selected monitors. A preset can make dark scenes easier to see. Players can switch presets during a game, including between day and night settings. The same adjustments affect other content on those monitors.

> **Check the rules for your game before use.** This document describes the developer's implementation. It does not establish approval by a publisher or anti-cheat provider, or guarantee that an account will be free from sanctions.

## How a preset takes effect

1. With auto-apply enabled, the app matches the foreground process **by name** against registered games. Two executables with the same name can match the same profile.
2. Brightness, contrast and gamma use Windows gamma ramps (`GetDeviceGammaRamp`, `SetDeviceGammaRamp`) in SDR. In HDR they require explicit experimental permission for that preset and monitor. Saturation uses NVIDIA NVAPI or AMD ADL where supported. Copying to a different game leaves experimental HDR off.
3. Switching to another registered game selects its profile. Returning to the desktop, switching to an unregistered app or disabling auto-apply triggers restoration of the previous display values. Saved presets remain intact.

[Session.cs](src/Session.cs) | [Output.cs](src/Output.cs) | [DisplayDriver.cs](src/DisplayDriver.cs) | [AmdSaturation.cs](src/AmdSaturation.cs)

## What the app accesses

The Windows manifest requests `asInvoker` with `uiAccess=false`. The app runs with the caller's privileges. The access flags below describe the app’s explicit `OpenProcess` calls. Windows and .NET may make additional calls internally.

| Purpose | Implementation |
| --- | --- |
| Detect focus and process exit | An out-of-process `SetWinEventHook` listens for `EVENT_SYSTEM_FOREGROUND`. Periodic checks use the foreground window and PID. A `SYNCHRONIZE` handle (`0x00100000`) checks process lifetime. The fallback uses .NET `HasExited`. [Session.cs](src/Session.cs) and [Dashboard.cs](src/Dashboard.cs) |
| Select a game and show its icon | The picker lists process names and main window titles in the current session. Where permitted, `PROCESS_QUERY_LIMITED_INFORMATION` (`0x1000`) and `QueryFullProcessImageName` retrieve the executable path. The app reads the file's icon with `ExtractIconEx`. [RunningApps.cs](src/RunningApps.cs) and [ApplicationIcons.cs](src/ApplicationIcons.cs) |
| Identify Tarkov and Arena | For `EscapeFromTarkov` and `EscapeFromTarkovArena`, the app supplies display names and checks the default Battlestate Games path on the system drive if the saved executable is unavailable. [Library.cs](src/Library.cs#L78-L91) |
| Switch presets | With in-game shortcuts enabled and at least two presets, the app registers assigned combinations via `RegisterHotKey` for the active game. It rechecks focus before switching. [Shortcuts.cs](src/Shortcuts.cs) and [Session.cs](src/Session.cs) |
| Optional cursor pacing | Only with `--cursor-pacing`, the app briefly checks pointer visibility and position with `GetCursorInfo` before a hotkey changes NVIDIA saturation. Coordinates are compared in memory. The app never logs or transmits them or moves the pointer. [CursorPacing.cs](src/CursorPacing.cs) |
| Optional switch timing | Only with `--measure-switch`, the app keeps up to 1,024 handler entry times for hotkeys that changed presets in session shared memory. These entries contain no keys or game names. The separate [measurement script](tools/Measure-Game.ps1) saves PresentMon CSV and summary JSON locally. |

The v1.5.2 code does not read or write game memory, inject code, hook game rendering, modify game files, analyze gameplay images or intercept game traffic. It does not simulate player input, automate gameplay or attempt to bypass anti-cheat.

## Local data and crash recovery

- **Profiles.** `profiles.json` and its backups beside the executable can contain game names, executable paths, presets, monitor assignments and shortcuts. Exported codes and `.evpreset` files include game and preset names, values and enabled effects. They omit executable paths, monitor assignments and shortcuts. Check names before sharing. [Sharing.cs](src/Sharing.cs) | [Transfer.cs](src/Transfer.cs)
- Application and recovery wait if the display cannot be identified. Recovery compares saturation and gamma separately and keeps external changes made after the last verified write. Reconnect the original display and return to its SDR or HDR mode to retry. Before applying changes, the app saves originals in `%LOCALAPPDATA%\hongdol\EasyVibrance\recovery-v1.json`. A separate watcher tries to restore them if the app exits unexpectedly. The adjacent `.bin` file tracks the last verified output. The `.external.bak` file preserves the original for the latest conflict. An interrupted write without confirmation or a legacy record falls back to the saved original. Keep recovery files until restoration completes. [Recovery.cs](src/Recovery.cs) / [DisplayReceipt.cs](src/DisplayReceipt.cs) / [Output.cs](src/Output.cs)
- **Diagnostics.** Logs under `%LOCALAPPDATA%\hongdol\EasyVibrance\logs` include versions, timestamps, process and thread IDs, internal events and error traces. Review files before posting them publicly. [AppLog.cs](src/AppLog.cs)

## Network and updates

Automatic updates are on by default and can be disabled in Settings. Manual checks remain available. The updater can enumerate local process names to defer automatic downloads and installation while a registered app is running. It requests the latest release from `api.github.com` over HTTPS and may download a newer ZIP. GitHub receives the app version in the user agent and normal connection metadata such as the IP address. The updater does not upload process lists, profiles or logs.

While a registered app is running or recovery or preset review is pending, manual checks only read release metadata. Automatic downloads and installation wait. The ZIP digest and contents are verified. Choosing Later prevents installation at exit.

Manual version checks work even while a registered app runs in the background. If a newer version is available, close the named app and let display recovery finish before retrying. The `.easyvibrance-update` folder holds installer files. Its presence alone does not pause updates. Allowed ZIP redirect hosts — `release-assets.githubusercontent.com`, `objects.githubusercontent.com`.

[UpdatePanel.cs](src/UpdatePanel.cs) | [ReleaseFeed.cs](src/ReleaseFeed.cs) | [Installer.cs](src/Installer.cs) | [Artwork.cs](src/Artwork.cs)

## Verify v1.5.2

The executable is unsigned. For a published build, compare the ZIP hash below with the SHA-256 on that release. A match confirms integrity only. Inspect source from the same commit as this document. [Releases](https://github.com/hongdol/EasyVibrance/releases)

```powershell
Get-FileHash .\EasyVibrance-win-x64.zip -Algorithm SHA256
```

Windows x64 / Git / PowerShell / .NET Framework 4.7.2+

```powershell
git clone --branch release/1.5.2 --depth 1 https://github.com/hongdol/EasyVibrance.git
Set-Location EasyVibrance
git rev-parse HEAD
.\build.ps1 -Test
.\build.ps1 -Staging
```

[Windows manifest](src/EasyVibrance.manifest) | [Third-party notices](notices/Components.md)
