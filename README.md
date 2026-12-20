<h1 align="center">EasyVibrance</h1>

<p align="center"><strong>English</strong> &nbsp;·&nbsp; <a href="README.ko.md">한국어</a> &nbsp;·&nbsp; <a href="README.ja.md">日本語</a> &nbsp;·&nbsp; <a href="README.ru.md">Русский</a></p>

<p align="center">
  <strong>Every game, your colors.</strong><br>
  Set brightness, contrast, gamma and saturation per game. Switch away and your desktop colors return.
</p>

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip"><img src="https://img.shields.io/badge/Windows_x64-Download_ZIP-7258E8?style=for-the-badge&amp;labelColor=202639" alt="Download the latest ZIP for Windows x64"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest"><img src="https://img.shields.io/github/v/release/hongdol/EasyVibrance?style=for-the-badge&amp;color=57E0C3&amp;labelColor=202639&amp;label=Release" alt="Latest release and changelog"></a>
</p>

<p align="center">
  <img src="assets/dashboard-en.png" width="840" alt="Night preset and shortcut for Escape from Tarkov in EasyVibrance">
</p>

## Quick start

1. Extract the [latest ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) to a writable folder and run `EasyVibrance.exe`.
2. Select a game or choose **Add game** and locate its executable.
3. Click **＋ Add preset** and adjust only what you need. Changes are saved automatically.

> [!TIP]
> Select your daytime preset and click **Duplicate** to make a night version. Give each a shortcut in the top right to switch while you play.

## Everyday controls

| Action | How to do it |
| --- | --- |
| Change language | Click the language next to the globe, choose **English**, then click **Save**. |
| Reorder | Drag a game or preset to its new position. |
| Use different colors per display | Go to **Target monitor → Select monitors** and choose a preset for each display. |
| Share presets | Use **Export** to share a code or `.evpreset` file. Drop a file onto the app to import it. |
| Hide in the tray | Click <kbd>×</kbd> or <kbd>Alt</kbd> + <kbd>F4</kbd>. Click the tray icon to reopen. |
| Quit | Right-click the tray icon and choose **Quit**. |

## Good to know

<details>
<summary><strong>GPU and HDR compatibility</strong></summary>

Requires Windows x64 and .NET Framework 4.7.2 or later. Saturation depends on NVIDIA or AMD Radeon driver support for your display. Brightness, contrast and gamma adjustments require confirmed SDR mode.

Enable **Saturation** alone to preserve your gamma calibration. Close other color tools first. Testing covered mirrored NVIDIA SDR displays. AMD hardware, extended displays and HDR switching remain unverified.

</details>

<details>
<summary><strong>Settings and updates</strong></summary>

Settings are saved in `profiles.json` next to the executable. Copy it when moving to a new PC. Shared presets omit shortcuts and monitor assignments.

Click the version at the top to check for and install updates. With automatic updates enabled, verified updates install when you choose **Quit** from the tray. The executable is unsigned.

</details>

<details>
<summary><strong>Display recovery and logs</strong></summary>

A second EasyVibrance process in Task Manager handles display recovery. If colors persist, restore your previous display connections and SDR mode, then reopen the app. Keep `recovery-v1.json` until recovery finishes.

Press <kbd>Win</kbd> + <kbd>R</kbd> and enter the path below to find `app.log`. Logs stay on your PC.

```text
%LOCALAPPDATA%\hongdol\EasyVibrance\logs
```

</details>

<details>
<summary><strong>Build from source</strong></summary>

Run these commands in PowerShell from the repository root. The test build goes to `out/staging`.

```powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Staging
```

</details>

---

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/issues">Report an issue</a> ·
  <a href="notices/Components.md">Third-party notices</a>
</p>

<p align="center">
  <a href="https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1">CHZZK</a> ·
  <a href="https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol">YouTube</a> ·
  <a href="https://discord.com/invite/AJQpqnF7Qp">Discord</a> ·
  <a href="https://github.com/hongdol">Hongdol GitHub</a>
</p>
