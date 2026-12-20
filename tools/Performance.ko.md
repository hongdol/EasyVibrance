# EasyVibrance 성능 측정

Windows의 PowerShell 7에서 실행합니다. 도구는 게임을 실행하거나 설정을 바꾸지 않습니다. 모의 검사 수치와 실제 게임 결과를 구분하세요.

## CPU, 메모리와 GPU

앱을 트레이로 숨긴 뒤 아래 명령을 실행합니다. 게임 구간은 게임에 색상이 적용된 뒤 시작하세요. 측정 중 앱이나 감시 프로세스가 시작되거나 종료되면 다시 측정해야 합니다.

```powershell
./Measure-Background.ps1 -Seconds 60
```

- CPUpercent는 전체 논리 프로세서 용량 기준입니다. 앱과 같은 경로에서 실행 중인 복구 감시 프로세스도 합산합니다.
- WSsum은 상주 메모리 합계입니다. 프로세스끼리 공유한 페이지가 중복될 수 있습니다. Private은 프로세스의 전용 커밋 메모리입니다.
- GPU는 Windows 성능 카운터의 엔진별 사용률을 앱과 감시 프로세스에 대해 합산한 뒤 가장 바쁜 엔진의 값을 사용합니다. 전용 및 공유 GPU 메모리도 조회합니다. `N/A`는 표본이 없다는 뜻입니다. 일부 표본만 있으면 GPU 평균은 해당 표본만 반영합니다.
- 같은 설정에서 트레이로 바로 시작한 경우, 창만 열었다가 숨긴 경우, 게임을 종료하고 창을 숨긴 경우를 나눠 기록합니다. 각 구간은 트레이 메뉴를 닫고 15초 이상 기다린 뒤 측정합니다. 1분 안에 다시 창을 열었다면 마지막 숨김 후 1분을 기다립니다.
- 창을 숨긴 지 6초가 지나면 사용하지 않는 화면을 정리합니다. 게임 적용 중이거나 편집 내용이 남아 있으면 정리를 보류합니다. 복구 감시 프로세스는 등록한 게임이 종료되고 복구 기록이 비어 있을 때만 정리할 수 있습니다.
- 화면을 정리하고 4초 더 대기한 뒤, 등록한 게임과 복구 작업이 없으면 Windows에 이 앱의 작업 집합 축소를 한 번 요청합니다. 1분에 한 번으로 제한하며, 창을 다시 열거나 게임 적용을 시작하면 예약을 취소합니다. 전용 커밋은 유지되며 다시 열 때 페이지를 읽는 비용이 생길 수 있습니다.
- Windows 자동 검사에서 residentPrivateMiB는 공유 가능한 페이지를 제외한 상주 메모리입니다. privateMiB는 전용 커밋이며 실제 RAM 사용량과 다릅니다. 화면을 정리한 뒤에도 WPF 코드와 런타임 캐시가 남을 수 있습니다.

## 게임 프레임

실시간 추적 권한이 있는 Windows 세션과 PresentMon 콘솔이 필요합니다. 자원 측정 스크립트는 따로 실행합니다. 현재 게임의 실행 파일 이름, PresentMon과 시험할 앱의 실제 경로를 사용하세요. 한 장면에서 워밍업을 마친 뒤 그래픽 옵션, FPS 제한과 모니터를 고정합니다.

```powershell
$game = 'EscapeFromTarkov'
$pm = 'C:\Tools\PresentMon.exe'
$exe = 'C:\EasyVibrance\EasyVibrance.exe'
```

1. 트레이에서 EasyVibrance를 완전히 종료한 상태로 Off를 측정합니다.
2. 같은 게임을 등록한 시험 빌드에서 자동 적용과 네 색상 항목을 켜고 Candidate를 측정합니다.
3. 두 조건을 번갈아 각 3회 이상 실행합니다. 매번 20초 안에 게임으로 돌아가 약 2분간 같은 장면을 유지합니다. 다른 장면이나 빌드는 새 `-Folder`에 저장하세요.
4. Summary로 중앙값을 비교합니다. 단축키 전환 시험은 모든 명령에 `-Phase Switch`를 붙여 분리하고 매번 같은 시점에 전환하세요.

```powershell
./Measure-Game.ps1 -Game $game -PresentMon $pm -Variant Off
./Measure-Game.ps1 -Game $game -PresentMon $pm -Variant Candidate -BuildPath $exe
./Measure-Game.ps1 -Game $game -Summary -OffVsCandidate
```

Off 대비 평균 FPS 감소 1%, 1% Low 감소 3%, p99 프레임 시간 증가 0.5ms 중 하나라도 넘으면 REVIEW입니다. Off 자체의 변동이 크면 INCONCLUSIVE입니다. PASS도 모든 게임에서 영향이 없다는 보장은 아닙니다.
