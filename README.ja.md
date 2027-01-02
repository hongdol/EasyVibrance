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
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/dark-ja.png">
    <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/dashboard-ja.png" width="840" alt="EasyVibrance 1.6.0 で Escape from Tarkov の「夜間」プリセットとショートカット Ctrl + Shift + F8 を表示した画面">
  </picture>
</p>

<p align="center">
  <a href="TRANSPARENCY.ja.md">技術情報とアンチチートに関する注意点</a>
</p>

## はじめに

Windows x64 と .NET Framework 4.7.2 以降が必要です。初回起動時のゲーム一覧は空です。

1. **アプリを起動する**　[最新の ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) を「ドキュメント」など書き込み可能なフォルダーにすべて展開し、展開先の `EasyVibrance.exe` を起動します。初回は韓国語で表示されます。地球アイコンの横の **한국어** をクリックし、**日本語** を選ぶと設定が保存されます。
2. **ゲームを登録する**　**ゲームを追加** をクリックし、**実行中のプロセス** からゲーム本体を選びます。タルコフの場合はランチャーではなく `EscapeFromTarkov.exe` を選びます。ゲームを起動していない場合は **実行ファイルを選択** を使います。ゲーム名は空欄でも自動で設定されます。最後に **ゲームを追加** をクリックします。
3. **色を調整する**　ゲームとプリセットを選びます。最初はすべての効果がオフです。スライダーを動かすとその効果がオンになり、値が自動保存されます。モニターが複数ある場合は、右上の **対象モニター** も確認してください。
4. **ゲームで確認する**　**ゲームごとに自動適用** をオンにしてゲームに戻ります。`Alt + Tab` でデスクトップや未登録のアプリに切り替えると元の色に戻り、ゲームに戻ると再びプリセットが適用されます。

最初のゲームを追加したら、ショートカットを設定してサンプル画像で試せます。**両方を保存** で「元の色」と「鮮やか」（彩度 +20）が作成され、「元の色」が選択されます。**スキップ** すると既定のプリセットだけが残ります。

`F1` で **設定** を開き、ダークモードを有効にしたり、左下のリンクを非表示にしたりできます。

> [!TIP]
> 昼用のプリセットを選び、**複製** して夜用に調整します。**ゲーム内ショートカット** をオンにして、各プリセットの横に表示されたキーで切り替えてみましょう。初期設定は `Ctrl + Alt + 1` ～ `Ctrl + Alt + 9` です。

## 彩度の差が見えない場合やガンマが元に戻る場合

- **NVIDIA の彩度** — ドライバーによっては 2 と 3 のように隣り合う値が同じ段階に対応します。プリセットには入力した値を保存し、画面には最も近い対応値を適用して結果を確認します。
- マウスを動かしながら NVIDIA の彩度を切り替えるとゲームが一瞬止まる場合は、トレイから終了し、`EasyVibrance.exe --cursor-pacing` で起動してください。ポインターが表示されているときは約 220 ミリ秒間動きを確認します。早めに止まれば変更を早め、動き続ける場合は最大 400 ミリ秒待ちます。ゲームが Windows のポインターを非表示にしている場合は待ち時間を短縮します。通常起動で解除できます。
- **SDR のガンマ** — 数秒で元に戻る場合は、色補正アプリを確認してください。DisplayCAL Profile Loader では、[例外設定](https://hub.displaycal.net/forums/topic/quick-question-about-profile-loader-exceptions/)に対象ゲームの実行ファイルを追加し、灰色のオプションを選ぶと、ゲームが終了するまで補正の読み込みが停止します。EasyVibrance は他のアプリの設定を変更しません。

## HDR がオフでも彩度だけが変わる場合

**色の状態** で画面ごとの出力モードと前回の適用結果を確認できます。選択項目の数はプリセットの設定数です。保留中でも編集できます。

Windows の自動色管理（ACM）はアプリの色をモニターに合わせます。有効な場合、明るさ、コントラスト、ガンマの調整は既定で一時停止します。

**色の状態 → 互換モードを設定** で **自動色管理の互換モード（試験的）** をオンにして保存します。自動色管理が有効で個別に識別できる画面で使用できます。HDR とは別に、画面とプリセットごとに保存されます。

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/auto-color-ja.png" width="840" alt="Windows の自動色管理で調整できる項目と互換モードの設定">
</p>

彩度だけを変える場合は設定を変える必要はありません。互換モードでも変わらない場合は **色が変わらないとき** を開くと、Windows の設定を一時的に変える理由と戻し方を確認できます。

読み取ったガンマが異なると調整を停止します。ゲームを終了し、DisplayCAL などでゲームの例外設定を確認してから再起動してください。アプリは Windows や補正ソフトの設定を変更しません。画面で効果を確認してください。復元が保留された場合は元の画面と色モードに戻してください。

## HDR で彩度だけが変わる場合

Windows の HDR がオンのとき、初期設定では **明るさ、コントラスト、ガンマ** の調整を行いません。**彩度** は NVIDIA または AMD Radeon のドライバーが対応する画面で個別に調整できます。元のガンマ補正を維持したい場合は、彩度だけをオンにしてください。

起動時に **HDR が有効です** と表示されたら、上部のモニター番号を確認してください。**HDR 互換モードを有効にする方法** を開くと手順が表示されます。**確認** を押しても案内が閉じるだけで、Windows の HDR 設定やプリセットは変わりません。

1. ゲームとプリセットを選び、右上の **対象モニター** にあるモニター番号をクリックします。既定のショートカットは `Ctrl + M` です。
2. **メイン**、**すべて**、**個別に選択** から適用範囲を選びます。**識別** をクリックすると各画面に番号が表示されます。
3. 対象の画面で **HDR 互換モード（試験版）** をオンにし、**保存** をクリックします。設定はプリセットごと、モニターごとに保存されます。試したい効果をオンにしてゲームで確認してください。

<details>
<summary><strong>HDR の案内、モニター設定とトラブルシューティング</strong></summary>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/hdr-guide-ja.png" width="840" alt="EasyVibrance 1.6.0 — メインモニターの HDR 設定手順を開いた画面">
</p>

案内を非表示にするには **今後表示しない** にチェックを入れ、**確認** を押します。× で閉じると選択は保存されません。直後に **元に戻す** を押すか、**設定 → 画面の案内を再表示** を選ぶと、次回の起動時から再び案内が表示されます。

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/hdr-ja.png" width="840" alt="EasyVibrance 1.6.0 の「夜間」プリセットでメインモニターだけに HDR 互換モードを設定した例">
</p>

- **項目が表示されない場合**　Windows の **設定 → システム → ディスプレイ** で対象の画面の HDR がオンか確認し、アプリでもその画面を選びます。アプリがモニターを識別し、HDR が有効と確認できる必要があります。複製表示の場合はすべての画面で HDR の確認が必要です。
- **設定値が一致しても画面が変わらない場合**　ドライバーが指定した値を返しても、実際の表示に反映されないことがあります。値の確認に失敗した場合は、元のガンマへの復元を試み、今回の HDR 調整を中止します。

NVIDIA の SDR 複製表示と HDR・SDR の拡張表示で動作を確認しました。拡張表示では両画面の彩度と SDR 画面のガンマの復元を確認しました。AMD 実機と HDR の切り替えは未検証です。

</details>

## 更新前に変更点を確認する

上部のバージョン番号をクリックすると、更新の有無を確認できます。**バージョン別の変更点** で過去のバージョンを選ぶと、その内容を読めます。

- **変更点を読む**　新しいバージョンの通知で **主な変更点** の矢印を押すと、詳細が開きます。**更新履歴** で以前のバージョンと比較したら、**戻る** を押します。
- **今すぐ更新する**　**インストールして再起動** を選ぶと、設定とプリセットを保持したまま EasyVibrance が再起動します。
- **更新を保留する**　**後で** を選ぶか通知を閉じると、アプリの終了時にそのバージョンはインストールされません。上部のバージョン番号から再度開くか、次回起動時に選べます。HDR の案内もある場合は、対象モニターの横の **設定方法** から開けます。

<details>
<summary><strong>更新画面、トレイでの動作とファイルの検証</strong></summary>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/updates-ja.png" width="840" alt="EasyVibrance 1.6.0 — 更新の確認結果とバージョン別の変更点">
</p>

次の画像は 1.6.0 での更新通知の例です。**1.6.1 は説明用の架空のバージョンです。**

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/56ec87d01aa0858f1e3a34e6498079965cc91c25/assets/ready-ja.png" width="840" alt="EasyVibrance 1.6.0 — 主な変更点と「後で」「インストールして再起動」を表示した更新通知の例">
</p>

- 自動更新は既定でオンです。 登録したアプリがバックグラウンドで動作中でも、手動で最新版を確認できます。更新がある場合は表示されたアプリを終了し、画面の復元後に再試行してください。`.easyvibrance-update` は更新用の作業フォルダーです。存在するだけで更新が停止することはありません。
- トレイだけで使用している場合、通知画面は開きません。更新を保留していなければ、トレイの **終了** で検証済みの更新をインストールします。メイン画面の × はアプリをトレイに隠すだけです。
- **検証の詳細** でダウンロードした ZIP の照合値（SHA-256）を確認できます。実行ファイルは未署名です。検証に失敗した場合、現在のバージョンとプリセットはそのまま残ります。**再試行** を押して再度確認してください。

</details>

## よく使う操作

| 目的 | 操作 |
| --- | --- |
| キーの確認と変更 | ボタンにマウスを合わせるとキーが表示されます。アプリのキーは `F1` で **設定** を開いて変更します。選択中のプリセットのキーは右上のボタンか `Ctrl + K` で設定できます。 |
| 元の色と比較 | **プリセットを追加** で作成した直後は、すべての効果がオフです。そのプリセットに切り替えると元の色を確認できます。効果をオフにしても数値は残ります。 |
| 一時停止 | **ゲームごとに自動適用** をオフにすると、色の調整とゲーム内でのプリセット切り替えが停止します。 |
| 並べ替え | ゲームやプリセットを目的の位置にドラッグします。 |
| 画面ごとに色を変える | 初期設定はメインモニターです。**色の調整** の上のモニターボタン → **個別に選択** で画面ごとにプリセットを選び、**保存** します。ショートカットで複数の画面の設定を一度に切り替えられます。 |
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
<summary><strong>設定のバックアップと別の PC への移行</strong></summary>

設定は実行ファイルと同じフォルダーの `profiles.json` に保存されます。別の PC に移行する際は、このファイルもコピーしてください。共有コードにはショートカットやモニターの割り当ては含まれません。

</details>

<details>
<summary><strong>画面の復元と診断ログ</strong></summary>

タスクマネージャーに表示される 2 つのプロセスのうち、片方は異常終了時に保存済みのプリセットを変更せずに画面の復元を試みます。 画面を識別できない場合は適用と復元を保留します。復元時に彩度とガンマを個別に確認し、最後の確認後に外部で変更された値は維持します。元の画面と SDR または HDR モードに戻して再試行してください。 復元中は `recovery-v1.json` と関連ファイルを削除しないでください。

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
