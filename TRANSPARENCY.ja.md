# EasyVibrance の技術情報と透明性

[English](TRANSPARENCY.md) | [한국어](TRANSPARENCY.ko.md) | **日本語** | [Русский](TRANSPARENCY.ru.md) | [README](README.ja.md)

**対象** | Windows x64 1.5.2 | [VERSION](VERSION) | [build.ps1](build.ps1)

> **1.4.0** | 一時的な通信障害時は、今回の起動中に取得した SHA-256 で保存済みの ZIP を再検証します。アプリでハッシュの表示とコピーができます。 変更履歴はアプリに同梱されます。新バージョンの概要は通常の更新確認に対する GitHub の応答から取得し、プレーンテキストで表示します。GitHub ボタンで選択したリリースのページが開きます。延期したバージョンは `profiles.json` の `deferredUpdate` に保存され、終了時にはインストールされません。ZIP の SHA-256 の一致はファイルの整合性を確認するもので、発行元の身元を保証しません。 [ReleaseFeed.cs](src/ReleaseFeed.cs) [UpdatePanel.cs](src/UpdatePanel.cs)

> **1.3.0** | HDR 互換モードをオンにすると、HDR が確認された画面で同じ Windows ガンマランプ API を使います。設定値を読み戻し、HDR と SDR を区別して復元します。値が一致しても画面に反映されない場合があります。 [Output.cs](src/Output.cs) [Recovery.cs](src/Recovery.cs)

EasyVibrance は選択したモニターの色出力を調整します。ゲーム中でも昼用と夜用のプリセットを切り替えられます。明るさやガンマの調整によって暗い場面が見やすくなる場合があります。同じモニターに表示される他のコンテンツの色も変わります。

> **使用前にゲームの利用規約をご確認ください。** この文書は開発者が実装を説明したものです。ゲーム運営元やアンチチート提供元の承認を示すものではなく、アカウントが制裁を受けないことも保証できません。

## プリセットの適用と復元

1. ゲームごとの自動適用が有効な場合、最前面のウィンドウの**プロセス名**を登録済みのゲームと照合します。実行ファイルが異なっても、名前が同じなら同じプロファイルが適用される場合があります。
2. 明るさ、コントラスト、ガンマは SDR で Windows のガンマランプ（`GetDeviceGammaRamp`、`SetDeviceGammaRamp`）を使用します。HDR ではプリセットと画面ごとに実験的な設定を許可した場合のみ試行します。彩度は対応する NVIDIA NVAPI または AMD ADL で調整します。別のゲームにコピーすると HDR の実験設定はオフになります。
3. 別の登録済みゲームに切り替えると、そのゲームのプロファイルが適用されます。デスクトップや未登録のアプリに切り替えた場合や自動適用をオフにした場合は、元の表示設定への復元を試みます。保存したプリセットは変わりません。

[Session.cs](src/Session.cs) | [Output.cs](src/Output.cs) | [DisplayDriver.cs](src/DisplayDriver.cs) | [AmdSaturation.cs](src/AmdSaturation.cs)

## プロセスへのアクセスとショートカット

Windows マニフェストでは `asInvoker` と `uiAccess=false` を指定し、起動元の権限で動作します。以下のアクセス権はアプリが直接 `OpenProcess` を呼び出す際に指定するものです。Windows や .NET の内部呼び出しは網羅していません。

| 目的 | 処理とソースコード |
| --- | --- |
| ウィンドウの切り替えと終了の検出 | ゲームのプロセス外で `SetWinEventHook` を使って `EVENT_SYSTEM_FOREGROUND` を受け取り、最前面のウィンドウと PID を定期的に確認します。プロセスの終了確認には `SYNCHRONIZE`（`0x00100000`）を使い、ハンドルを取得できない場合は .NET の `HasExited` も使います。[Session.cs](src/Session.cs)、[Dashboard.cs](src/Dashboard.cs) |
| ゲームの選択とアイコン表示 | 現在の Windows セッション内のプロセス名とメインウィンドウのタイトルを一覧表示します。権限があれば `PROCESS_QUERY_LIMITED_INFORMATION`（`0x1000`）と `QueryFullProcessImageName` で実行ファイルのパスを取得し、`ExtractIconEx` でアイコンを読み取ります。[RunningApps.cs](src/RunningApps.cs)、[ApplicationIcons.cs](src/ApplicationIcons.cs) |
| Tarkov と Arena の識別 | `EscapeFromTarkov` と `EscapeFromTarkovArena` の表示名を補完します。保存された実行ファイルが見つからない場合は、システムドライブ上の Battlestate Games の既定のインストール先も確認します。[Library.cs](src/Library.cs#L78-L91) |
| プリセットの切り替え | ゲーム内ショートカットが有効で、最前面のゲームにプリセットが 2 つ以上ある場合、割り当てたキーの組み合わせを `RegisterHotKey` で登録します。切り替えの直前に対象のゲームが最前面にあることを再確認します。[Shortcuts.cs](src/Shortcuts.cs)、[Session.cs](src/Session.cs) |
| ポインター移動時の待機（任意） | `--cursor-pacing` で起動した場合のみ、ショートカットで NVIDIA の彩度を変更する直前に `GetCursorInfo` でポインターの表示状態と位置を短時間確認します。座標はメモリ内でのみ比較し、記録も送信もせず、ポインターも動かしません。 [CursorPacing.cs](src/CursorPacing.cs) |
| 任意の切り替え計測 | `--measure-switch` で起動した場合のみ、プリセットが変わったショートカットの処理開始時刻をセッションの共有メモリに最大 1,024 件保持します。キーやゲーム名は記録しません。別の[計測ツール](tools/Measure-Game.ps1)は PresentMon の CSV と集計 JSON をローカルに保存します。 |

対象のコードにはゲームメモリの読み書き、コードの注入、描画処理のフック、ゲームファイルの変更、プレイ画面の解析、ゲーム通信の傍受を行う機能はありません。プレイヤーの入力の代行、ゲーム操作の自動化、アンチチートの回避も行いません。

## ローカルデータと異常終了時の復元

- **プロファイル**は実行ファイルと同じフォルダーの `profiles.json` とそのバックアップに保存されます。ゲーム名、実行ファイルのパス、プリセット、モニターの割り当て、ショートカットが含まれる場合があります。共有コードと `.evpreset` にはゲーム名、プリセット名、設定値、有効な効果が含まれます。実行ファイルのパス、モニターの割り当て、ショートカットは含まれません。共有前に名前を確認してください。[Sharing.cs](src/Sharing.cs) | [Transfer.cs](src/Transfer.cs)
- 画面を識別できない場合は適用と復元を保留します。復元時に彩度とガンマを個別に確認し、最後の確認後に外部で変更された値は維持します。元の画面と SDR または HDR モードに戻して再試行してください。 変更前に元の値を `%LOCALAPPDATA%\hongdol\EasyVibrance\recovery-v1.json` に保存します。異常終了時は別の監視プロセスが復元を試みます。同じ場所の `.bin` に最後に確認した出力を、`.external.bak` に直近の競合時の元の値を保存します。書き込み中の終了で確認値がない場合や旧形式の記録では元の値を使用します。復元完了まで削除しないでください。 [Recovery.cs](src/Recovery.cs) / [DisplayReceipt.cs](src/DisplayReceipt.cs) / [Output.cs](src/Output.cs)
- **診断ログ**は `%LOCALAPPDATA%\hongdol\EasyVibrance\logs` に保存されます。バージョン、日時、プロセス ID、スレッド ID、内部イベント、エラーのスタックトレースを含みます。公開する前に内容を確認してください。[AppLog.cs](src/AppLog.cs)

## 通信と更新

自動更新は既定で有効です。設定でオフにしても手動で確認できます。プロセス名を調べ、登録アプリの起動中は自動ダウンロードとインストールを延期します。HTTPS で `api.github.com` から最新リリースの情報を取得し、新しいバージョンの ZIP をダウンロードすることがあります。GitHub にはユーザーエージェントに含まれるアプリのバージョンと、IP アドレスなどの通常の接続情報が伝わります。更新機能はプロセス一覧、プロファイル、ログを送信しません。

登録アプリの実行中や復元またはプリセット確認の待機中は自動ダウンロードとインストールを保留し、手動確認ではバージョン情報のみ取得します。 ZIP のハッシュと内容を検証します。「後で」を選ぶと終了時にインストールされません。

登録したアプリがバックグラウンドで動作中でも、手動で最新版を確認できます。更新がある場合は表示されたアプリを終了し、画面の復元後に再試行してください。`.easyvibrance-update` は更新用の作業フォルダーです。存在するだけで更新が停止することはありません。 ZIP のリダイレクト先 — `release-assets.githubusercontent.com`, `objects.githubusercontent.com`.

[UpdatePanel.cs](src/UpdatePanel.cs) | [ReleaseFeed.cs](src/ReleaseFeed.cs) | [Installer.cs](src/Installer.cs) | [Artwork.cs](src/Artwork.cs)

## v1.5.2 の検証方法

実行ファイルは未署名です。正式リリースの SHA-256 と以下のコマンドで求めた ZIP のハッシュを比較してください。一致はファイルの整合性のみを示します。この文書と同じコミットのソースを確認してください。 [Releases](https://github.com/hongdol/EasyVibrance/releases)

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

[Windows マニフェスト](src/EasyVibrance.manifest) | [サードパーティーに関する表記](notices/Components.md)
