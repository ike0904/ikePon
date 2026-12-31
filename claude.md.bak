・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---


---

## 作業記録 (v3.1.0 / 2026-12-30)

### v3.1.0 マニュアル追補（更新履歴の v2.6.0 を v2.7.0 に） ※プロンプト直接指示

- 「2.6.0 も世に出してないので 2.7.0 にまとめて」→ 更新履歴（日英）の v2.6.0 の行を v2.7.0 の 1 行にまとめた（12 項目。後の版で変わった LOCK・FULL SCREEN・DISPLAY のキーは外し、Y/N ボタン・右クリックのキャンセル・MIDI の FULL SCREEN と DISPLAY の廃止は「その他軽微な修正」へ）。itch.io の紹介文の v2.7.0 の行も合わせた
- exe は変えていないので、PDF と zip を作り直してタグ v3.1.0 を付け直した

### v3.1.0 マニュアル追補（キーボード図の Ctrl+D） ※プロンプト直接指示

- 「Ctrl+D ってマニュアルに記載なくない？」「あ、キーボード図ね」→ 12 章の「Ctrl を押しながら」の図（pc_keys_ctrl.png / _en）に D（詳細 / Details）が無かった。gen_manual_figs.py に足して作り直した（ほかの図は変わらず）
- 「書き漏れも直しておいて」→ 7.5 バンク右クリックメニューの「詳細設定...」に `Ctrl+D` を追記（日英）
- exe は変えていないので、PDF を作り直して release/ikePon310 と zip を上書きし、タグ v3.1.0 を付け直した

### v3.1.0 リリース ※プロンプト直接指示

- 「v3.1.0 でリリースして。3.0.0 は世に出していないので、履歴はまとめて」→ 公開版のため、v3.0.0〜v3.0.14 の作業記録を消去（内容は git 履歴・仕様書のバージョン履歴に残っている）
- 「release フォルダを作ってリリースバージョンはそちらで管理することにしたい。過去のものも移動して。これは他のアプリでも共通。ikeSlideShow もそうしておいて」
  - dist/ にあった ikePon270・290・300 と zip を release/ へ git mv。手元で消されていた ikePon190〜260・280（と zip）は git からも外した（中身は git 履歴に残っている）
  - dist/ は Debug・Release のビルドの出力先として .gitignore に（csproj の OutputPath は dist のまま）
  - gen_pdf.py は csproj のバージョンから release/ikePon{版} を決めて、あれば PDF をコピー（ikeSlideShow と同じ作り）
  - 共通の claude.md（C:\Users\ike09\.claude\CLAUDE.md）のフォルダ構成・PyInstaller・マニュアルの節を release/ に直し、テンプレートの gen_pdf.py も release/ を探すように。ikeSlideShow も同じように移した（ikeSlideShow 側の claude.md に記録）
- **マニュアル更新**（日英）: 表紙・題名を v3.1。KEYPAD の読み込み表示、HEIC / HEIF と写真の向き、パッド詳細設定（`Ctrl+D`、映像の回転、動画を静止画にする、先頭のフレームの 0:00.00、試聴）、PIC の回転ボタン、右クリックの詳細設定に `Ctrl+D`、波形（静止画にした動画の止める位置、リセット）、STANDBY PIC の右クリック、長い曲・大きな動画の裏の読み込み、プリロード上限の説明、ショートカット一覧に `Ctrl+D`。前からあった「通常時は `0.00.00`」の誤りを `0:00.00` に
- 更新履歴は v3.0.0 の行を v3.1.0 の 1 行にまとめた（日英）
- パッド詳細設定の画面写真を撮り直し（日英。行が増えたため 426×655）。撮影は Debug（無音）と v3.0.0 のときの abc.ikp の写し。メイン画面は見た目が変わっていないので撮り直していない。settings.json は撮影後に元に戻した
- ストアの紹介文（BOOTH・itch.io）を ikePon310.zip に、試聴・静止画・写真の向きと HEIC・裏の読み込みを追記。itch.io の更新履歴は v3.0.0 の行を v3.1.0 に
- **Release publish**: `dotnet publish src/ikePon/ikePon.csproj -c Release -o release/ikePon310`（ikeSlideShow はコミット済みの v0.2.7）。PDF を入れて `release/ikePon310.zip` を作成。exe は 27.8MB、起動してタイトルが v3.1.0 になることを確認
