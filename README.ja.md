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
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/main/assets/dashboard-ja.png?v=1.1.1" width="840" alt="EasyVibrance 1.1.1 で Escape from Tarkov の「夜間」プリセットとショートカット Ctrl + Shift + F8 を表示した画面">
</p>

<p align="center">
  <a href="TRANSPARENCY.ja.md">技術情報とアンチチートに関する注意点</a>
</p>

## はじめに

初回は韓国語で表示されます。地球アイコンの横の **한국어** をクリックし、**日本語** を選んでください。すぐに反映され、自動で保存されます。

1. [最新の ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) を書き込み可能なフォルダーにすべて展開し、`EasyVibrance.exe` を起動します。
2. **ゲームを追加** で **実行中のプロセス** を検索するか、**実行ファイルを選択** でゲームの `.exe` を指定します。ゲーム名は空欄にすると自動で設定されます。
3. 既存のプリセットを調整するか、**＋ プリセットを追加** で新しく作成します。新しいプリセットはすべての効果がオフです。スライダーを動かすとその効果がオンになり、変更が自動保存されます。
4. ゲームに戻って色を確認します。デスクトップや未登録のアプリに切り替えると元の色に戻ります。

**F1** で設定を開き、アプリのショートカットを変更できます。ボタンにマウスを合わせるとキーが表示されます。ゲーム中のプリセット切り替えキーは別に設定します。

> [!TIP]
> 昼用のプリセットを **複製** して夜用に調整してみましょう。同じゲームにプリセットが 2 つ以上あると、プレイ中にショートカットで切り替えられます。初期設定は `Ctrl + Alt + 1` ～ `Ctrl + Alt + 9` で、右上から変更できます。

## よく使う操作

| 目的 | 操作 |
| --- | --- |
| 元の色と比較 | すべての効果をオフにしたプリセットを作り、ショートカットで切り替えます。効果をオフにしても数値は残ります。 |
| 一時停止 | **ゲームごとに自動適用** をオフにすると、色の調整とショートカットの両方が停止します。 |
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
- 他の色補正アプリを終了します。初期設定では HDR 時に明るさ、コントラスト、ガンマの調整をスキップします。

</details>

<details>
<summary><strong>GPU と HDR の対応状況</strong></summary>

Windows x64 と .NET Framework 4.7.2 以降が必要です。彩度は、対象画面で NVIDIA または AMD Radeon のドライバーが対応している場合に調整できます。明るさ、コントラスト、ガンマは標準で SDR 時に調整します。

プリセットの**対象モニター**で画面ごとに **HDR 互換モード（試験版）** をオンにします。複製表示では全画面で HDR の確認が必要です。設定値が一致しても、ドライバーによっては画面に反映されません。確認に失敗すると元のガンマへの復元を試み、今回の調整を停止します。

元のガンマ補正を維持するには **彩度だけ** をオンにしてください。NVIDIA の SDR 複製表示で動作を確認しました。AMD 実機、拡張表示、HDR の切り替えは未検証です。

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
