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
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/main/assets/dashboard-en.png?v=1.1.1" width="840" alt="EasyVibrance 1.1.1 showing the Night preset for Escape from Tarkov and its Ctrl + Shift + F8 shortcut">
</p>

<p align="center">
  <a href="TRANSPARENCY.md">Technical transparency and anti-cheat considerations</a>
</p>

## Quick start

EasyVibrance starts in Korean. Click **한국어** next to the globe, then choose **English**. Your choice is applied and saved immediately.

1. Extract the entire [latest ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) to a writable folder and run `EasyVibrance.exe`.
2. Click **Add game**. Search **Running processes** or use **Browse for executable** to select the game’s `.exe`. Leave the name blank to use the automatic name.
3. Adjust the default preset or click **＋ Add preset**. New presets start with all effects off. Moving a slider enables that effect and saves the change automatically.
4. Switch to the game to see your colors. Switch to the desktop or an unregistered app to restore the original colors.

Press **F1** to open Settings and customize app shortcuts. Hover over a control to see its shortcut. In-game preset shortcuts are set separately.

> [!TIP]
> Click **Duplicate** to make a night version of your daytime preset. With at least two presets for the same game, you can switch during play. The default shortcuts run from `Ctrl + Alt + 1` to `Ctrl + Alt + 9`. You can change them in the top right.

## Everyday controls

| Action | How to do it |
| --- | --- |
| Compare with the original | Add a preset with all effects off and switch to it by shortcut. Turning an effect off keeps its saved value. |
| Pause | Turn off **Auto-apply per game** to pause both color adjustments and shortcuts. |
| Reorder | Drag a game or preset to its new position. |
| Set colors per display | The primary monitor is the default. Click the monitor button under **Color settings**, then **Select monitors**. Pick a preset for each display and click **Save**. One shortcut switches the whole combination. |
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
- Close other color tools. HDR skips brightness, contrast and gamma by default.

</details>

<details>
<summary><strong>GPU and HDR compatibility</strong></summary>

Requires Windows x64 and .NET Framework 4.7.2 or later. Saturation depends on NVIDIA or AMD Radeon driver support for your display. Brightness, contrast and gamma work in SDR by default.

In **Target monitor**, enable **HDR compatibility (experimental)** for each HDR display in this preset. Windows must confirm HDR on every mirrored output. Some drivers report matching values without changing the image. If verification fails, the app attempts to restore the original gamma and stops trying for this activation.

Enable **Saturation** alone to preserve your gamma calibration. Testing covered mirrored NVIDIA SDR displays. AMD hardware, extended displays and HDR switching remain unverified.

</details>

<details>
<summary><strong>Settings and updates</strong></summary>

Settings are saved in `profiles.json` next to the executable. Copy it when moving to a new PC. Shared presets omit shortcuts and monitor assignments.

Click the version at the top to browse **What’s new** and check for updates. Automatic updates are on by default. If you only use the tray, **Quit** installs verified updates. If a game or display recovery delays the prompt in the active window, installation waits too.

When the app is active, select **Install and restart** or **Later**. Choosing Later or closing the prompt skips installation on exit for that version. Reopen it from the version button or decide at the next launch. The executable is unsigned.

</details>

<details>
<summary><strong>Display recovery and logs</strong></summary>

A second EasyVibrance process in Task Manager restores the original display settings after a crash. Saved presets stay intact. If colors persist, reconnect the original displays and return to the original SDR or HDR mode. Recovery retries on the next launch. Keep `recovery-v1.json` until recovery finishes.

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
