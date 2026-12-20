<h1 align="center">EasyVibrance</h1>

<p align="center"><a href="README.md">English</a> &nbsp;·&nbsp; <a href="README.ko.md">한국어</a> &nbsp;·&nbsp; <strong>日本語</strong> &nbsp;·&nbsp; <a href="README.ru.md">Русский</a></p>

<p align="center">
  <strong>ゲームごとに好みの色合いを。ゲームを離れたら元の画面に。</strong><br>
  ゲームのウィンドウがアクティブになると、保存した明るさ・コントラスト・ガンマ・彩度を自動で適用します。
</p>

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip"><img src="https://img.shields.io/badge/Windows_x64-Download_ZIP-7258E8?style=for-the-badge&amp;labelColor=202639" alt="Windows x64 版の最新 ZIP をダウンロード"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest"><img src="https://img.shields.io/github/v/release/hongdol/EasyVibrance?style=for-the-badge&amp;color=57E0C3&amp;labelColor=202639&amp;label=Release" alt="最新バージョンと変更点"></a>
</p>

<p align="center">
  <img src="assets/dashboard-ja.png" width="840" alt="EasyVibrance で Escape from Tarkov の夜間プリセットとショートカットを設定する画面">
</p>

## はじめに

1. [最新の ZIP](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) を書き込み可能なフォルダーに展開し、`EasyVibrance.exe` を起動します。
2. 一覧からゲームを選びます。未登録の場合は **ゲームを追加** から実行ファイルを選択してください。
3. **＋ プリセットを追加** を押し、必要な項目だけ調整します。変更は自動で保存されます。

> [!TIP]
> 昼用のプリセットを **複製** して夜用に調整してみましょう。右上でそれぞれにショートカットを割り当てると、プレイ中に切り替えられます。

## よく使う操作

| 目的 | 操作 |
| --- | --- |
| 言語を変更 | 上部の地球アイコンの横にある言語名を押し、**日本語** を選んで **保存** します。 |
| 並べ替え | ゲームやプリセットを目的の位置にドラッグします。 |
| 画面ごとに色を変える | **対象モニター → 個別に選択** で各画面のプリセットを選びます。 |
| 共有 | **エクスポート** でコードや `.evpreset` ファイルを共有できます。受け取ったファイルはアプリにドロップします。 |
| トレイに隠す | <kbd>×</kbd> または <kbd>Alt</kbd> + <kbd>F4</kbd> を押します。トレイアイコンをクリックすると再表示できます。 |
| 終了 | トレイアイコンを右クリックし、**終了** を選びます。 |

## 補足情報

<details>
<summary><strong>GPU と HDR の対応状況</strong></summary>

Windows x64 と .NET Framework 4.7.2 以降が必要です。彩度は、対象画面で NVIDIA または AMD Radeon のドライバーが対応している場合に調整できます。SDR を確認できない場合、明るさ・コントラスト・ガンマの調整は保留されます。

元のガンマ補正を維持するには **彩度だけ** をオンにしてください。他の色補正アプリは先に終了してください。NVIDIA の SDR 複製表示で動作を確認しました。AMD 実機、拡張表示、HDR の切り替えは未検証です。

</details>

<details>
<summary><strong>設定の保存と更新</strong></summary>

設定は実行ファイルと同じフォルダーの `profiles.json` に保存されます。別の PC に移行する際は、このファイルもコピーしてください。共有コードにはショートカットやモニターの割り当ては含まれません。

上部のバージョン番号を押すと、アプリ内で更新の確認とインストールができます。自動更新がオンの場合、トレイで **終了** を選ぶと検証済みの更新が適用されます。実行ファイルは未署名です。

</details>

<details>
<summary><strong>画面の復元と診断ログ</strong></summary>

タスクマネージャーに同じアプリが 2 つ表示される場合、片方は画面の復元用です。色が戻らない場合は、モニターの接続と SDR 設定を元に戻し、アプリを再起動してください。復元が終わるまで `recovery-v1.json` を削除しないでください。

<kbd>Win</kbd> + <kbd>R</kbd> を押し、下記のパスを入力すると `app.log` を確認できます。ログは自動送信されません。

```text
%LOCALAPPDATA%\hongdol\EasyVibrance\logs
```

</details>

<details>
<summary><strong>ソースからのビルド</strong></summary>

Windows の PowerShell でリポジトリのルートに移動し、次のコマンドを実行します。テスト用の実行ファイルは `out/staging` に出力されます。

```powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Staging
```

</details>

---

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/issues">不具合を報告</a> ·
  <a href="notices/Components.md">サードパーティーに関する表記</a>
</p>

<p align="center">
  <a href="https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1">CHZZK</a> ·
  <a href="https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol">YouTube</a> ·
  <a href="https://discord.com/invite/AJQpqnF7Qp">Discord</a> ·
  <a href="https://github.com/hongdol">Hongdol GitHub</a>
</p>
