<h1 align="center">EasyVibrance</h1>

<p align="center"><a href="https://github.com/hongdol/EasyVibrance/blob/main/README.md">English</a> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ko.md">한국어</a> &nbsp;&nbsp; <strong>日本語</strong> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ru.md">Русский</a></p>

<p align="center">
  <strong>ゲームごとに好みの色合いを。ゲームを離れたら元の画面に。</strong><br>
  ゲームのウィンドウがアクティブになると、保存した明るさ、コントラスト、ガンマ、彩度を自動で適用します。
</p>

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip"><img src="https://img.shields.io/badge/Windows_x64-Download_ZIP-7258E8?style=for-the-badge&amp;labelColor=202639" alt="Windows x64 版の最新 ZIP をダウンロード"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest"><img src="https://img.shields.io/github/v/release/hongdol/EasyVibrance?style=for-the-badge&amp;color=57E0C3&amp;labelColor=202639&amp;label=Release" alt="最新バージョンと変更点"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases"><img src="https://img.shields.io/github/downloads/hongdol/EasyVibrance/total?style=for-the-badge&amp;color=78B9FF&amp;labelColor=202639&amp;label=Downloads" alt="全リリースの累計ダウンロード数"></a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/e8eade46397c8b2db04c4ae12beff74aa61f056f/assets/dashboard-ja.png" width="840" alt="EasyVibrance 1.4.0 で Escape from Tarkov の「夜間」プリセットとショートカット Ctrl + Shift + F8 を表示した画面">
</p>

<p align="center">
  <a href="TRANSPARENCY.ja.md">技術情報とアンチチートに関する注意点</a>
</p>

## はじめに

Windows x64 と .NET Framework 4.7.2 以降が必要です。初回起動時のゲーム一覧は空です。

1. **アプリを起動する**　[最新の ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) を「ドキュメント」など書き込み可能なフォルダーにすべて展開し、展開先の `EasyVibrance.exe` を起動します。初回は韓国語で表示されます。地球アイコンの横の **한국어** をクリックし、**日本語** を選ぶと設定が保存されます。
2. **ゲームを登録する**　**ゲームを追加** をクリックし、**実行中のプロセス** からゲーム本体を選びます。タルコフの場合はランチャーではなく `EscapeFromTarkov.exe` を選びます。ゲームを起動していない場合は **実行ファイルを選択** を使います。ゲーム名は空欄でも自動で設定されます。最後に **ゲームを追加** をクリックします。
3. **色を調整する**　ゲームとプリセットを選びます。最初はすべての効果がオフです。スライダーを動かすとその効果がオンになり、値が自動保存されます。モニターが複数ある場合は、右下の **対象モニター** も確認してください。
4. **ゲームで確認する**　**ゲームごとに自動適用** をオンにしてゲームに戻ります。`Alt + Tab` でデスクトップや未登録のアプリに切り替えると元の色に戻り、ゲームに戻ると再びプリセットが適用されます。

> [!TIP]
> 昼用のプリセットを選び、**複製** して夜用に調整します。**ゲーム内ショートカット** をオンにして、各プリセットの横に表示されたキーで切り替えてみましょう。初期設定は `Ctrl + Alt + 1` ～ `Ctrl + Alt + 9` です。

## HDR で彩度だけが変わる場合

Windows の HDR がオンのとき、初期設定では **明るさ、コントラスト、ガンマ** の調整を行いません。**彩度** は NVIDIA または AMD Radeon のドライバーが対応する画面で個別に調整できます。元のガンマ補正を維持したい場合は、彩度だけをオンにしてください。

1. ゲームとプリセットを選び、右下の **対象モニター** にあるモニター番号をクリックします。既定のショートカットは `Ctrl + M` です。
2. **メイン**、**すべて**、**個別に選択** から適用範囲を選びます。**識別** をクリックすると各画面に番号が表示されます。
3. 対象の画面で **HDR 互換モード（試験版）** をオンにし、**保存** をクリックします。設定はプリセットごと、モニターごとに保存されます。試したい効果をオンにしてゲームで確認してください。

<details>
<summary><strong>HDR の設定画面とトラブルシューティング</strong></summary>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/e8eade46397c8b2db04c4ae12beff74aa61f056f/assets/hdr-ja.png" width="840" alt="EasyVibrance 1.4.0 の「夜間」プリセットでメインモニターだけに HDR 互換モードを設定した例">
</p>

- **項目が表示されない場合**　Windows の **設定 → システム → ディスプレイ** で対象の画面の HDR がオンか確認し、アプリでもその画面を選びます。アプリがモニターを識別し、HDR が有効と確認できる必要があります。複製表示の場合はすべての画面で HDR の確認が必要です。
- **設定値が一致しても画面が変わらない場合**　ドライバーが指定した値を返しても、実際の表示に反映されないことがあります。値の確認に失敗した場合は、元のガンマへの復元を試み、今回の HDR 調整を中止します。

NVIDIA の SDR 複製表示で動作を確認しました。AMD 実機、拡張表示、HDR の切り替えは未検証です。

</details>

## よく使う操作

| 目的 | 操作 |
| --- | --- |
| キーの確認と変更 | ボタンにマウスを合わせるとキーが表示されます。アプリのキーは `F1` で **設定** を開いて変更します。選択中のプリセットのキーは右上のボタンか `Ctrl + K` で設定できます。 |
| 元の色と比較 | **プリセットを追加** で作成した直後は、すべての効果がオフです。そのプリセットに切り替えると元の色を確認できます。効果をオフにしても数値は残ります。 |
| 一時停止 | **ゲームごとに自動適用** をオフにすると、色の調整とゲーム内でのプリセット切り替えが停止します。 |
| 並べ替え | ゲームやプリセットを目的の位置にドラッグします。 |
| 画面ごとに色を変える | 初期設定はメインモニターです。**色の調整** の下のモニターボタン → **個別に選択** で画面ごとにプリセットを選び、**保存** します。ショートカットで複数の画面の設定を一度に切り替えられます。 |
| 別のゲームにコピー | プリセットを選び、**複製** → **コピー先のゲーム** でゲームを選択し、**コピー** を押します。モニターごとに参照する色のプリセットもコピーされます。 |
| 共有 | **エクスポート** でコードや `.evpreset` ファイルを共有します。受け取ったファイルはアプリにドロップします。 |
| コードを使う | **インポート** でコードを貼り付け、**コードを確認** を押して取り込み先のゲームを選びます。 |
| トレイに隠す | <kbd>×</kbd> または <kbd>Alt</kbd> + <kbd>F4</kbd> を押します。トレイアイコンをクリックすると再表示できます。 |
| 終了 | トレイアイコンを右クリックし、**終了** を選びます。 |

## 補足情報

<details>
<summary><strong>ゲーム中に色が変わらないときは？</strong></summary>

- 登録した `.exe` がゲーム画面を開くことを確認し、そのウィンドウをアクティブにします。
- **ゲームごとに自動適用** と使いたい効果をオンにします。キーで切り替える場合は **ゲーム内ショートカット** もオンにします。
- 対象モニターを確認します。Windows の複製表示では複数の画面を 1 つとして扱います。個別に調整するには **拡張** を選びます。
- 他の色補正アプリを終了します。

</details>

<details>
<summary><strong>設定の保存と更新</strong></summary>

設定は実行ファイルと同じフォルダーの `profiles.json` に保存されます。別の PC に移行する際は、このファイルもコピーしてください。共有コードにはショートカットやモニターの割り当ては含まれません。

上部のバージョン番号から**バージョン別の変更点**を確認し、更新をチェックできます。自動更新は初期設定でオンです。トレイだけで使用する場合は **終了** 時に検証済みの更新を適用します。アプリの操作中にゲームや画面の復元で通知が保留されている間はインストールしません。

アプリがアクティブになると **インストールして再起動** または **後で** を選べます。「後で」を選ぶか通知を閉じた場合、そのバージョンは終了時にインストールされません。上部のバージョン番号から再度開くか、次回の起動時に選択してください。実行ファイルは未署名です。

</details>

<details>
<summary><strong>画面の復元と診断ログ</strong></summary>

タスクマネージャーに表示される 2 つのプロセスのうち、片方はアプリの異常終了時に画面設定を復元します。保存済みのプリセットは変わりません。色が戻らない場合は、モニターを再接続し、変更前の SDR または HDR モードに戻してください。次回起動時に復元を再試行します。復元が終わるまで `recovery-v1.json` を削除しないでください。

<kbd>Win</kbd> + <kbd>R</kbd> を押し、下記のパスを入力すると `app.log` を確認できます。ログは自動送信されません。

```text
%LOCALAPPDATA%\hongdol\EasyVibrance\logs
```

</details>

<details>
<summary><strong>ソースからのビルド</strong></summary>

リポジトリのルートで Windows PowerShell から実行します。`-Test` と `-Preview` の出力先は `out/tests` です。`-Staging` でビルドしたアプリは `out/staging` に生成されます。

```powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Staging
```

</details>

---

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/issues">不具合を報告</a> &nbsp;&nbsp;
  <a href="notices/Components.md">サードパーティーに関する表記</a>
</p>

<p align="center">
  <a href="https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1">CHZZK</a> &nbsp;&nbsp;
  <a href="https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol">YouTube</a> &nbsp;&nbsp;
  <a href="https://discord.com/invite/AJQpqnF7Qp">Discord</a> &nbsp;&nbsp;
  <a href="https://github.com/hongdol">Hongdol GitHub</a>
</p>
