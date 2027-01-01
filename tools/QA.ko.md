# EasyVibrance Windows 출시 전 점검

## 버전 결정과 릴리스 브랜치

- 기존 설정과 공유 형식의 호환성을 유지하는 오류 수정은 PATCH, 기능 추가는 MINOR, 호환성을 깨는 변경은 MAJOR를 올린다. 상위 숫자를 올릴 때 하위 숫자는 0으로 초기화한다.
- `1.1.0`은 기존 프로필을 그대로 읽으면서 실행 중인 프로세스 선택 기능을 추가한 MINOR 버전이다. 루트의 `VERSION`에는 `1.1.0`처럼 접두사 없이 기록한다. Windows 파일 버전에는 마지막에 `.0`을 붙인다.
- `release/X.Y.Z`에서 변경을 모으고 `.github/release-notes/vX.Y.Z.json`에 네 언어로 변경 사항을 기록한다. 검증과 승인 후 PR을 통해 `main`에 병합한다.
- 배포 승인을 받은 뒤 병합된 커밋에 `vX.Y.Z` 태그를 붙인다. 태그를 푸시하면 공개 릴리스가 만들어진다. 이미 배포된 태그는 변경하지 않는다.

## 자동 검사와 패키지

저장소 루트에서 PowerShell 7로 실행한다. 검증에는 버전 태그가 필요 없다.

```powershell
./build.ps1 -Test -Preview
./tools/Measure-Background.ps1 -SelfTest
./tools/Measure-Game.ps1 -SelfTest
./build.ps1 -Staging -VerifyUpdate
./out/tests/Checks.exe feed
```

- `-Test`는 임시 프로필, 가상 화면과 단축키로 회귀를 검사한다. `-Preview`는 4개 표시 언어, 항목별 스위치, 여섯 행 표시, 스크롤 및 커스텀 트레이 메뉴를 확인한다. 두 옵션을 함께 쓰면 한 번 컴파일한다. 화면 캡처는 로컬 `out/tests`에 저장하고 브랜치 CI에서는 예시 데이터로 만든 `game-picker-preview`를 14일 보관한다.
- Windows 빌드 후 전용 커밋, 창을 숨긴 뒤의 메모리, 모의 게임 실행을 서로 다른 러너에서 병렬 측정한다. 작업 요약에서 각 측정값을 확인한다. 상세 비교 기준은 [성능 측정](Performance.ko.md)을 참고한다.
- 브랜치 검증이 끝나면 `EasyVibrance-X.Y.Z-win-x64-preview.zip`을 내려받는다. 중간 파일인 `candidate-*`와 `probes-*`는 검증용이다. 1일 후 만료되면 전체 워크플로를 다시 실행한다.
- `-VerifyUpdate`는 임시 폴더에 이전 버전 역할을 하는 테스트 프로그램을 만들고 실제 Windows 프로세스로 설치, 시작 검사 실패, 다운로드 후 변조, 파일 교체 직후 중단, 새 버전 재시작을 시험한다. 모의 GitHub 응답과 실제 빌드 ZIP을 사용한다. 다섯 시나리오 모두 원래 프로필 해시가 같아야 한다.
- `feed`는 익명으로 정식 릴리스를 확인한다. 비공개 저장소나 공개 정식 버전이 없는 경우 404가 정상이다. 최신 버전이 더 높으면 테스트 폴더에만 다운로드한다. 공개 후에는 설치본의 버전 버튼으로 현재 버전 비교도 확인한다.
- 태그 워크플로는 ZIP을 초안에 올리고 GitHub의 SHA-256과 빌드 파일을 대조한 뒤 게시한다. 수동 워크플로는 게시를 건너뛴다.

## 첫 실행과 게임 추가

- 설정 파일이 없는 별도 폴더에서 실행한다. 빈 화면에서 언어를 바꾸고 다시 실행한 뒤에도 게임이 추가되지 않아야 한다. 기존 프로필은 별도 복사본으로 확인한다.
- 게임을 띄운 뒤 **게임 추가 → 실행 중인 프로세스**에서 창 제목과 실행 파일 이름으로 각각 검색한다. 목록을 연 상태로 게임을 종료하거나 다시 실행한 뒤 **새로 고침**을 확인한다.
- 이름을 비워 저장하고 자동으로 정해진 이름과 첫 프리셋을 확인한다. 같은 프로세스의 중복 등록을 시도한 뒤 마지막 게임을 삭제하고 다시 시작한다.
- **실행 파일 찾기**에서 Windows의 **내 PC**를 열어 보조 드라이브의 게임을 선택한다. 취소해도 입력 중인 이름이 유지되어야 한다. 프리셋 파일 열기와 저장, 덮어쓰기 취소도 확인한다.
- 네 언어로 긴 이름과 경로, 두 대 이상의 모니터를 확인한다. 100%, 150%, 200% 배율에서 테두리, 자동 줄바꿈, 말줄임 시 전체 내용 표시, 대화 상자 스크롤과 저장 버튼을 점검한다.

## 출력별 읽기 검사와 NVIDIA SDR 복구 시험

게임과 다른 화면 보정 도구를 종료하고 원본 상태를 확인한다. `inspect` 이외의 명령은 출력값을 잠깐 바꾼다. 감마 테스트는 초기 RGB 테이블이 중립일 때만 실행한다. 복구 기록이 남아 있으면 먼저 EasyVibrance를 실행해 원본이 복구되도록 한다.

```powershell
./out/tests/Checks.exe hardware inspect
./out/tests/Checks.exe hardware color
./out/tests/Checks.exe hardware gamma
./out/tests/Checks.exe hardware watcher
./out/tests/Checks.exe hardware crash
./out/tests/Checks.exe hardware inspect
```

`inspect`는 연결된 모든 출력을 읽는다. `targets`는 물리 대상 수, `stable`은 화면 번호 대신 장치 경로를 사용하는지 나타낸다. `saturationAPI`는 검출된 채도 제어 API로, 게임을 렌더링하는 GPU와 다를 수 있다. `none`은 해당 출력에 NVAPI 또는 ADL 채도 경로가 없다는 뜻이다. Intel 전용 채도 API는 없다. `gammaReadable`과 `usableRange`는 읽기 결과이며 실제 적용 성공 여부는 별도로 확인한다.

대상을 지정하지 않으면 변경 시험은 주 화면에서 실행한다. 주 화면이 HDR이고 `inspect`에서 `DISPLAY2`가 NVIDIA SDR 단일 출력으로 확인됐다면 `./out/tests/Checks.exe hardware color 2`처럼 화면 번호를 덧붙인다. `gamma`, `watcher`, `crash`에도 같은 방식으로 번호를 지정한다. 번호가 잘못됐거나 화면을 식별할 수 없으면 시험을 중단한다. 화면을 다시 연결한 뒤에는 번호를 다시 확인한다.

각 출력에 대해 단독, 확장, 복제, 주 모니터 변경, SDR, HDR 조합을 기록한다. 실험적 HDR을 허용하지 않은 화면, 광색역 및 모드 불명 화면은 감마 변경을 건너뛰어야 한다. 모드 전환 중 원본 복원이 보류되면 원래 모드로 돌아가서 확인한다. 위 명령 중 변경 시험은 식별 가능한 단일 NVIDIA SDR 화면으로 범위를 제한한다.

`watcher`는 테스트 프로세스가 직접 띄운 감시자를 종료하고, 다음 상태 확인에서 복원된 뒤 다음 적용에서 재시작하는지 검사한다. `crash`는 테스트 프로세스의 정상 복원 절차를 생략하고 종료 코드 42로 끝난다. 감시 프로세스가 종료된 뒤 원본 감마, 채도와 복구 기록 정리를 확인한다. 남은 기록을 직접 지우지 않는다.

## EV-0001 자동 색 관리와 부분 적용

1. `./out/tests/Checks.exe hardware inspect`로 출력별 이름, 활성 모드, HDR·WCG 지원 여부와 사용자 설정을 기록한다. 사용자 설정이 켜져 있어도 실제 활성 모드는 다를 수 있다. 구형 API나 서로 다른 복제 대상에서 값이 비어 있으면 미확인으로 취급한다.
2. 원래 설정과 감마·채도 값을 기록한다. HDR이 꺼진 시험 화면에서 Windows의 **앱의 색 자동 관리**를 켜고 모드를 다시 확인한다. 다른 화면의 설정과 기본 색 프로필은 유지한다.
3. 밝기·대비·감마·채도를 모두 선택한 시험 프리셋을 사용한다. WCG에서 곡선 세 항목이 보류되고 지원되는 채도만 바뀌는지 확인한다. 게임에서 돌아와 **색상 상태**에서 마지막 적용 확인이 1/4인지 확인한다. 프리셋 값을 편집한 직후에는 이전 확인 결과가 사라져야 한다.
4. 앱을 종료하지 않고 ACM을 껐다 켠다. 같은 화면이 WCG에서 SDR로 바뀐 직후 곡선이 필요한 요청은 화면 연결을 다시 확인한 뒤 최대 1.4초 더 기다린다. 첫 쓰기 직후와 4초 이후에 곡선을 읽어 비교한다. 채도만 적용할 때는 이 대기를 건너뛴다. WCG, HDR, 모드 조회 실패를 구분하고 혼합 화면에서는 부분 보류 안내를 확인한다. 다른 앱이 바꾼 곡선을 반복해서 덮어쓰지 않는다.
5. 시험을 마치면 원래 모드와 설정으로 되돌리고 두 화면의 채도, 감마 해시와 복구 기록을 확인한다. 드라이버의 읽기 결과는 화면의 광학적 색상 측정을 대신하지 않는다.

## 게임 프레임 측정

[백그라운드 자원과 두 가지 실행 조건 비교](Performance.ko.md)에서 CPU, GPU, 메모리와 Off 대비 시험 ZIP 측정법을 확인할 수 있다. 저장소 루트에서 실행할 때는 스크립트 앞에 `./tools/`를 붙인다.

Windows에서 실시간 추적 권한이 있는 세션과 PresentMon 콘솔이 필요하다. 도구 경로는 `-PresentMon`으로 지정할 수 있다. 스크립트는 게임을 실행하거나 다른 사용자의 프로세스를 종료하지 않는다.

1. 같은 PC, 같은 장면, 같은 프레임 제한 및 그래픽 옵션을 유지한다. 기존 색상 유틸리티를 종료한다. 타르코프와 아레나 각각 장면을 예열한다. 등록 프로필과 실제 출력값을 확인한다.
2. Off는 모든 EasyVibrance 종료, Baseline은 비교할 구버전, Candidate는 시험할 빌드다. 두 실행본은 각자 별도 폴더에 두고 동일한 모니터와 4개 항목을 사용한다. 사용자 원본 프로필을 덮어쓰지 않는다.
3. 각 게임에서 Off → Baseline → Candidate, Baseline → Candidate → Off, Candidate → Off → Baseline 순으로 조건별 3회 이상 측정한다. 실행마다 20초 안에 게임에 포커스를 두고 끝날 때까지 유지한다. 자동 전환과 종료 시 원상복구도 확인한다.
4. Steady는 유지 구간, Switch는 같은 시간표의 단축키 전환 구간이다. Switch에서는 측정 대상 앱을 `--measure-switch`로 실행한다. 해당 옵션이 없는 구버전은 Steady에서만 비교한다. 각 구간은 별도 폴더에 저장한다.

```powershell
./tools/Measure-Game.ps1 -Game EscapeFromTarkov -Variant Off -Phase Steady
./tools/Measure-Game.ps1 -Game EscapeFromTarkov -Variant Baseline -BuildPath C:\Baseline\EasyVibrance.exe -Phase Steady
./tools/Measure-Game.ps1 -Game EscapeFromTarkov -Variant Candidate -BuildPath C:\Candidate\EasyVibrance.exe -Phase Steady
./tools/Measure-Game.ps1 -Game EscapeFromTarkov -Phase Steady -Summary
```

`EscapeFromTarkovArena`도 별도로 측정한다. Switch의 두 조건 비교법은 [측정 가이드](Performance.ko.md)를 따른다. 프로그램이 측정 중 게임 포커스를 잃거나 출력 기록 및 실행 프로세스가 달라지면 표본을 제외한다. 주 스왑 체인의 프레임 간 시간으로 평균 FPS, 느린 1%의 평균 프레임 시간 역수, p99, 50ms 초과 건수를 계산한다. 전체 CPU 용량에 대한 앱과 감시 프로세스의 합산 CPU 비율을 기록한다.

제안 기준은 Off 대비 반복 중앙값의 평균 FPS 감소 1% 이내, 1% Low 감소 3% 이내, p99 증가 0.5ms 이내다. Off 편차가 기준을 넘으면 보류한다. 합성 데이터 검사는 실제 플레이 성능을 증명하지 않는다.

## 별도 실기 항목

실제 게임 강제 종료와 빠른 창 전환, 절전 복귀, 모니터 분리 후 복원, HDR 전환, AMD 출력은 환경별로 기록한다. 복구 실패 시 사용자 설정을 지우지 않고 원본 기록이 유지되는지 확인한다. 게임사 확인 없이 안티치트 안전을 보증하지 않는다.
