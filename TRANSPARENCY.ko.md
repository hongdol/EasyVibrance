# EasyVibrance 기술 투명성 안내

[English](TRANSPARENCY.md) | **한국어** | [日本語](TRANSPARENCY.ja.md) | [Русский](TRANSPARENCY.ru.md) | [README](README.ko.md)

**검토 대상** | Windows x64 1.5.2 | [VERSION](VERSION) | [build.ps1](build.ps1)

> **1.4.0** | 일시적인 통신 오류가 나면 이번 실행에서 이미 확인한 SHA-256으로 저장된 ZIP을 다시 검증합니다. 앱에서 해시를 펼쳐 보고 복사할 수 있습니다. 변경 내역은 앱에 포함됩니다. 새 버전의 요약은 기존 GitHub 업데이트 응답에서 가져와 일반 텍스트로 표시합니다. GitHub 버튼을 누를 때만 해당 버전의 릴리스 페이지가 열립니다. 미룬 버전은 `profiles.json`의 `deferredUpdate`에 저장하며 종료 시 설치하지 않습니다. ZIP의 SHA-256 일치 여부는 파일 무결성을 확인하며 게시자 신원을 보증하지 않습니다. [ReleaseFeed.cs](src/ReleaseFeed.cs) [UpdatePanel.cs](src/UpdatePanel.cs)

> **1.3.0** | HDR 호환 모드를 켜면 HDR이 확인된 화면에 같은 Windows 감마 램프 API를 사용합니다. 적용 후 값을 다시 읽고 복구 기록은 SDR과 HDR로 구분합니다. 값이 일치해도 화면에 반영되지 않을 수 있습니다. [Output.cs](src/Output.cs) [Recovery.cs](src/Recovery.cs)

EasyVibrance는 선택한 모니터의 색상 출력을 조절합니다. 게임 중에도 주간용과 야간용 프리셋을 전환할 수 있습니다. 밝기나 감마를 높이면 어두운 장면이 더 잘 보일 수 있으며, 같은 모니터에 표시되는 다른 콘텐츠의 색상도 달라집니다.

> **사용 전 해당 게임의 운영 정책을 확인하세요.** 이 문서는 개발자가 구현 방식을 설명한 자료입니다. 게임사나 안티치트 업체의 승인을 뜻하지 않으며, 계정 제재를 받지 않는다고 보장할 수 없습니다.

## 프리셋 적용과 복원

1. 게임별 자동 적용을 켜면 현재 활성 창의 **프로세스 이름**을 등록한 게임과 대조합니다. 서로 다른 실행 파일의 이름이 같으면 같은 프로필이 적용될 수 있습니다.
2. 밝기, 대비, 감마는 SDR에서 Windows 감마 램프(`GetDeviceGammaRamp`, `SetDeviceGammaRamp`)를 사용합니다. HDR에서는 해당 모니터와 프리셋에 실험 옵션을 허용한 경우에만 시도합니다. 채도는 지원하는 화면에서 NVIDIA NVAPI 또는 AMD ADL로 조절합니다. 다른 게임에 복사할 때 HDR 실험 옵션은 꺼집니다.
3. 다른 등록 게임으로 전환하면 해당 게임의 프로필을 적용합니다. 바탕화면이나 미등록 앱으로 전환하거나 자동 적용을 끄면 이전 디스플레이 값으로 복원을 시도합니다. 저장된 프리셋은 그대로 유지합니다.

[Session.cs](src/Session.cs) | [Output.cs](src/Output.cs) | [DisplayDriver.cs](src/DisplayDriver.cs) | [AmdSaturation.cs](src/AmdSaturation.cs)

## 프로세스 접근과 단축키

Windows 매니페스트의 설정은 `asInvoker`와 `uiAccess=false`입니다. 앱은 자신을 실행한 프로세스의 권한을 따릅니다. 아래는 앱이 직접 `OpenProcess`를 호출할 때 지정하는 권한입니다. Windows와 .NET 내부 호출까지 모두 열거한 것은 아닙니다.

| 목적 | 동작과 근거 |
| --- | --- |
| 활성 창 전환과 프로세스 종료 확인 | `SetWinEventHook`으로 `EVENT_SYSTEM_FOREGROUND` 알림을 게임 프로세스 밖에서 받고 활성 창과 PID를 주기적으로 확인합니다. `SYNCHRONIZE`(`0x00100000`) 권한으로 프로세스 종료 여부를 확인하며, 핸들을 얻지 못한 경우 .NET의 `HasExited`도 사용합니다. [Session.cs](src/Session.cs), [Dashboard.cs](src/Dashboard.cs) |
| 게임 선택과 아이콘 표시 | 현재 Windows 세션에서 실행 중인 프로세스 이름과 기본 창 제목을 목록에 표시합니다. 권한이 허용되면 `PROCESS_QUERY_LIMITED_INFORMATION`(`0x1000`)과 `QueryFullProcessImageName`으로 실행 파일 경로를 조회합니다. `ExtractIconEx`로 해당 파일의 아이콘을 읽습니다. [RunningApps.cs](src/RunningApps.cs), [ApplicationIcons.cs](src/ApplicationIcons.cs) |
| 타르코프와 아레나 식별 | `EscapeFromTarkov`와 `EscapeFromTarkovArena`의 표시 이름을 자동으로 채울 수 있습니다. 저장된 실행 파일을 찾을 수 없으면 시스템 드라이브의 Battlestate Games 기본 설치 경로도 확인합니다. [Library.cs](src/Library.cs#L78-L91) |
| 게임 중 프리셋 전환 | 게임 중 단축키가 켜져 있고 활성 게임에 프리셋이 두 개 이상이면 `RegisterHotKey`로 지정한 키 조합을 등록합니다. 전환 직전에도 활성 게임을 다시 확인합니다. [Shortcuts.cs](src/Shortcuts.cs), [Session.cs](src/Session.cs) |
| 선택적 포인터 대기 | `--cursor-pacing`으로 실행한 경우에만 NVIDIA 채도 단축키 전환 전에 `GetCursorInfo`로 포인터 표시 여부와 위치를 잠시 확인합니다. 좌표는 메모리에서만 비교하고 기록하거나 전송하지 않습니다. 앱이 포인터를 이동하지 않습니다. [CursorPacing.cs](src/CursorPacing.cs) |
| 선택적 전환 측정 | `--measure-switch`로 시작한 경우에만 실제 프리셋이 바뀐 단축키의 처리 시작 시각을 세션의 공유 메모리에 최대 1,024개 보관합니다. 키 값과 게임 이름은 기록하지 않습니다. 별도 [측정 도구](tools/Measure-Game.ps1)는 PresentMon CSV와 요약 JSON을 로컬에 저장합니다. |

1.5.2 코드에는 게임 메모리 읽기나 쓰기, 코드 주입, 게임 렌더링 후킹, 게임 파일 수정, 플레이 화면 분석, 게임 통신 가로채기 기능이 없습니다. 플레이어 입력을 대신 보내거나 게임 플레이를 자동화하지 않으며 안티치트 우회를 시도하지 않습니다.

## 로컬 데이터와 비정상 종료 복구

- **프로필**은 실행 파일 옆의 `profiles.json`과 백업 파일에 저장됩니다. 게임 이름, 실행 파일 경로, 프리셋, 모니터 지정, 단축키가 포함될 수 있습니다. 공유 코드와 `.evpreset`에는 게임과 프리셋 이름, 색상 값, 활성화한 효과가 포함됩니다. 실행 파일 경로, 모니터 지정, 단축키는 제외합니다. 공유 전에 이름을 확인하세요. [Sharing.cs](src/Sharing.cs) | [Transfer.cs](src/Transfer.cs)
- 모니터를 식별할 수 없으면 적용과 복구를 보류합니다. 복구 시 채도와 감마를 따로 확인하고, 마지막 확인 후 외부에서 바뀐 값은 유지합니다. 기존 모니터와 SDR 또는 HDR 모드로 돌아와 다시 시도하세요. 원본은 변경 전에 `%LOCALAPPDATA%\hongdol\EasyVibrance\recovery-v1.json`에 저장합니다. 별도의 감시 프로세스가 앱 비정상 종료 시 복구를 시도합니다. 같은 폴더의 `.bin` 파일은 확인한 마지막 출력을 기록하고, `.external.bak`은 가장 최근 외부 변경 충돌의 원본을 보관합니다. 쓰기 중 종료되어 확인값이 없거나 구버전 기록만 있으면 저장된 원본을 기준으로 복구합니다. 복구가 끝날 때까지 기록을 삭제하지 마세요. [Recovery.cs](src/Recovery.cs) / [DisplayReceipt.cs](src/DisplayReceipt.cs) / [Output.cs](src/Output.cs)
- **진단 로그**는 `%LOCALAPPDATA%\hongdol\EasyVibrance\logs`에 저장됩니다. 버전, 시각, 프로세스와 스레드 ID, 내부 이벤트, 오류 추적 정보가 포함됩니다. 외부에 공개하기 전에 내용을 확인하세요. [AppLog.cs](src/AppLog.cs)

## 네트워크와 업데이트

자동 업데이트는 기본으로 켜져 있습니다. 환경 설정에서 끈 뒤에도 수동으로 확인할 수 있습니다. 등록한 앱의 실행 여부를 확인해 자동 다운로드와 설치를 미룹니다. HTTPS로 `api.github.com`에 최신 릴리스 정보를 요청하고 새 버전이 있으면 ZIP을 내려받을 수 있습니다. GitHub에는 요청 헤더에 포함된 앱 버전과 IP 주소 같은 일반적인 접속 정보가 전달됩니다. 업데이트 과정에서 프로세스 목록, 프로필, 로그를 업로드하지 않습니다.

자동 다운로드와 설치는 등록한 앱이 실행 중이거나 복구 또는 프리셋 검토가 남아 있으면 보류됩니다. 수동 확인은 이때 버전 정보만 조회합니다. ZIP의 SHA-256과 내용을 확인합니다. 나중에 설치를 선택하면 종료 시 자동 설치하지 않습니다.

등록한 앱이 백그라운드에서 실행 중이어도 수동으로 최신 버전을 확인할 수 있습니다. 새 버전이 있으면 표시된 앱을 종료하고 화면 복구를 마친 뒤 다시 시도하세요. `.easyvibrance-update`는 설치 작업 폴더입니다. 폴더가 있다는 것만으로 업데이트가 중단되지는 않습니다. ZIP 리디렉션 허용 호스트 — `release-assets.githubusercontent.com`, `objects.githubusercontent.com`.

[UpdatePanel.cs](src/UpdatePanel.cs) | [ReleaseFeed.cs](src/ReleaseFeed.cs) | [Installer.cs](src/Installer.cs) | [Artwork.cs](src/Artwork.cs)

## v1.5.2 검증 방법

실행 파일은 서명되지 않았습니다. 정식 배포 후 해당 릴리스의 SHA-256과 아래 명령으로 확인한 ZIP 해시를 비교하세요. 해시는 파일 무결성을 확인하지만 게시자 신원을 증명하지 않습니다. 소스를 검토할 때는 이 문서와 같은 커밋을 사용하세요. [Releases](https://github.com/hongdol/EasyVibrance/releases)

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

[Windows 매니페스트](src/EasyVibrance.manifest) | [구성 요소 고지](notices/Components.md)
