<h1 align="center">EasyVibrance</h1>

<p align="center"><a href="README.md">English</a> &nbsp;·&nbsp; <strong>한국어</strong> &nbsp;·&nbsp; <a href="README.ja.md">日本語</a> &nbsp;·&nbsp; <a href="README.ru.md">Русский</a></p>

<p align="center">
  <strong>게임마다 원하는 색감으로, 게임을 마치면 원래 화면으로.</strong><br>
  게임 창이 활성화되면 저장한 밝기·대비·감마·채도를 자동으로 적용합니다.
</p>

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip"><img src="https://img.shields.io/badge/Windows_x64-Download_ZIP-7258E8?style=for-the-badge&amp;labelColor=202639" alt="Windows x64 최신 ZIP 다운로드"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest"><img src="https://img.shields.io/github/v/release/hongdol/EasyVibrance?style=for-the-badge&amp;color=57E0C3&amp;labelColor=202639&amp;label=Release" alt="최신 버전과 변경 사항"></a>
</p>

<p align="center">
  <img src="assets/dashboard-ko.png" width="840" alt="EasyVibrance에서 타르코프 야간 프리셋의 색상과 단축키를 설정하는 화면">
</p>

## 바로 시작하기

1. [최신 ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip)을 쓰기 가능한 폴더에 풀고 `EasyVibrance.exe`를 실행하세요.
2. 게임을 고르거나 **게임 추가**에서 실행 파일을 선택하세요.
3. **＋ 프리셋 추가**를 누르고 원하는 항목만 조절하세요. 변경 사항은 자동으로 저장됩니다.

> [!TIP]
> 주간 프리셋을 **복제**해 야간용으로 조정해 보세요. 오른쪽 위에서 프리셋별 단축키를 지정하면 게임 중에도 바로 전환할 수 있습니다.

## 자주 쓰는 기능

| 원하는 작업 | 방법 |
| --- | --- |
| 언어 변경 | 상단 지구본 옆의 언어 이름을 누르고 원하는 언어를 선택한 뒤 **저장**을 누르세요. |
| 순서 바꾸기 | 게임이나 프리셋을 드래그해 원하는 위치에 놓으세요. |
| 모니터별 색상 지정 | **대상 모니터 → 직접 선택**에서 화면별 프리셋을 고르세요. |
| 친구와 공유 | **내보내기**로 코드나 `.evpreset` 파일을 보내세요. 받은 파일은 앱에 끌어다 놓으세요. |
| 트레이로 숨기기 | <kbd>×</kbd> 또는 <kbd>Alt</kbd> + <kbd>F4</kbd>를 누르세요. 트레이 아이콘을 클릭하면 다시 열립니다. |
| 앱 종료 | 트레이 아이콘을 우클릭하고 **종료**를 선택하세요. |

## 알아두면 좋은 점

<details>
<summary><strong>그래픽카드와 HDR 호환성</strong></summary>

Windows x64와 .NET Framework 4.7.2 이상이 필요합니다. 채도 조절은 NVIDIA 또는 AMD Radeon 드라이버가 지원하는 화면에서 사용할 수 있습니다. SDR이 확인되지 않으면 밝기·대비·감마 조정을 보류합니다.

기존 감마 보정을 유지하려면 **채도만** 켜세요. 다른 화면 보정 앱은 먼저 종료하세요. NVIDIA SDR 복제 화면에서 테스트했으며 AMD·확장 화면·HDR 전환은 실기 검증이 남아 있습니다.

</details>

<details>
<summary><strong>설정 저장과 업데이트</strong></summary>

설정은 실행 파일 옆 `profiles.json`에 저장됩니다. 다른 PC로 옮길 때는 이 파일을 함께 복사하세요. 공유 코드에는 단축키와 모니터 설정이 포함되지 않습니다.

상단 버전을 누르면 앱에서 업데이트를 확인하고 설치할 수 있습니다. 자동 업데이트를 켜면 트레이에서 **종료**할 때 검증된 새 버전을 설치합니다. 현재 실행 파일은 코드 서명이 없습니다.

</details>

<details>
<summary><strong>화면 복구와 오류 로그</strong></summary>

작업 관리자에 앱이 두 개 보이면 하나는 화면 복구를 담당합니다. 색상이 돌아오지 않으면 기존 모니터 연결과 SDR 설정을 확인하고 앱을 다시 실행하세요. 복구가 끝나기 전에는 `recovery-v1.json`을 삭제하지 마세요.

<kbd>Win</kbd> + <kbd>R</kbd>을 누르고 아래 경로를 입력하면 `app.log`를 확인할 수 있습니다. 로그는 자동 전송되지 않습니다.

```text
%LOCALAPPDATA%\hongdol\EasyVibrance\logs
```

</details>

<details>
<summary><strong>소스에서 빌드하기</strong></summary>

Windows PowerShell에서 저장소 루트로 이동한 뒤 실행하세요. 검증용 실행 파일은 `out/staging`에 생성됩니다.

```powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Staging
```

</details>

---

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/issues">문제 신고</a> ·
  <a href="notices/Components.md">구성 요소 고지</a>
</p>

<p align="center">
  <a href="https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1">치지직</a> ·
  <a href="https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol">YouTube</a> ·
  <a href="https://discord.com/invite/AJQpqnF7Qp">Discord</a> ·
  <a href="https://github.com/hongdol">홍돌 GitHub</a>
</p>
