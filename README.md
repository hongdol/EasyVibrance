<h1 align="center">EasyVibrance</h1>

<p align="center"><strong>English</strong> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ko.md">한국어</a> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ja.md">日本語</a> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ru.md">Русский</a></p>

<p align="center">
  <strong>Every game, your colors.</strong><br>
  Set brightness, contrast, gamma and saturation per game. Switch away and your desktop colors return.
</p>

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip"><img src="https://img.shields.io/badge/Windows_x64-Download_ZIP-7258E8?style=for-the-badge&amp;labelColor=202639" alt="Download the latest ZIP for Windows x64"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest"><img src="https://img.shields.io/github/v/release/hongdol/EasyVibrance?style=for-the-badge&amp;color=57E0C3&amp;labelColor=202639&amp;label=Release" alt="Latest release and changelog"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases"><img src="https://img.shields.io/github/downloads/hongdol/EasyVibrance/total?style=for-the-badge&amp;color=78B9FF&amp;labelColor=202639&amp;label=Downloads" alt="Total downloads across all releases"></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/dark-en.png">
    <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/dashboard-en.png" width="840" alt="EasyVibrance 1.6.0 showing the Night preset for Escape from Tarkov and its Ctrl + Shift + F8 shortcut">
  </picture>
</p>

<p align="center">
  <a href="TRANSPARENCY.md">Technical transparency and anti-cheat considerations</a>
</p>

## Quick start

Requires Windows x64 and .NET Framework 4.7.2 or later. The game list is empty on first launch.

1. **Run the app.** Extract the entire [latest ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) into a writable folder such as Documents. Run `EasyVibrance.exe` from the extracted folder. To switch from Korean, click **한국어** next to the globe and choose **English**. The app remembers your choice.
2. **Add a game.** Click **Add game** and find the game in **Running processes**. For Tarkov, choose `EscapeFromTarkov.exe` instead of the launcher. If the game is closed, use **Browse for executable**. Leave the name blank to use the automatic name, then click **Add game**.
3. **Adjust the colors.** Select a game and a preset. All effects start off. Moving a slider turns on that effect and saves the value automatically. If you have several displays, check **Target monitor** above the color sliders.
4. **Check in game.** Turn on **Auto-apply per game** and switch to the game window. Use `Alt + Tab` to switch to the desktop or an unregistered app. Your original colors return. Switch back to the game to reapply the preset.

After adding your first game, choose shortcuts and try them on the sample image. **Save both presets** creates Original colors and Vivid (saturation +20) with Original colors selected. **Skip** keeps only the default preset.

Press `F1` to open **Settings**. You can enable dark mode or hide the channel icons at the bottom left.

> [!TIP]
> Select your daytime preset and click **Duplicate** to make a night version. Turn on **In-game shortcuts** and switch between them using the keys beside each preset. The defaults run from `Ctrl + Alt + 1` to `Ctrl + Alt + 9`.

## If two saturation levels look the same or gamma reverts

- **NVIDIA saturation** — Some drivers map adjacent values such as 2 and 3 to the same level. EasyVibrance saves the value you chose, applies the nearest supported level and verifies the result.
- If a game stutters when you move the pointer and switch NVIDIA saturation, exit the tray app and run `EasyVibrance.exe --cursor-pacing`. With the pointer visible, the app watches for movement for up to 220 ms. It can apply the change sooner if a gesture ends early. Continued movement can extend the wait to 400 ms. If the game hides the Windows pointer, the app can start the change sooner. Restart normally to turn it off.
- **SDR gamma** — If gamma reverts after a few seconds, check your calibration software. With DisplayCAL Profile Loader, you can [add an exception](https://hub.displaycal.net/forums/topic/quick-question-about-profile-loader-exceptions/) for the game executable. The gray option pauses calibration loading while the game runs, including when you switch away. EasyVibrance leaves your calibration software settings untouched.

## If only saturation changes with HDR off

Open **Color status** to see the output mode and last verified count for each monitor. **Selected** counts settings in your preset. Paused controls remain editable.

Windows can match app colors to your display automatically. With **Automatically manage color for apps** (ACM) enabled, brightness, contrast and gamma are paused by default.

Open **Color status → Set up compatibility**. Turn on **Auto color compatibility (experimental)** and save. This requires one identifiable display with auto color management active. The choice is saved per display and preset, independently of HDR.

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/auto-color-en.png" width="840" alt="Available controls and compatibility settings with Windows auto color management">
</p>

For saturation alone, no changes are needed. If compatibility mode doesn’t help, expand **Colors unchanged?** to see why you might temporarily change a Windows setting and when to turn it back on.

EasyVibrance reads the curve back and stops adjusting it for the session if another calibration takes over. Exit the game, check its exception in DisplayCAL or your calibration software, and relaunch. EasyVibrance does not change those settings. Check the visible result on your display. If recovery is pending, reconnect the original display in the same color mode.

## If only saturation changes in HDR

With Windows HDR on, EasyVibrance skips **brightness, contrast and gamma** by default. **Saturation** works separately on displays supported by NVIDIA or AMD Radeon drivers. To preserve your gamma calibration, enable saturation alone.

If you see **HDR is on** when you open the app, check the monitor number at the top. Expand **How to enable HDR compatibility** for instructions. **OK** closes the guide without changing Windows HDR or your preset.

1. Select the game and preset. Click the monitor number under **Target monitor** above the color sliders or use the default shortcut `Ctrl + M`.
2. Choose **Primary**, **All monitors** or **Select monitors**. Click **Identify** to see each display’s number.
3. Turn on **HDR compatibility (experimental)** for the intended display and click **Save**. This setting is specific to the preset and display. Enable the effects you want to try and check the result in game.

<details>
<summary><strong>HDR guide, monitor settings and troubleshooting</strong></summary>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/hdr-guide-en.png" width="840" alt="EasyVibrance 1.6.0 — HDR guide for the primary monitor with setup instructions expanded">
</p>

To hide the guide, select **Don’t show again** and click **OK**. Closing the dialog with × leaves the preference unchanged. Click **Undo** immediately or use **Settings → Show display tips again** to restore the guide for the next launch.

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/hdr-en.png" width="840" alt="EasyVibrance 1.6.0 with HDR compatibility enabled only on the primary display for the Night preset">
</p>

- **The option is missing.** In Windows, open **Settings → System → Display** and check that HDR is on for that display. Select it in EasyVibrance. The app must be able to identify the display and confirm HDR. With mirrored displays, Windows must report HDR on every output.
- **The values match but the picture looks the same.** A driver can report the requested values without changing the image. If verification fails, EasyVibrance tries to restore the original gamma and stops adjusting HDR for this activation.

Testing covered mirrored NVIDIA SDR displays and an extended NVIDIA HDR/SDR pair. The extended setup verified saturation on both displays and gamma restoration on the SDR display. AMD hardware and HDR mode switching still need hardware testing.

</details>

## Review changes before updating

Click the version number at the top to check for updates. Select a version under **What’s new** to read earlier changes.

- **Review the changes.** Expand any item with an arrow under **What’s changing**. Open **Version history** to compare releases, then click **Back**.
- **Install now.** Choose **Install and restart** to restart EasyVibrance with your settings and presets intact.
- **Decide later.** Choose **Later** or close the prompt to skip installation on exit for that version. Click the version number to reopen it or decide next time you launch the app. If an HDR tip is pending, **Show guide** stays available beside the target monitor.

<details>
<summary><strong>Update screens, tray behavior and file verification</strong></summary>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/updates-en.png" width="840" alt="EasyVibrance 1.6.0 — Update status and the version selector under What’s new">
</p>

The next screenshot shows an update prompt in 1.6.0. **Version 1.6.1 is an example only.**

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/ready-en.png" width="840" alt="EasyVibrance 1.6.0 — Sample update prompt with expandable changes, Later and Install and restart">
</p>

- Automatic updates are on by default. Manual version checks work even while a registered app runs in the background. If a newer version is available, close the named app and let display recovery finish before retrying. The `.easyvibrance-update` folder holds installer files. Its presence alone does not pause updates.
- When you only use the tray, no prompt opens. Choosing **Quit** from the tray installs a verified update unless you postponed it. The main window’s × only hides the app.
- Click **Verification details** to see the downloaded file’s SHA-256 checksum. The executable is unsigned. If verification fails, the app keeps your current version and presets. Click **Try again** to repeat the check.

</details>

## Everyday controls

| Action | How to do it |
| --- | --- |
| Find or change shortcuts | Hover over a button to see its shortcut. Press `F1` to edit app shortcuts in **Settings**. For the selected preset, click the shortcut at the top right or press `Ctrl + K`. |
| Compare with the original | Click **Add preset** to create a preset with all effects off. Switch to it to see the original colors. Turning an effect off keeps its saved value. |
| Pause | Turn off **Auto-apply per game** to pause color adjustments and in-game preset shortcuts. |
| Reorder | Drag a game or preset to its new position. |
| Set colors per display | The primary monitor is the default. Click the monitor button above **Color settings**, then **Select monitors**. Pick a preset for each display and click **Save**. One shortcut switches the whole combination. |
| Copy to another game | Select a preset, click **Duplicate**, choose a **Destination game**, then click **Copy**. Linked monitor color presets are copied too. |
| Share presets | Use **Export** to share a code or `.evpreset` file. Drop a received file onto the app. |
| Use a code | Click **Import**, paste the code, click **Check code** and select the destination game. |
| Hide in the tray | Click <kbd>×</kbd> or <kbd>Alt</kbd> + <kbd>F4</kbd>. Click the tray icon to reopen. |
| Quit | Right-click the tray icon and choose **Quit**. |

## Good to know

<details>
<summary><strong>Why aren’t my colors changing in game?</strong></summary>

- Check that the registered `.exe` opens the game window, then bring that window to the foreground.
- Turn on **Auto-apply per game** and the effects you want. To switch presets with the keyboard, enable **In-game shortcuts** too.
- Check the target monitor. Windows treats mirrored displays as one. Use **Extend** to adjust them separately.
- Close other color tools.

</details>

<details>
<summary><strong>Back up settings or move to another PC</strong></summary>

Settings are saved in `profiles.json` next to the executable. Copy it when moving to a new PC. Shared presets omit shortcuts and monitor assignments.

</details>

<details>
<summary><strong>Display recovery and logs</strong></summary>

A second EasyVibrance process in Task Manager handles recovery after a crash without editing saved presets. Application and recovery wait if the display cannot be identified. Recovery compares saturation and gamma separately and keeps external changes made after the last verified write. Reconnect the original display and return to its SDR or HDR mode to retry. Keep `recovery-v1.json` and its companion files until recovery completes.

Press <kbd>Win</kbd> + <kbd>R</kbd> and enter the path below to find `app.log`. Logs stay on your PC.

```text
%LOCALAPPDATA%\hongdol\EasyVibrance\logs
```

</details>

<details>
<summary><strong>Build from source</strong></summary>

Run these commands in Windows PowerShell from the repository root. `-Test` and `-Preview` write to `out/tests`. `-Staging` builds the app in `out/staging`.

```powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Staging
```

</details>

---

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/issues">Report an issue</a> &nbsp;&nbsp;
  <a href="notices/Components.md">Third-party notices</a>
</p>

<p align="center">
  <a href="https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1">CHZZK</a> &nbsp;&nbsp;
  <a href="https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol">YouTube</a> &nbsp;&nbsp;
  <a href="https://discord.com/invite/AJQpqnF7Qp">Discord</a> &nbsp;&nbsp;
  <a href="https://github.com/hongdol">Hongdol GitHub</a>
</p>
