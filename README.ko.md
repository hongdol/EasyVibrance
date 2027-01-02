<h1 align="center">EasyVibrance</h1>

<p align="center"><a href="https://github.com/hongdol/EasyVibrance/blob/main/README.md">English</a> &nbsp;&nbsp; <strong>한국어</strong> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ja.md">日本語</a> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ru.md">Русский</a></p>

<p align="center">
  <strong>게임마다 원하는 색감으로, 바탕화면은 원래 색감 그대로.</strong><br>
  게임 창이 활성화되면 저장한 밝기, 대비, 감마, 채도를 자동으로 적용합니다.
</p>

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip"><img src="https://img.shields.io/badge/Windows_x64-Download_ZIP-7258E8?style=for-the-badge&amp;labelColor=202639" alt="Windows x64 최신 ZIP 다운로드"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest"><img src="https://img.shields.io/github/v/release/hongdol/EasyVibrance?style=for-the-badge&amp;color=57E0C3&amp;labelColor=202639&amp;label=Release" alt="최신 버전과 변경 사항"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases"><img src="https://img.shields.io/github/downloads/hongdol/EasyVibrance/total?style=for-the-badge&amp;color=78B9FF&amp;labelColor=202639&amp;label=Downloads" alt="전체 릴리스 누적 다운로드 수"></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/dark-ko.png">
    <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/dashboard-ko.png" width="840" alt="EasyVibrance 1.6.0에서 타르코프 야간 프리셋의 색상 설정과 단축키 Ctrl + Shift + F8을 보여 주는 화면">
  </picture>
</p>

<p align="center">
  <a href="TRANSPARENCY.ko.md">기술 투명성 안내와 안티치트 관련 유의 사항</a>
</p>

## 바로 시작하기

Windows x64와 .NET Framework 4.7.2 이상이 필요합니다. 처음 실행하면 게임 목록이 비어 있습니다.

1. **앱 실행** — [최신 ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip)을 문서 폴더처럼 파일을 저장할 수 있는 곳에 모두 풀고, 압축을 푼 폴더에서 `EasyVibrance.exe`를 실행하세요.
2. **게임 등록** — **게임 추가**를 누르고 **실행 중인 프로세스**에서 실제 게임 창을 선택하세요. 예를 들어 타르코프는 런처 대신 `EscapeFromTarkov.exe`를 선택합니다. 게임을 실행하지 않았다면 **실행 파일 찾기**를 쓰세요. 게임 이름은 비워 두고 **게임 추가**를 눌러도 됩니다.
3. **색상 조정** — 게임과 프리셋을 선택하세요. 처음에는 모든 효과가 꺼져 있습니다. 슬라이더를 움직이면 그 효과가 켜지고 값이 자동 저장됩니다. 모니터가 여러 대라면 오른쪽 위 **대상 모니터**에서 게임을 띄울 화면을 확인하세요.
4. **게임에서 확인** — **게임별 자동 적용**을 켜고 게임 창으로 돌아가세요. 게임을 켜 둔 채 `Alt + Tab`으로 바탕화면이나 미등록 앱으로 전환하면 원래 색상으로 돌아옵니다. 게임으로 돌아가면 프리셋이 다시 적용됩니다.

첫 게임을 추가한 후 단축키를 정하고 예시 이미지에서 연습할 수 있습니다. **프리셋 2개 저장**을 누르면 원본 화면과 선명하게(채도 +20)가 만들어지고 원본 화면이 선택됩니다. **건너뛰기**를 누르면 기본 프리셋 하나만 남습니다.

`F1`로 **환경 설정**을 열면 다크 모드를 켜거나 왼쪽 아래 채널 아이콘을 숨길 수 있습니다.

> [!TIP]
> 주간용 프리셋을 선택한 뒤 **복제**를 눌러 야간용을 만드세요. **게임 중 단축키**를 켜고 두 프리셋 옆에 표시된 키로 전환해 보세요. 기본 단축키는 `Ctrl + Alt + 1`부터 `Ctrl + Alt + 9`까지입니다.

## 채도가 같거나 감마가 돌아온다면

- **NVIDIA 채도** — 일부 드라이버에서는 채도 2와 3처럼 인접한 값이 같은 단계로 적용됩니다. 프리셋에는 입력한 값을 그대로 저장합니다. 화면에는 드라이버가 지원하는 가장 가까운 단계를 적용하고 실제 값을 다시 확인합니다.
- NVIDIA 채도 전환과 마우스 이동이 겹칠 때 게임이 끊기면 트레이에서 앱을 종료하고 `EasyVibrance.exe --cursor-pacing`으로 실행하세요. 포인터가 보이면 약 220ms 동안 움직임을 살핍니다. 일찍 멈추면 채도를 더 빨리 바꾸고, 계속 움직이면 최대 400ms까지 기다립니다. 게임이 Windows 포인터를 숨기는 경우에는 대기를 줄입니다. 옵션 없이 다시 실행하면 해제됩니다.
- **표준 화면(SDR)의 감마** — 게임 중 몇 초 만에 감마가 원래대로 돌아오면 보정 프로그램을 확인하세요. DisplayCAL 프로필 로더를 쓴다면 [예외 설정](https://hub.displaycal.net/forums/topic/quick-question-about-profile-loader-exceptions/)에서 해당 게임 실행 파일만 추가하고 회색 옵션으로 게임 실행 중 로더를 일시 중지할 수 있습니다. 예외는 게임을 종료할 때까지 유지됩니다. EasyVibrance는 보정 프로그램의 설정을 자동으로 바꾸지 않습니다.

## HDR이 꺼져 있는데 채도만 바뀐다면

**색상 상태**에서 모니터별 출력 모드와 마지막으로 확인한 적용 개수를 확인하세요. **선택 항목**은 프리셋에 저장한 설정입니다. 보류 중에도 값은 편집할 수 있습니다.

Windows의 **앱의 색 자동 관리**(ACM)는 앱의 색을 모니터에 맞춰 조정합니다. 이때 밝기, 대비, 감마는 기본적으로 적용되지 않습니다.

**색상 상태 → 호환 모드 설정**을 열고 **자동 색 관리 호환 모드 (실험적)**를 켠 뒤 저장하세요. 자동 색 관리가 켜져 있고 개별 식별이 가능한 모니터에서만 사용할 수 있습니다. 모니터와 프리셋별로 저장되며 HDR 설정과 별개입니다.

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/auto-color-ko.png" width="840" alt="자동 색 관리에서 조절 가능한 항목과 호환 모드 설정 화면">
</p>

채도만 조절한다면 설정을 바꿀 필요가 없습니다. 호환 모드에서도 색이 그대로라면 **색이 그대로인가요?**를 펼치세요. Windows 설정을 잠시 바꾸는 이유와 되돌리는 방법이 나옵니다.

실행 중 드라이버에서 곡선을 다시 읽어 확인합니다. 값이 되돌아가면 다른 보정을 덮어쓰지 않고 이번 적용을 중단합니다. 게임을 종료하고 DisplayCAL 등 보정 프로그램의 해당 게임 예외를 확인한 뒤 다시 시작하세요. EasyVibrance는 Windows 색 관리나 보정 프로그램 설정을 바꾸지 않습니다. 읽은 값이 맞더라도 화면에 보이는 효과는 디스플레이에 따라 다를 수 있습니다. 복구가 보류되면 원래 모니터와 색상 모드로 돌아오세요.

## HDR에서 채도만 바뀐다면

HDR은 밝은 곳과 어두운 곳의 차이를 더 세밀하게 표현합니다. HDR을 켜면 EasyVibrance는 기본적으로 **밝기, 대비, 감마** 조정을 건너뜁니다. **채도**는 지원되는 NVIDIA 또는 AMD Radeon 드라이버에서 별도로 적용됩니다. 기존 감마 보정을 유지하려면 채도만 켜 두세요.

앱을 열 때 **HDR이 켜져 있습니다** 안내가 뜨면 상단의 모니터 번호를 확인하세요. **HDR 호환 모드 켜는 방법**을 펼치면 설정 순서가 나옵니다. **확인**은 안내만 닫습니다. Windows HDR과 프리셋은 그대로 유지됩니다.

1. 조정할 게임과 프리셋을 선택하고 오른쪽 위 **대상 모니터**에서 모니터 번호를 누르세요. 기본 단축키는 `Ctrl + M`입니다.
2. **주 모니터**, **모두**, **직접 선택** 중 적용 범위를 고르세요. 어느 화면인지 헷갈리면 **화면 식별**을 누르세요.
3. 원하는 화면의 **HDR 호환 모드 (실험적)** 옵션을 켜고 **저장**하세요. 이 설정은 프리셋과 모니터별로 저장됩니다. 밝기, 대비, 감마 중 바꿀 효과를 켜고 게임에서 확인하세요.

<details>
<summary><strong>HDR 안내, 모니터 설정과 문제 해결</strong></summary>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/hdr-guide-ko.png" width="840" alt="EasyVibrance 1.6.0 — 주 모니터의 HDR 안내와 설정 방법을 펼친 화면">
</p>

안내를 숨기려면 **다시 보지 않기**를 선택하고 **확인**을 누르세요. ×로 닫으면 선택이 저장되지 않습니다. 숨긴 직후 **실행 취소**를 누르거나 **환경 설정 → 화면 안내 다시 표시**를 선택하면 다음 실행부터 다시 볼 수 있습니다.

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/hdr-ko.png" width="840" alt="EasyVibrance 1.6.0의 야간 프리셋에서 주 모니터에만 HDR 호환 모드를 켠 예시">
</p>

- **옵션이 보이지 않아요.** Windows **설정 → 시스템 → 디스플레이**에서 HDR을 켠 화면을 앱에서도 선택하세요. 앱이 모니터를 식별하고 HDR 상태를 확인해야 옵션이 나타납니다. 복제 화면은 모두 HDR로 확인돼야 합니다.
- **값이 일치하는데 화면이 그대로예요.** 드라이버가 요청한 값을 돌려줘도 실제 색상이 달라지지 않을 수 있습니다. 값 확인에 실패하면 원래 감마 복구를 시도하고 이번 적용에서 HDR 조정을 중단합니다.

NVIDIA의 SDR 복제 환경과 HDR·SDR 확장 환경에서 테스트했습니다. 확장 환경에서는 두 화면의 채도와 SDR 화면의 감마 복구를 확인했습니다. AMD 그래픽카드와 HDR 모드 전환은 실기 검증이 남아 있습니다.

</details>

## 업데이트 전에 변경 사항 확인하기

상단의 버전 번호를 누르면 새 버전을 확인합니다. **버전별 변경 내역**에서 버전을 선택하면 이전 변경 사항도 볼 수 있습니다.

- **변경 사항 확인** — 새 버전 알림에서 **주요 변경 사항**의 화살표를 눌러 자세한 설명을 읽으세요. **버전별 내역**에서 이전 버전과 비교한 뒤 **돌아가기**를 누르세요.
- **지금 설치** — **설치 후 다시 시작**을 누르면 설정과 프리셋을 유지한 채 EasyVibrance가 다시 시작됩니다.
- **나중에 설치** — **나중에**를 누르거나 알림을 닫으면 앱을 종료해도 해당 버전은 설치되지 않습니다. 상단 버전 번호를 눌러 다시 열거나 다음 실행 때 결정하세요. HDR 안내도 있다면 대상 모니터 옆에 **설정 방법** 버튼이 남습니다.

<details>
<summary><strong>업데이트 화면, 트레이 동작과 파일 검증</strong></summary>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/updates-ko.png" width="840" alt="EasyVibrance 1.6.0 — 최신 버전 확인 결과와 버전별 변경 내역 목록">
</p>

아래는 1.6.0의 업데이트 알림입니다. **1.6.1은 설명을 위한 예시입니다.**

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/ready-ko.png" width="840" alt="EasyVibrance 1.6.0 — 업데이트 알림 예시에서 주요 변경 사항, 나중에, 설치 후 다시 시작 버튼이 보이는 화면">
</p>

- 자동 업데이트는 기본으로 켜져 있습니다. 등록한 앱이 백그라운드에서 실행 중이어도 수동으로 최신 버전을 확인할 수 있습니다. 새 버전이 있으면 표시된 앱을 종료하고 화면 복구를 마친 뒤 다시 시도하세요. `.easyvibrance-update`는 설치 작업 폴더입니다. 폴더가 있다는 것만으로 업데이트가 중단되지는 않습니다.
- 트레이에서만 사용하면 알림 창을 띄우지 않습니다. 설치를 미루지 않았다면 트레이 메뉴에서 **종료**를 선택할 때 검증된 업데이트가 설치됩니다. 메인 창의 ×는 트레이로 숨기기만 합니다.
- **검증 정보**에서 내려받은 설치 파일의 확인값(SHA-256)을 확인할 수 있습니다. 실행 파일에는 디지털 서명이 없습니다. 검증에 실패하면 설치하지 않고 기존 버전과 프리셋을 유지합니다. **다시 시도**를 눌러 재확인하세요.

</details>

## 자주 쓰는 기능

| 원하는 작업 | 방법 |
| --- | --- |
| 단축키 확인 및 변경 | 버튼에 마우스를 올리면 단축키가 보입니다. 앱 단축키는 `F1`로 **환경 설정**을 열어 변경하세요. 선택한 프리셋의 전환 키는 오른쪽 위 단축키 버튼이나 `Ctrl + K`로 지정하세요. |
| 언어 변경 | 상단 지구본 옆의 언어 이름을 누르고 원하는 언어를 선택하세요. 바로 적용되고 자동으로 저장됩니다. |
| 원본과 비교 | **프리셋 추가**로 만든 프리셋은 모든 효과가 꺼져 있습니다. 이 프리셋으로 전환해 원본과 비교하세요. 효과를 꺼도 입력한 값은 유지됩니다. |
| 적용 일시 중지 | **게임별 자동 적용**을 끄면 색상 적용과 게임 중 프리셋 전환이 함께 멈춥니다. |
| 순서 바꾸기 | 게임이나 프리셋을 원하는 위치로 드래그하세요. |
| 모니터별 색상 지정 | 기본 대상은 주 모니터입니다. **색상 조정** 위의 모니터 버튼 → **직접 선택**에서 화면별 프리셋을 고르고 **저장**하세요. 단축키로 화면별 조합을 한 번에 바꿀 수 있습니다. |
| 다른 게임에 복사 | 프리셋을 선택하고 **복제** → **복사할 게임**에서 대상을 고른 뒤 **복사**를 누르세요. 모니터별로 연결된 색상 프리셋도 함께 복사됩니다. |
| 프리셋 공유 | **내보내기**로 코드나 `.evpreset` 파일을 보내세요. 받은 파일은 앱에 끌어다 놓으세요. |
| 공유 코드 사용 | **가져오기** → 코드 붙여넣기 → **코드 확인** 후 대상 게임을 선택하세요. |
| 트레이로 숨기기 | <kbd>×</kbd> 또는 <kbd>Alt</kbd> + <kbd>F4</kbd>를 누르세요. 트레이 아이콘을 클릭하면 다시 열립니다. |
| 앱 종료 | 트레이 아이콘을 우클릭하고 **종료**를 선택하세요. |

## 알아두면 좋은 점

<details>
<summary><strong>게임에 색상이 적용되지 않아요</strong></summary>

- 등록한 `.exe`가 실제 게임 창을 띄우는지 확인하고 게임 창을 활성화하세요.
- **게임별 자동 적용**과 원하는 효과를 켜세요. 단축키로 전환하려면 **게임 중 단축키**도 켜세요.
- 대상 모니터를 확인하세요. Windows에서 복제한 화면은 하나로 제어합니다. 개별 조정하려면 **확장** 모드를 사용하세요.
- 다른 색상 보정 앱을 종료하세요.

</details>

<details>
<summary><strong>설정 백업과 다른 PC로 옮기기</strong></summary>

설정은 실행 파일 옆 `profiles.json`에 저장됩니다. 다른 PC로 옮길 때는 이 파일을 함께 복사하세요. 공유 코드에는 단축키와 모니터 설정이 포함되지 않습니다.

</details>

<details>
<summary><strong>화면 복구와 오류 로그</strong></summary>

작업 관리자에 앱이 두 개 보이면 하나는 복구용입니다. 앱이 비정상 종료되면 저장한 프리셋을 건드리지 않고 화면 복구를 시도합니다. 모니터를 식별할 수 없으면 적용과 복구를 보류합니다. 복구 시 채도와 감마를 따로 확인하고, 마지막 확인 후 외부에서 바뀐 값은 유지합니다. 기존 모니터와 SDR 또는 HDR 모드로 돌아와 다시 시도하세요. 복구 중에는 `recovery-v1.json`과 함께 생성된 파일을 삭제하지 마세요.

<kbd>Win</kbd> + <kbd>R</kbd>을 누르고 아래 경로를 입력하면 `app.log`를 확인할 수 있습니다. 로그는 자동 전송되지 않습니다.

```text
%LOCALAPPDATA%\hongdol\EasyVibrance\logs
```

</details>

<details>
<summary><strong>소스에서 빌드하기</strong></summary>

저장소 루트에서 Windows PowerShell로 실행하세요. `-Test`와 `-Preview`의 결과물은 `out/tests`에, `-Staging`으로 빌드한 앱은 `out/staging`에 생성됩니다.

```powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Staging
```

</details>

---

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/issues">문제 신고</a> &nbsp;&nbsp;
  <a href="notices/Components.md">구성 요소 고지</a>
</p>

<p align="center">
  <a href="https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1">치지직</a> &nbsp;&nbsp;
  <a href="https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol">YouTube</a> &nbsp;&nbsp;
  <a href="https://discord.com/invite/AJQpqnF7Qp">Discord</a> &nbsp;&nbsp;
  <a href="https://github.com/hongdol">홍돌 GitHub</a>
</p>
