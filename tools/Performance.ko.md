# EasyVibrance 성능 측정

Windows의 PowerShell 7.4 이상에서 실행합니다. 도구는 게임을 실행하거나 설정을 바꾸지 않습니다. 모의 검사 수치와 실제 게임 결과를 구분하세요.

## 자동 회귀 검사

저장소 루트에서 `./build.ps1 -Test`를 실행하면 `EV_BENCH saturation`에 채도만 2만 번 바꾼 시간이 표시됩니다. 준비 실행 1회를 제외한 5회의 중앙값입니다. 모의 드라이버에서 감마 쓰기 1회, 채도 쓰기 12만 회, 마지막 곡선 값이 맞는지 검사합니다. 실제 드라이버 호출 시간과 게임 프레임은 포함하지 않습니다.

GitHub Actions의 `measure` 작업은 같은 테스트 실행 파일로 세 가지 상황을 측정합니다.

- `commit-probe`에서 트레이 시작 시점과 창을 다섯 차례 연 뒤의 전용 커밋을 비교합니다.
- `window-only`에서 창을 닫아 트레이로 숨긴 직후와 유휴 상태의 메모리를 비교합니다.
- `background`에서 모의 게임을 실행하고 20초씩 세 번 측정합니다. 설정이 그대로인 동안 드라이버를 다시 읽거나 쓰면 실패합니다. 게임 전환 중 복구와 단축키 저장도 검사합니다.

러너마다 환경이 다르므로 같은 작업의 같은 구간을 비교하세요. CPU나 GPU 계측치가 0으로 표시되어도 실제 하드웨어에서 부하가 없다는 뜻은 아닙니다.

## CPU, 메모리와 GPU

앱을 트레이로 숨긴 뒤 아래 명령을 실행합니다. 게임 구간은 게임에 색상이 적용된 뒤 시작하세요. 측정 중 앱이나 감시 프로세스가 시작되거나 종료되면 다시 측정해야 합니다.

```powershell
./Measure-Background.ps1 -Seconds 60
```

- CPUpercent는 전체 논리 프로세서 용량 기준입니다. 앱과 같은 경로에서 실행 중인 복구 감시 프로세스도 합산합니다.
- WSsum은 상주 메모리 합계입니다. 프로세스끼리 공유한 페이지가 중복될 수 있습니다. Private은 프로세스의 전용 커밋 메모리입니다.
- GPU는 Windows 성능 카운터의 엔진별 사용률을 앱과 감시 프로세스에 대해 합산한 뒤 가장 바쁜 엔진의 값을 사용합니다. 전용 및 공유 GPU 메모리도 조회합니다. `N/A`는 표본이 없다는 뜻입니다. 일부 표본만 있으면 GPU 평균은 해당 표본만 반영합니다.
- 같은 설정에서 트레이로 바로 시작한 경우, 창만 열었다가 숨긴 경우, 게임을 종료하고 창을 숨긴 경우를 나눠 기록합니다. 각 구간은 트레이 메뉴를 닫고 15초 이상 기다린 뒤 측정합니다. 1분 안에 다시 창을 열었다면 마지막 숨김 후 1분을 기다립니다.
- 처음 창을 숨기면 6초 뒤 사용하지 않는 화면을 정리합니다. 메모리 반환 직후 다시 열었다면 다음 반환 시점까지 같은 화면을 재사용합니다. 게임 적용 중이거나 편집 내용이 남아 있으면 정리를 보류합니다. 복구 감시 프로세스는 등록한 게임이 종료되고 복구 기록이 비어 있을 때만 정리할 수 있습니다.
- 화면을 정리하고 4초 더 대기한 뒤, 실행 중인 등록 게임과 복구 작업이 없으면 Windows에 이 앱의 빈 힙 공간 반환과 작업 집합 축소를 요청합니다. 1분에 한 번으로 제한하며, 창을 다시 열거나 게임 적용을 시작하면 예약을 취소합니다. 작업 집합이 줄어도 전용 커밋은 더 높게 남을 수 있으며 다시 열 때 페이지를 읽는 비용이 생길 수 있습니다.
- Windows 자동 검사에서 residentPrivateMiB는 공유 가능한 페이지를 제외한 상주 메모리입니다. privateMiB는 전용 커밋이며 실제 RAM 사용량과 다릅니다. 화면을 정리한 뒤에도 WPF 코드와 런타임 캐시가 남을 수 있습니다.

### 반복해서 창을 열 때

1. 설정을 열고 취소한 뒤 창을 트레이로 숨깁니다. 7초 간격으로 다섯 번 열고 닫습니다.
2. 마지막으로 숨긴 직후와 1분 후를 비교합니다. Windows 자동 검사의 `EV_COMMIT`에서 `cycle-5`와 `cycles-idle`도 함께 확인합니다.
3. `managedMiB`는 .NET 관리 메모리의 추정치입니다. `privateMiB`에 이미 포함되므로 합산하지 않습니다.

## Direct3D 11 반복 부하 시험

게임을 설치하지 않은 PC에서는 Orbit Dash로 동일한 장면을 반복할 수 있습니다. PowerShell에서 저장소 루트를 열고 실행합니다. 빌드에는 Visual Studio의 x64 C++ 도구와 Windows SDK가 필요합니다. 브랜치 CI에서는 컴파일만 확인하며 이 프로그램은 배포용 ZIP에 들어가지 않습니다.

```powershell
./tools/Build-OrbitDash.ps1
$scene = Start-Process -FilePath (Resolve-Path out/replay/OrbitDash.exe) -WorkingDirectory (Resolve-Path out/replay) -ArgumentList '128 1400' -WindowStyle Hidden -PassThru -Wait
if ($scene.ExitCode) { throw "Replay exited with code $($scene.ExitCode)" }
$result = ./tools/Measure-Game.ps1 -ReplayPath "out/replay/OrbitDash-$($scene.Id).csv" -WarmupSeconds 5 -ReplaySeconds 121
$result.SlowestFrame
$result.FramesOver50ms | Format-Table
```

첫 인수는 실행 시간(1~300초), 두 번째 인수는 픽셀 셰이더 반복 상한(1~2048, 기본값 52)입니다. 낮은 부하는 `128 52`, 높은 부하는 `128 1400`으로 비교합니다. 실제 부하는 GPU와 주사율에 따라 달라집니다. Esc로 중단할 수 있습니다. 같은 PID의 파일이 남아 있으면 기존 파일을 덮어쓰지 않고 저장을 중단합니다.

1280×720 렌더링과 수직 동기화를 사용합니다. 앱을 완전히 종료한 조건과 OrbitDash.exe에 프리셋을 적용한 조건을 같은 부하로 번갈아 3회 이상 측정합니다. 같은 실행에서 얻은 `-SwitchTicks`를 넘기면 전환 전후 500ms도 확인할 수 있습니다. 프레임 제출 간격만 측정하므로 실제 표시 누락이나 특정 게임 성능은 별도로 확인합니다.

`-ReplaySeconds 121`은 워밍업이 끝난 첫 샘플에서 121초가 지날 때까지 분석합니다. 끝에 걸친 프레임은 전부 포함하므로 실제 길이(`Seconds`)가 조금 더 길 수 있습니다. 옵션을 생략하면 워밍업 이후 전체를 분석합니다. 분석 구간에 포커스를 잃거나 요청한 시간보다 짧은 기록은 거부합니다. 장면 실행이 코드 6으로 종료되면 창 가림 등으로 Present가 정상 완료되지 않았으므로 화면 상태를 확인합니다.

### 긴 프레임이 전환 전후 어디서 발생했는지 확인하기

게임 단축키로 이미 적용한 NVIDIA 채도 단계를 바꿀 때는 디스플레이 작업자가 요청 등록 후 10ms를 기준으로 첫 드라이버 조회 시점을 잡습니다. Windows 메시지 처리와 드라이버 호출이 겹치는 시간을 줄이기 위한 조치입니다. 스케줄러와 타이머 해상도에 따라 실제 대기는 더 길 수 있습니다. 같은 요청의 여러 모니터가 기한을 공유합니다. 새 요청이나 복구는 기존 요청을 무효화합니다. 최초 적용과 AMD 전환에는 이 대기를 넣지 않습니다.

#### 마우스를 움직이며 전환할 때 NVIDIA 지연 줄이기

게임에서 포인터를 움직이는 순간 채도 단축키를 누르면 프레임이 길어지는 경우가 있습니다. 이때 트레이에서 앱을 종료하고 아래 옵션으로 실행해 보세요.

```powershell
./EasyVibrance.exe --cursor-pacing
```

- 이번 실행에만 적용됩니다. 옵션 없이 다시 실행하면 기존 동작으로 돌아갑니다.
- Windows 마우스 속성의 **포인터 옵션 → 포인터 자국 표시**가 켜져 있으면 처음 10ms만 기다리고 위치 확인을 건너뜁니다. 이동할 때 포인터 뒤에 잔상이 보이는 Windows 설정입니다. 앱은 [포인터 자국 설정](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfow)을 전환마다 한 번 읽기만 합니다. 게임이 자체적으로 그리는 커서와는 별개입니다.
- 포인터 자국이 꺼져 있거나 설정을 읽지 못하고 Windows 포인터가 보이면 기본 대기 10ms 이후부터 위치 변화를 확인합니다. 움직임을 감지한 뒤 55ms 동안 위치가 그대로면 요청 후 200ms가 되기 전에도 채도를 변경합니다. 움직임을 감지하지 못하면 입력이 늦게 도착할 때를 대비해 20ms를 더 두고 요청 후 220ms까지 확인합니다. 200ms 부근이나 그 이후에 움직임이 감지되면 마지막 변화부터 40ms 동안 위치가 유지될 때까지 기다립니다. 기다리는 기한은 요청 후 최대 400ms입니다. 드라이버 처리 시간과 OS 스케줄링 지연은 별도입니다. 새 요청과 화면 복구는 이전 변경을 취소합니다.
- 작업자 전용 고해상도 타이머로 첫 10ms 대기와 이후 위치 확인 간격의 오차를 줄입니다. 포인터가 이미 숨겨져 있거나 상태를 읽지 못하면 첫 대기에서 끝납니다. 타이머를 사용할 수 없으면 기존 대기를 사용합니다. 앱은 포인터를 숨기거나 시스템 전체의 타이머 해상도를 바꾸지 않습니다.
- 대기 중 들어온 새 요청이나 복구는 기존 요청의 다음 드라이버 조회 전에 확인합니다. 이미 시작한 드라이버 호출은 중단할 수 없습니다. 쓰기가 시작된 뒤 포인터를 움직이거나 계속 이동하면 지연이 남을 수 있습니다.
- 측정할 때는 게임이 자체 커서를 그려 Windows 포인터가 숨겨지는 경우와 Windows 포인터가 보이는 경우를 분리하세요. 단축키부터 양쪽 출력 쓰기까지의 시간과 프레임 간격을 함께 비교하고, 모든 모니터의 주사율도 기록하세요. 혼합 주사율 구성에서는 다른 화면의 주사율도 채도 쓰기 시간에 영향을 줄 수 있습니다.
- 디스플레이 작업자에서 NVIDIA 채도를 바꿀 때만 포인터 표시 여부와 위치 변화를 확인합니다. 좌표를 파일에 기록하거나 전송하지 않습니다. 포인터 위치, 게임 설정, 드라이버 설정은 변경하지 않습니다.
- 비교 측정에서는 `./EasyVibrance.exe --measure-switch --cursor-pacing`을 사용합니다. 동일한 입력과 부하로 기본 실행과 따로 측정하고, 500ms 창 뒤에 끝나는 적용도 확인하세요.

#### 전환 시각과 프레임 지표 해석

단축키 처리 시각과 채도 적용 완료 시각을 구분하세요. 전환 직후 50ms의 프레임 준비 시간과 500ms 구간 전체, 전체 회차의 1% Low를 함께 비교합니다. 1% Low는 가장 긴 1%의 간격을 평균한 뒤 초당 프레임 수로 환산하므로, 전환과 떨어진 긴 프레임 하나에도 민감합니다. 긴 프레임을 제외해 판정하지 않습니다.

Orbit Dash와 PresentMon 분석 결과의 `SlowestFrame.EndSeconds`는 분석 구간 시작부터 가장 긴 프레임이 끝날 때까지의 초 단위 시간입니다. `NearestSwitchMs`는 이 시점과 가장 가까운 단축키 처리 시작 시각의 차이입니다. 음수는 전환 전, 양수는 전환 후를 뜻하며 측정 구간에 전환이 없으면 값이 비어 있습니다. 같은 길이의 프레임이 여러 개면 첫 번째를 사용합니다.

각 전환의 `Windows[].PeakEndOffsetMs`는 전환 후 500ms와 겹치는 프레임 중 가장 긴 프레임의 종료 시각을 전환 기준 밀리초로 표시합니다. 전환 순간에 걸친 프레임은 전환 후 구간에만 포함합니다. 시간상 가까운 것만으로 원인을 단정할 수 없습니다.

`FramesOver50ms`에는 50ms를 초과한 모든 프레임을 발생 순서대로 기록합니다. 새 Orbit Dash CSV는 Present 직전과 반환 직후의 QPC 시각을 함께 기록합니다. `SlowestFrame`과 `FramesOver50ms`에서 `IntervalMs`는 아래 두 값의 합입니다.

- `PresentMs`는 Present 호출에 머문 시간입니다. 수직 동기화 대기가 포함될 수 있습니다.
- `UntilNextPresentMs`는 반환부터 다음 Present 호출 직전까지의 시간입니다. 메시지 처리, 그리기 명령 제출, 스레드 대기 등이 포함됩니다.

전환 직후 최장 프레임도 `Windows[].PeakPresentMs`와 `PeakUntilNextPresentMs`로 나눠 볼 수 있습니다. 이 두 구간으로 GPU 실행 시간이나 드라이버 내부 원인을 확정할 수 없습니다. 이전 3열 CSV와 PresentMon 기록에서는 반환 시각이 없어 구간별 값이 비어 있습니다.

### 커널 ETW와 프레임 시각 대조

`SlowestFrame`과 `FramesOver50ms`는 원본 QPC 시각을 보존합니다. `StartTicks`는 해당 간격의 시작, `EndTicks`는 다음 프레임의 시작입니다. Orbit Dash 4열 기록에서는 `PresentReturnTicks`로 호출 반환 시점까지 확인할 수 있습니다. 반환 시각이 없는 기록에서는 이 값이 비어 있습니다. 두 시각의 차이를 `QpcFrequency`로 나누면 초 단위입니다.

같은 실행에서 수집한 ETW의 원본 QPC와 대조하세요. DXGI Present 시작과 종료를 프로세스·스레드별로 짝지은 뒤, 커널 CSwitch와 ReadyThread로 대기 중인 시간과 실행 준비 후 CPU 배정까지 걸린 시간을 나눕니다. 시간대가 다른 기록, 손실된 이벤트 또는 재사용된 스레드 ID를 섞지 않습니다. 원본 ETL에는 다른 프로세스 정보가 포함될 수 있으므로 공개 보고서에는 필요한 수치만 담습니다.

`Build-OrbitDash.ps1`은 기존 ETL을 읽는 `PresentWait.exe`도 빌드합니다. 이 도구는 추적 세션을 시작하거나 변경하지 않습니다. 같은 실행에서 QPC 시계로 수집한 그래픽 ETL(DXGI Present 시작·종료, DxgKrnl Present)과 커널 ETL(스레드 생성·종료, CSwitch, ReadyThread)이 필요합니다. 다른 실행의 PID를 사용하지 마세요.

```powershell
# $scene.Id와 $result는 위에서 측정한 실행의 프로세스 ID와 분석 결과입니다.
$frame = $result.SlowestFrame
if ($null -eq $frame.PresentReturnTicks) { throw 'Present 반환 시각이 필요합니다.' }
$json = ./out/replay/PresentWait.exe ./graphics.etl ./kernel.etl $scene.Id `
    $frame.StartTicks $frame.PresentReturnTicks $frame.QpcFrequency
if ($LASTEXITCODE) { throw 'ETL의 시계, 손실 여부, PID와 이벤트 범위를 확인하세요.' }
$json | ConvertFrom-Json | Format-List
```

`Renderer`는 DXGI를 호출한 스레드입니다. 같은 호출 안에서 해당 PID의 DxgKrnl Present 이벤트를 기록한 별도 스레드가 하나로 식별되면 `Submitter`에도 결과가 나옵니다. 여러 제출이 한 호출에 묶일 수 있습니다. 두 스레드의 시간은 서로 겹치므로 합산하지 않습니다.

- `OffCpuMs`는 Present 안에서 스레드가 CPU에 배정되지 않았던 시간입니다.
- `ReadyMs`는 실행 준비 후 CPU 배정을 기다린 시간의 합이고 `LongestReadyMs`는 그중 가장 긴 연속 구간입니다.
- `BlockedMs`는 깨어나기 전 대기 시간이며 `UnclassifiedMs`는 실행 준비 시점을 확인할 수 없는 구간입니다.

이 결과만으로 특정 프로세스나 드라이버가 대기를 유발했다고 판정할 수 없습니다. 창 전환이나 화면 캡처가 겹친 측정은 따로 분류하고 같은 부하로 반복하세요.

### 동시에 실행하는 C# 빌드의 영향 줄이기

게임을 실행하면서 별도의 .NET SDK 프로젝트를 계속 빌드해야 할 때만 선택적으로 사용합니다. 아래 예시는 현재 저장소 루트에서 PowerShell로 실행합니다.

```powershell
$response = (Resolve-Path ./tools/GameBuild.rsp).Path
dotnet build 'C:\path\to\Project.csproj' "@$response"
```

`GameBuild.rsp`는 해당 빌드의 C# 컴파일러 서버 공유를 끄고 컴파일러 프로세스에만 [서버 GC 힙 수와 CPU 선호도 설정](https://learn.microsoft.com/dotnet/core/runtime-config/garbage-collector)을 전달합니다. 힙은 최대 4개이며 특정 CPU에 고정하지 않습니다. 기존 `CscEnvironment`가 있는 프로젝트는 두 설정을 기존 값에 병합해 사용하세요. 빌드 시간은 늘어날 수 있습니다. .NET SDK 8에서 확인했으며 EasyVibrance 자체의 `build.ps1`, 실행 중인 게임, 시스템 환경 변수에는 적용되지 않습니다.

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
4. Summary로 중앙값을 비교합니다. 단축키 전환은 아래 방법으로 따로 측정하세요.

```powershell
./Measure-Game.ps1 -Game $game -PresentMon $pm -Variant Off
./Measure-Game.ps1 -Game $game -PresentMon $pm -Variant Candidate -BuildPath $exe
./Measure-Game.ps1 -Game $game -Summary -OffVsCandidate
```

Off 대비 평균 FPS 감소 1%, 1% Low 감소 3%, p99 프레임 시간 증가 0.5ms 중 하나라도 넘으면 REVIEW입니다. Off 자체의 변동이 크면 INCONCLUSIVE입니다. PASS도 모든 게임에서 영향이 없다는 보장은 아닙니다.

### 단축키 전환과 프레임 지연

[PresentMon 콘솔](https://github.com/GameTechDev/PresentMon/releases)의 `--v1_metrics --qpc_time` 지원 버전을 사용합니다. 게임에 다른 색상이나 감마를 가진 프리셋 두 개를 등록하고 각각 단축키를 지정합니다. 전환 시험 전에 트레이에서 앱을 종료합니다. 프로필의 시작 프리셋과 게임의 그래픽 설정을 매번 같게 유지하세요.

1. 아래 Off 명령을 실행한 뒤 게임으로 돌아갑니다. 같은 장면에서 122초 동안 플레이합니다.
2. 측정이 끝나면 아래 Start-Process 명령으로 앱을 실행하고 준비가 끝난 뒤 Candidate를 측정합니다. 측정 옵션은 이 실행에만 적용됩니다.
3. 게임에 돌아가서 15초 후부터 10초 간격으로 두 프리셋을 번갈아 10회 전환합니다. 첫 프리셋으로 마칩니다. 측정 중에는 메뉴를 열거나 창을 전환하지 마세요.
4. 앱을 종료해 원래 화면으로 돌아온 것을 확인하고 위 순서를 총 3회 이상 반복합니다. Summary를 실행하세요.

```powershell
./Measure-Game.ps1 -Game $game -PresentMon $pm -Variant Off -Phase Switch
Start-Process -FilePath $exe -ArgumentList '--measure-switch'
./Measure-Game.ps1 -Game $game -PresentMon $pm -Variant Candidate -Phase Switch -BuildPath $exe
./Measure-Game.ps1 -Game $game -Phase Switch -Summary -OffVsCandidate
```

측정 옵션을 켜면 앱은 프리셋이 바뀐 단축키의 처리 시작 시각만 세션 공유 메모리에 기록합니다. 키 입력을 가로채거나 게임에 코드를 넣지 않습니다. 1,024회를 초과하면 앱을 다시 시작하세요. 시각은 실제 키를 누른 시점이나 모니터가 색상을 바꾼 시점과 차이가 있습니다.

- 평균 FPS와 1% Low는 주 스왑 체인에서 Present 호출 사이의 시간으로 계산합니다. 1% Low는 가장 오래 걸린 1%의 평균 시간을 FPS로 환산합니다. 실제 화면에 표시된 프레임 수와 차이가 날 수 있습니다. JSON에 Dropped도 별도로 기록합니다.
- 각 전환 전후 500ms 구간의 최장 프레임과 차이를 Windows 성능 카운터 시각으로 비교합니다. 전환 시각을 가로지르는 프레임은 전환 후 구간에만 포함합니다. 앱을 끈 Off에는 전환 시각이 없습니다.
- 전환이 5회 미만이거나 측정 경계에서 500ms 이내, 전환 간격이 1초 미만인 표본은 다시 측정합니다. 조건별 전환 횟수가 다르거나 드라이버, 실행 파일, 측정 도구, 프리셋 구성이 달라진 결과는 한 폴더에서 비교하지 마세요. 해상도, HDR, 프레임 제한과 장면은 직접 확인합니다.
- 기존 기준 외에 P99.9가 2ms 넘게 증가하거나 50ms 초과 건수의 중앙값이 늘어나면 REVIEW입니다. 전환 직후 최장 프레임이 직전보다 5ms 넘게 증가하거나 50ms를 초과한 경우도 검토합니다. 원인을 단정하는 기준은 아닙니다. Off 변동이 큰 경우 INCONCLUSIVE가 우선합니다.
- CSV에는 프로세스 이름, PID 등이 들어갑니다. 공유 전 내용을 검토하고 우선 결과 JSON만 공유하세요. 이전 형식은 별도 폴더에 보관하세요.

기존 PresentMon v1 CSV도 아래처럼 읽을 수 있습니다. GamePid와 QpcFrequency는 측정 당시 값을 사용합니다. 짧은 파일은 분석만 가능하며 자동 비교 대상에서 제외됩니다.

```powershell
./Measure-Game.ps1 -CsvPath .\capture.csv -GamePid 1234 -QpcFrequency 10000000
```
