# EasyVibrance technical transparency

**English** | [한국어](TRANSPARENCY.ko.md) | [日本語](TRANSPARENCY.ja.md) | [Русский](TRANSPARENCY.ru.md) | [README](README.md)

**Scope** | [Windows x64 v1.1.1](https://github.com/hongdol/EasyVibrance/releases/tag/v1.1.1) | [Source at `5b11033`](https://github.com/hongdol/EasyVibrance/tree/5b11033e830fa3a4e06a9815aa367d03902f4461)

> **1.4.0** | On a temporary connection failure, the app rechecks the saved ZIP against the SHA-256 obtained during this session. You can view and copy the hash in the app. Release history ships with the app. The new version summary comes from the existing GitHub update response and is displayed as plain text. The GitHub button opens the selected release in your browser. A postponed version is saved as `deferredUpdate` in `profiles.json` and will not install on exit. A matching ZIP SHA-256 verifies file integrity. It does not authenticate the publisher. [ReleaseFeed.cs](src/ReleaseFeed.cs) [UpdatePanel.cs](src/UpdatePanel.cs)

> **1.3.0** | The optional HDR mode uses the same Windows gamma ramp calls on confirmed HDR outputs. It checks the returned values and keeps HDR recovery data separate from SDR. Matching values do not guarantee a visible effect. [Output.cs](src/Output.cs) [Recovery.cs](src/Recovery.cs)

EasyVibrance changes the color output of selected monitors. A preset can make dark scenes easier to see. Players can switch presets during a game, including between day and night settings. The same adjustments affect other content on those monitors.

> **Check the rules for your game before use.** This document describes the developer's implementation. It does not establish approval by a publisher or anti-cheat provider, or guarantee that an account will be free from sanctions.

## How a preset takes effect

1. With auto-apply enabled, the app matches the foreground process **by name** against registered games. Two executables with the same name can match the same profile.
2. The app applies the selected preset to the configured monitors. In confirmed SDR mode, brightness, contrast and gamma use Windows gamma ramps (`GetDeviceGammaRamp` and `SetDeviceGammaRamp`). Saturation uses NVIDIA Digital Vibrance through NVAPI or AMD ADL color controls where supported.
3. Switching to another registered game selects its profile. Returning to the desktop, switching to an unregistered app or disabling auto-apply triggers restoration of the previous display values. Saved presets remain intact.

[Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) | [Output.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Output.cs) | [DisplayDriver.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/DisplayDriver.cs) | [AmdSaturation.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/AmdSaturation.cs)

## What the app accesses

The Windows manifest requests `asInvoker` with `uiAccess=false`. The app runs with the caller's privileges. The access flags below describe the app’s explicit `OpenProcess` calls. Windows and .NET may make additional calls internally.

| Purpose | Implementation |
| --- | --- |
| Detect focus and process exit | An out-of-process `SetWinEventHook` listens for `EVENT_SYSTEM_FOREGROUND`. Periodic checks use the foreground window and PID. A `SYNCHRONIZE` handle (`0x00100000`) checks process lifetime. The fallback uses .NET `HasExited`. [Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) and [Dashboard.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Dashboard.cs) |
| Select a game and show its icon | The picker lists process names and main window titles in the current session. Where permitted, `PROCESS_QUERY_LIMITED_INFORMATION` (`0x1000`) and `QueryFullProcessImageName` retrieve the executable path. The app reads the file's icon with `ExtractIconEx`. [RunningApps.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/RunningApps.cs) and [ApplicationIcons.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/ApplicationIcons.cs) |
| Identify Tarkov and Arena | For `EscapeFromTarkov` and `EscapeFromTarkovArena`, the app supplies display names and checks the default Battlestate Games path on the system drive if the saved executable is unavailable. [Library.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Library.cs#L78-L91) |
| Switch presets | With in-game shortcuts enabled and at least two presets, the app registers assigned combinations via `RegisterHotKey` for the active game. It rechecks focus before switching. [Shortcuts.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Shortcuts.cs) and [Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) |

The v1.1.1 code does not read or write game memory, inject code, hook game rendering, modify game files, analyze gameplay images or intercept game traffic. It does not simulate player input, automate gameplay or attempt to bypass anti-cheat.

## Local data and crash recovery

- **Profiles.** `profiles.json` and its backups beside the executable can contain game names, executable paths, presets, monitor assignments and shortcuts. Exported codes and `.evpreset` files include game and preset names, values and enabled effects. They omit executable paths, monitor assignments and shortcuts. Check names before sharing. [Sharing.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Sharing.cs) | [Transfer.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Transfer.cs)
- **Recovery.** Before changing a display, the app records original values and monitor identification in `%LOCALAPPDATA%\hongdol\EasyVibrance\recovery-v1.json`. A second `EasyVibrance.exe --watch` process waits for the app to exit and attempts recovery after a crash. Disconnected monitors, HDR or driver failures can delay recovery. Keep the file, reconnect the display, restore SDR if applicable and restart EasyVibrance to retry. [Recovery.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Recovery.cs)
- **Diagnostics.** Logs under `%LOCALAPPDATA%\hongdol\EasyVibrance\logs` include versions, timestamps, process and thread IDs, internal events and error traces. Review files before posting them publicly. [AppLog.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/AppLog.cs)

## Network and updates

Automatic updates are on by default and can be disabled in Settings. Manual checks remain available. Before a check, the updater can enumerate process names to defer updates while a registered game is running. It requests the latest release from `api.github.com` over HTTPS and may download a newer ZIP. GitHub receives the app version in the user agent and normal connection metadata such as the IP address. The updater does not upload process lists, profiles or logs.

The updater checks the ZIP against GitHub's SHA-256 digest and validates its contents and version. A staged automatic update normally installs when you quit from the tray. External links open in the default browser when clicked.

For ZIP downloads, the only permitted redirect hosts are `release-assets.githubusercontent.com` and `objects.githubusercontent.com`. The updater stores the download under `.easyvibrance-update` beside the executable.

[UpdatePanel.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/UpdatePanel.cs) | [ReleaseFeed.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/ReleaseFeed.cs) | [Installer.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Installer.cs) | [Artwork.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Artwork.cs)

## Verify v1.1.1

The executable is unsigned. In PowerShell, compare the result of `Get-FileHash .\EasyVibrance-win-x64.zip -Algorithm SHA256` with the published ZIP digest below. A match confirms the downloaded bytes only.

```text
4323f68e3783accd4523246e6019830864897839c4eeadaeb26f82536be7f929
```

To inspect and build on Windows, use Git and PowerShell with .NET Framework 4.7.2 or later. Confirm that HEAD is `5b11033e830fa3a4e06a9815aa367d03902f4461` before running the build. [build.ps1](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/build.ps1) downloads dependencies from NuGet and checks their hashes. A local build can differ from the published archive.

```powershell
git clone --branch v1.1.1 --depth 1 https://github.com/hongdol/EasyVibrance.git
Set-Location EasyVibrance
git rev-parse HEAD
.\build.ps1 -Test
.\build.ps1 -Staging
```

[Windows manifest](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/EasyVibrance.manifest) | [Third-party notices](notices/Components.md)
