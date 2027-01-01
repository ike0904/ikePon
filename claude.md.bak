・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---


---

## 作業記録 (v3.5.0 / 2027-01-01)

### YouTube 用の紹介動画（日本語版）の作り直し ※プロンプト直接指示

- 「スクリーン 2 は自由に使って」「メイン画面と画像表示画面を 1 画面に（GIF のように）」「下の隙間に文字」「スライドショーにも対応」「VOICEVOX の声が不自然じゃないか自力で確認・修正」「いまのボイスも関西イントネーションになりがち」→ tmp/promo_video に v6 を作った（ikepon_promo_ja_v6.mp4、138.6 秒。tmp は git の外）
- 台本 13 場面（小窓・スライドショーを追加）。ナレーションは make_narration_v6.py。関西っぽさは VOICEVOX が句の頭を下げきらないのが原因と見て、東京式に寄せる処理（tokyo_pass）と確認用の check_accent.py・check_asr.py（音声認識）を追加。「小窓」の読み間違い（しょうまど）、「開演前」「本番前」「空いている」の句の割れ、「話すとき」の頭高なども直した
- 収録は record_demo_v6.py / run_record_v6.ps1（v3.5.0 の Release、上のモニターにメイン画面と DISPLAY を並べて録画・録音）。合成は compose_v6.py
- 気付いたこと: 収録の流れの中だけ、ロゴ動画のパッドの小窓が出るまで 6 秒ほどかかる（単独ではすぐ出る。原因は未特定）。動画では場面 6 をタイトル画像のパッドで見せた

### BOOTH のページの改善 ※プロンプト直接指示

- 「BOOTH は？」→ itch.io と同じ観点で確認。タグは 4 つ（イベント・イベント用・イベント運営・ポン出し）、本文は itch と同じく途中の改行で文が割れていた。案を見せて確認（タグは「今の 4 つ＋6 つ追加」、本文は「進めてよい」）
- タグ 10 個: 今の 4 つ＋ Windows・フリーソフト（おすすめタグから）・音響・効果音・BGM・クイズ
- 本文: 途中で割れていた 8 か所を 1 文 1 行に（booth_ja.txt も。「便利」の後ろに「。」）。BOOTH の本文は文字だけなので見出しは【 】のまま
- 「公開で保存する」→ 公開ページでタグ 10 個・本文を確認

### itch.io のページの改善 ※プロンプト直接指示

- 指摘（タグ 0 個・短い説明が空・説明文の途中の改行・見出しが普通の文字・カバーがロゴだけ）→ 案を見せて確認（「全部進めてよい」）
- タグ 10 個: audio, sound-effects, music, video, midi, quiz, streaming, trivia, background-music（itch.io の候補にある語）＋ soundboard。短い説明は itch_en.txt の案
- 説明文: 途中で割れていた 8 か所を 1 文 1 行に（itch_en.txt も。文面は同じ）、見出し 7 つを <strong> で太字に
- カバー画像: docs/store/cover_en.png（630×500。ロゴ＋「ikePon」＋「Cue Player for Events」＋パッド画面。docs/store/gen_cover.py で作る）
- Save → 公開ページ（タグ・太字・1 文 1 行・ikePon350.zip）と作者ページ（短い説明・カバー）で確認

### itch.io・BOOTH の更新 ※プロンプト直接指示

- 確認のうえ（AskUserQuestion で「進めてよい」）
- itch.io: `butler push release\ikePon350.zip ike0904/ikepon:windows --userversion 3.5.0`（ビルド #3016058）。編集ページでファイルの表示名を ikePon350.zip に、説明文を itch_en.txt に差し替え、使用中の GIF を 2 枚目に。itch.io のスクリーンショットは 3 MB までなので、幅 960・12fps の docs/store/screenshot_inuse_en_itch.gif（2.2 MB）を作って使った。Save して公開ページで確認
- BOOTH: 使用中の GIF（日本語、4.7 MB）を商品画像の 2 枚目に（ドラッグ）、本文を booth_ja.txt に差し替え。作品ファイルは利用者がドロップして ikePon350.zip に差し替え（ikePon330.zip のチェックを外す）。「公開で保存する」→ 公開ページで本文・ファイルを確認

### v3.5.0 リリース ※プロンプト直接指示

- 「これを 3.5.0 としてリリースビルド、マニュアルも更新。2 つのストアにあげる」「3.4 は非公開なので履歴まとめる」→ 公開版のため、v3.4.0〜v3.4.4 の作業記録を消去（内容は git 履歴・仕様書のバージョン履歴に残っている）
- マニュアル: 表紙・題名を v3.5。中身の小窓の説明に「Windows で再生できない動画（HEVC, 10bit など）は VLC で（コマを間引く）」。更新履歴は v3.4.0 の行を v3.5.0 の 1 行にまとめ、小窓の VLC・PIC のあと MOV が押せない不具合の修正を足した（日英）
- 仕様書のバージョン履歴に v3.5.0、ストアの紹介文を ikePon350.zip に・更新履歴の v3.4.0 を v3.5.0 に
- メイン画面の写真を撮り直し（日英。タイトルが v3.5.0）。Debug（無音）で scratchpad の abc.ikp の写し、撮影の間だけ settings.json を変えて戻した
- 使用中の様子の GIF（docs/store/screenshot_inuse_ja.gif / _en.gif、元の動画 inuse_*.mp4）を v3.5.0 で撮り直し。「1 バンクだけの ikp つかって」→ バンク名・色はそのままで、ほかのバンクのパッドを空にした写しで（読み込みが速い）
- **Release publish**: `dotnet publish src/ikePon/ikePon.csproj -c Release -o release/ikePon350`（ikeSlideShow はコミット済みの a5bcab1）。gen_pdf.py で PDF を作ってリリースフォルダに入れ、`release/ikePon350.zip` を作成（54.6 MB）。起動してタイトルが v3.5.0 になることを確認。publish で dist が Release になるので Debug を --no-incremental で作り直した
