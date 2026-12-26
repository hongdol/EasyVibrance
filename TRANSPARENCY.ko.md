# EasyVibrance 기술 투명성 안내

[English](TRANSPARENCY.md) | **한국어** | [日本語](TRANSPARENCY.ja.md) | [Русский](TRANSPARENCY.ru.md) | [README](README.ko.md)

**검토 대상** | [Windows x64 v1.1.1](https://github.com/hongdol/EasyVibrance/releases/tag/v1.1.1) | [소스 코드 `5b11033`](https://github.com/hongdol/EasyVibrance/tree/5b11033e830fa3a4e06a9815aa367d03902f4461)

> **1.4.0** | 일시적인 통신 오류가 나면 이번 실행에서 이미 확인한 SHA-256으로 저장된 ZIP을 다시 검증합니다. 앱에서 해시를 펼쳐 보고 복사할 수 있습니다. 변경 내역은 앱에 포함됩니다. 새 버전의 요약은 기존 GitHub 업데이트 응답에서 가져와 일반 텍스트로 표시합니다. GitHub 버튼을 누를 때만 해당 버전의 릴리스 페이지가 열립니다. 미룬 버전은 `profiles.json`의 `deferredUpdate`에 저장하며 종료 시 설치하지 않습니다. ZIP의 SHA-256 일치 여부는 파일 무결성을 확인하며 게시자 신원을 보증하지 않습니다. [ReleaseFeed.cs](src/ReleaseFeed.cs) [UpdatePanel.cs](src/UpdatePanel.cs)

> **1.3.0** | HDR 호환 모드를 켜면 HDR이 확인된 화면에 같은 Windows 감마 램프 API를 사용합니다. 적용 후 값을 다시 읽고 복구 기록은 SDR과 HDR로 구분합니다. 값이 일치해도 화면에 반영되지 않을 수 있습니다. [Output.cs](src/Output.cs) [Recovery.cs](src/Recovery.cs)

EasyVibrance는 선택한 모니터의 색상 출력을 조절합니다. 게임 중에도 주간용과 야간용 프리셋을 전환할 수 있습니다. 밝기나 감마를 높이면 어두운 장면이 더 잘 보일 수 있으며, 같은 모니터에 표시되는 다른 콘텐츠의 색상도 달라집니다.

> **사용 전 해당 게임의 운영 정책을 확인하세요.** 이 문서는 개발자가 구현 방식을 설명한 자료입니다. 게임사나 안티치트 업체의 승인을 뜻하지 않으며, 계정 제재를 받지 않는다고 보장할 수 없습니다.

## 프리셋 적용과 복원

1. 게임별 자동 적용을 켜면 현재 활성 창의 **프로세스 이름**을 등록한 게임과 대조합니다. 서로 다른 실행 파일의 이름이 같으면 같은 프로필이 적용될 수 있습니다.
2. 지정한 모니터에 선택한 프리셋을 적용합니다. 밝기, 대비, 감마는 SDR 모드가 확인된 경우에만 Windows 감마 램프(`GetDeviceGammaRamp`, `SetDeviceGammaRamp`)로 조절합니다. 채도는 해당 디스플레이에서 지원하는 경우 NVIDIA NVAPI의 디지털 바이브런스 또는 AMD ADL의 색상 제어 기능을 사용합니다.
3. 다른 등록 게임으로 전환하면 해당 게임의 프로필을 적용합니다. 바탕화면이나 미등록 앱으로 전환하거나 자동 적용을 끄면 이전 디스플레이 값으로 복원을 시도합니다. 저장된 프리셋은 그대로 유지합니다.

[Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) | [Output.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Output.cs) | [DisplayDriver.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/DisplayDriver.cs) | [AmdSaturation.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/AmdSaturation.cs)

## 프로세스 접근과 단축키

Windows 매니페스트의 설정은 `asInvoker`와 `uiAccess=false`입니다. 앱은 자신을 실행한 프로세스의 권한을 따릅니다. 아래는 앱이 직접 `OpenProcess`를 호출할 때 지정하는 권한입니다. Windows와 .NET 내부 호출까지 모두 열거한 것은 아닙니다.

| 목적 | 동작과 근거 |
| --- | --- |
| 활성 창 전환과 프로세스 종료 확인 | `SetWinEventHook`으로 `EVENT_SYSTEM_FOREGROUND` 알림을 게임 프로세스 밖에서 받고 활성 창과 PID를 주기적으로 확인합니다. `SYNCHRONIZE`(`0x00100000`) 권한으로 프로세스 종료 여부를 확인하며, 핸들을 얻지 못한 경우 .NET의 `HasExited`도 사용합니다. [Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs), [Dashboard.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Dashboard.cs) |
| 게임 선택과 아이콘 표시 | 현재 Windows 세션에서 실행 중인 프로세스 이름과 기본 창 제목을 목록에 표시합니다. 권한이 허용되면 `PROCESS_QUERY_LIMITED_INFORMATION`(`0x1000`)과 `QueryFullProcessImageName`으로 실행 파일 경로를 조회합니다. `ExtractIconEx`로 해당 파일의 아이콘을 읽습니다. [RunningApps.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/RunningApps.cs), [ApplicationIcons.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/ApplicationIcons.cs) |
| 타르코프와 아레나 식별 | `EscapeFromTarkov`와 `EscapeFromTarkovArena`의 표시 이름을 자동으로 채울 수 있습니다. 저장된 실행 파일을 찾을 수 없으면 시스템 드라이브의 Battlestate Games 기본 설치 경로도 확인합니다. [Library.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Library.cs#L78-L91) |
| 게임 중 프리셋 전환 | 게임 중 단축키가 켜져 있고 활성 게임에 프리셋이 두 개 이상이면 `RegisterHotKey`로 지정한 키 조합을 등록합니다. 전환 직전에도 활성 게임을 다시 확인합니다. [Shortcuts.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Shortcuts.cs), [Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) |

1.1.1 코드에는 게임 메모리 읽기나 쓰기, 코드 주입, 게임 렌더링 후킹, 게임 파일 수정, 플레이 화면 분석, 게임 통신 가로채기 기능이 없습니다. 플레이어 입력을 대신 보내거나 게임 플레이를 자동화하지 않으며 안티치트 우회를 시도하지 않습니다.

## 로컬 데이터와 비정상 종료 복구

- **프로필**은 실행 파일 옆의 `profiles.json`과 백업 파일에 저장됩니다. 게임 이름, 실행 파일 경로, 프리셋, 모니터 지정, 단축키가 포함될 수 있습니다. 공유 코드와 `.evpreset`에는 게임과 프리셋 이름, 색상 값, 활성화한 효과가 포함됩니다. 실행 파일 경로, 모니터 지정, 단축키는 제외합니다. 공유 전에 이름을 확인하세요. [Sharing.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Sharing.cs) | [Transfer.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Transfer.cs)
- **복구 기록**에는 모니터 식별 정보와 변경 전의 값이 들어 있습니다. 앱은 화면을 변경하기 전에 `%LOCALAPPDATA%\hongdol\EasyVibrance\recovery-v1.json`에 이 정보를 저장합니다. 별도 프로세스인 `EasyVibrance.exe --watch`가 앱의 종료를 기다렸다가 비정상 종료 시 복원을 시도합니다. 모니터 연결 해제, HDR, 드라이버 오류로 복원이 늦어질 수 있습니다. 파일을 유지하고 모니터를 다시 연결한 뒤 필요한 경우 SDR로 돌아가 앱을 다시 실행하세요. [Recovery.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Recovery.cs)
- **진단 로그**는 `%LOCALAPPDATA%\hongdol\EasyVibrance\logs`에 저장됩니다. 버전, 시각, 프로세스와 스레드 ID, 내부 이벤트, 오류 추적 정보가 포함됩니다. 외부에 공개하기 전에 내용을 확인하세요. [AppLog.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/AppLog.cs)

## 네트워크와 업데이트

자동 업데이트는 기본으로 켜져 있습니다. 환경 설정에서 끈 뒤에도 수동으로 확인할 수 있습니다. 업데이트 확인 전에 프로세스 이름 목록을 조회해 등록한 게임이 실행 중이면 검사를 미룹니다. HTTPS로 `api.github.com`에 최신 릴리스 정보를 요청하고 새 버전이 있으면 ZIP을 내려받을 수 있습니다. GitHub에는 요청 헤더에 포함된 앱 버전과 IP 주소 같은 일반적인 접속 정보가 전달됩니다. 업데이트 과정에서 프로세스 목록, 프로필, 로그를 업로드하지 않습니다.

다운로드한 ZIP의 SHA-256 값을 GitHub가 제공한 값과 비교하고 내용과 버전을 검사합니다. 자동 업데이트는 일반적으로 트레이 메뉴에서 종료할 때 설치됩니다. 앱의 외부 링크를 클릭하면 기본 브라우저로 열립니다.

ZIP을 내려받을 때 리디렉션을 허용하는 호스트는 `release-assets.githubusercontent.com`과 `objects.githubusercontent.com`입니다. 업데이트 파일은 실행 파일 옆의 `.easyvibrance-update` 폴더에 저장됩니다.

[UpdatePanel.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/UpdatePanel.cs) | [ReleaseFeed.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/ReleaseFeed.cs) | [Installer.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Installer.cs) | [Artwork.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Artwork.cs)

## v1.1.1 검증 방법

실행 파일에는 코드 서명이 없습니다. PowerShell에서 `Get-FileHash .\EasyVibrance-win-x64.zip -Algorithm SHA256`을 실행하고 아래 배포 ZIP의 해시와 비교하세요. 일치하면 내려받은 파일이 배포본과 동일함을 확인할 수 있습니다.

```text
4323f68e3783accd4523246e6019830864897839c4eeadaeb26f82536be7f929
```

Windows에서 Git, PowerShell, .NET Framework 4.7.2 이상을 사용합니다. 빌드하기 전에 HEAD가 `5b11033e830fa3a4e06a9815aa367d03902f4461`인지 확인하세요. [build.ps1](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/build.ps1) 스크립트는 NuGet에서 의존성을 내려받고 해시를 검증합니다. 로컬 빌드 결과는 배포 ZIP과 다를 수 있습니다.

```powershell
git clone --branch v1.1.1 --depth 1 https://github.com/hongdol/EasyVibrance.git
Set-Location EasyVibrance
git rev-parse HEAD
.\build.ps1 -Test
.\build.ps1 -Staging
```

[Windows 매니페스트](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/EasyVibrance.manifest) | [구성 요소 고지](notices/Components.md)
