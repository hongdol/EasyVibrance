# EasyVibrance の技術情報と透明性

[English](TRANSPARENCY.md) | [한국어](TRANSPARENCY.ko.md) | **日本語** | [Русский](TRANSPARENCY.ru.md) | [README](README.ja.md)

**対象** | [Windows x64 v1.1.1](https://github.com/hongdol/EasyVibrance/releases/tag/v1.1.1) | [ソースコード `5b11033`](https://github.com/hongdol/EasyVibrance/tree/5b11033e830fa3a4e06a9815aa367d03902f4461)

> **1.4.0** | 一時的な通信障害時は、今回の起動中に取得した SHA-256 で保存済みの ZIP を再検証します。アプリでハッシュの表示とコピーができます。 変更履歴はアプリに同梱されます。新バージョンの概要は通常の更新確認に対する GitHub の応答から取得し、プレーンテキストで表示します。GitHub ボタンで選択したリリースのページが開きます。延期したバージョンは `profiles.json` の `deferredUpdate` に保存され、終了時にはインストールされません。ZIP の SHA-256 の一致はファイルの整合性を確認するもので、発行元の身元を保証しません。 [ReleaseFeed.cs](src/ReleaseFeed.cs) [UpdatePanel.cs](src/UpdatePanel.cs)

> **1.3.0** | HDR 互換モードをオンにすると、HDR が確認された画面で同じ Windows ガンマランプ API を使います。設定値を読み戻し、HDR と SDR を区別して復元します。値が一致しても画面に反映されない場合があります。 [Output.cs](src/Output.cs) [Recovery.cs](src/Recovery.cs)

EasyVibrance は選択したモニターの色出力を調整します。ゲーム中でも昼用と夜用のプリセットを切り替えられます。明るさやガンマの調整によって暗い場面が見やすくなる場合があります。同じモニターに表示される他のコンテンツの色も変わります。

> **使用前にゲームの利用規約をご確認ください。** この文書は開発者が実装を説明したものです。ゲーム運営元やアンチチート提供元の承認を示すものではなく、アカウントが制裁を受けないことも保証できません。

## プリセットの適用と復元

1. ゲームごとの自動適用が有効な場合、最前面のウィンドウの**プロセス名**を登録済みのゲームと照合します。実行ファイルが異なっても、名前が同じなら同じプロファイルが適用される場合があります。
2. 指定したモニターに選択中のプリセットを適用します。明るさ、コントラスト、ガンマは SDR モードを確認できた場合に限り、Windows のガンマランプ（`GetDeviceGammaRamp`、`SetDeviceGammaRamp`）で調整します。彩度の調整には、対応する環境で NVIDIA NVAPI のデジタルバイブランスまたは AMD ADL の色調整機能を使います。
3. 別の登録済みゲームに切り替えると、そのゲームのプロファイルが適用されます。デスクトップや未登録のアプリに切り替えた場合や自動適用をオフにした場合は、元の表示設定への復元を試みます。保存したプリセットは変わりません。

[Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) | [Output.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Output.cs) | [DisplayDriver.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/DisplayDriver.cs) | [AmdSaturation.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/AmdSaturation.cs)

## プロセスへのアクセスとショートカット

Windows マニフェストでは `asInvoker` と `uiAccess=false` を指定し、起動元の権限で動作します。以下のアクセス権はアプリが直接 `OpenProcess` を呼び出す際に指定するものです。Windows や .NET の内部呼び出しは網羅していません。

| 目的 | 処理とソースコード |
| --- | --- |
| ウィンドウの切り替えと終了の検出 | ゲームのプロセス外で `SetWinEventHook` を使って `EVENT_SYSTEM_FOREGROUND` を受け取り、最前面のウィンドウと PID を定期的に確認します。プロセスの終了確認には `SYNCHRONIZE`（`0x00100000`）を使い、ハンドルを取得できない場合は .NET の `HasExited` も使います。[Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs)、[Dashboard.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Dashboard.cs) |
| ゲームの選択とアイコン表示 | 現在の Windows セッション内のプロセス名とメインウィンドウのタイトルを一覧表示します。権限があれば `PROCESS_QUERY_LIMITED_INFORMATION`（`0x1000`）と `QueryFullProcessImageName` で実行ファイルのパスを取得し、`ExtractIconEx` でアイコンを読み取ります。[RunningApps.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/RunningApps.cs)、[ApplicationIcons.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/ApplicationIcons.cs) |
| Tarkov と Arena の識別 | `EscapeFromTarkov` と `EscapeFromTarkovArena` の表示名を補完します。保存された実行ファイルが見つからない場合は、システムドライブ上の Battlestate Games の既定のインストール先も確認します。[Library.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Library.cs#L78-L91) |
| プリセットの切り替え | ゲーム内ショートカットが有効で、最前面のゲームにプリセットが 2 つ以上ある場合、割り当てたキーの組み合わせを `RegisterHotKey` で登録します。切り替えの直前に対象のゲームが最前面にあることを再確認します。[Shortcuts.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Shortcuts.cs)、[Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) |

対象のコードにはゲームメモリの読み書き、コードの注入、描画処理のフック、ゲームファイルの変更、プレイ画面の解析、ゲーム通信の傍受を行う機能はありません。プレイヤーの入力の代行、ゲーム操作の自動化、アンチチートの回避も行いません。

## ローカルデータと異常終了時の復元

- **プロファイル**は実行ファイルと同じフォルダーの `profiles.json` とそのバックアップに保存されます。ゲーム名、実行ファイルのパス、プリセット、モニターの割り当て、ショートカットが含まれる場合があります。共有コードと `.evpreset` にはゲーム名、プリセット名、設定値、有効な効果が含まれます。実行ファイルのパス、モニターの割り当て、ショートカットは含まれません。共有前に名前を確認してください。[Sharing.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Sharing.cs) | [Transfer.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Transfer.cs)
- **復元用の記録**として、変更前の値とモニターの識別情報を `%LOCALAPPDATA%\hongdol\EasyVibrance\recovery-v1.json` に保存します。別プロセスの `EasyVibrance.exe --watch` がアプリの終了を待ち、異常終了時に復元を試みます。モニターの切断、HDR、ドライバーのエラーで復元が遅れる場合があります。ファイルを消さずにモニターを再接続し、必要に応じて SDR に戻してからアプリを再起動してください。[Recovery.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Recovery.cs)
- **診断ログ**は `%LOCALAPPDATA%\hongdol\EasyVibrance\logs` に保存されます。バージョン、日時、プロセス ID、スレッド ID、内部イベント、エラーのスタックトレースを含みます。公開する前に内容を確認してください。[AppLog.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/AppLog.cs)

## 通信と更新

自動更新は既定で有効です。設定でオフにしても手動で確認できます。更新の確認前にプロセス名を調べ、登録済みのゲームが起動している場合は確認を延期します。HTTPS で `api.github.com` から最新リリースの情報を取得し、新しいバージョンの ZIP をダウンロードすることがあります。GitHub にはユーザーエージェントに含まれるアプリのバージョンと、IP アドレスなどの通常の接続情報が伝わります。更新機能はプロセス一覧、プロファイル、ログを送信しません。

ZIP の SHA-256 を GitHub が提供する値と照合し、内容とバージョンを検証します。自動更新は通常、トレイメニューからアプリを終了するときに適用されます。外部リンクをクリックすると既定のブラウザーで開きます。

ZIP のダウンロード時に許可するリダイレクト先は `release-assets.githubusercontent.com` と `objects.githubusercontent.com` のみです。更新ファイルは実行ファイルと同じ場所にある `.easyvibrance-update` フォルダーに保存されます。

[UpdatePanel.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/UpdatePanel.cs) | [ReleaseFeed.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/ReleaseFeed.cs) | [Installer.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Installer.cs) | [Artwork.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Artwork.cs)

## v1.1.1 の検証方法

実行ファイルは未署名です。PowerShell で `Get-FileHash .\EasyVibrance-win-x64.zip -Algorithm SHA256` を実行し、以下の配布 ZIP のハッシュ値と比較してください。一致すれば、ダウンロードしたファイルが配布物と同一であることを確認できます。

```text
4323f68e3783accd4523246e6019830864897839c4eeadaeb26f82536be7f929
```

Windows で Git、PowerShell、.NET Framework 4.7.2 以降を使います。ビルド前に HEAD が `5b11033e830fa3a4e06a9815aa367d03902f4461` であることを確認してください。[build.ps1](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/build.ps1) は NuGet から依存パッケージを取得し、ハッシュ値を検証します。ローカルでのビルド結果は配布 ZIP と異なる場合があります。

```powershell
git clone --branch v1.1.1 --depth 1 https://github.com/hongdol/EasyVibrance.git
Set-Location EasyVibrance
git rev-parse HEAD
.\build.ps1 -Test
.\build.ps1 -Staging
```

[Windows マニフェスト](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/EasyVibrance.manifest) | [サードパーティーに関する表記](notices/Components.md)
