・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---


---

## 作業記録 (v3.5.0 / 2027-01-01)

### 残っていた未コミットの整理 ※プロンプト直接指示（2027-01-03）
- 「未コミットは記憶にない。必要なら残す、いらないなら消す」
  - src/ikePon/obj/（53 ファイル）: ビルドのたびに作り直される中間ファイルで、.gitignore の obj/ より前に登録されていたため追跡されていた → git rm --cached で管理から外した（手元のファイルはそのまま。ビルドには影響なし）
  - 作業フォルダ直下の shot.png（v3.4.0 のメイン画面のスクリーンショット、2027-01-01）: 撮影の残り → tmp/shot_v340_main.png へ移した（git の外）

### 利用者が消した古いリリースを git からも消す ※プロンプト直接指示（2027-01-03）
- 「古いリリースはこちらで消すことがある。消した場合は git からも消して。他のアプリも同様」→ 全プロジェクトを調べ、手元で消えていたのは ikePon だけ（release/ の ikePon270・290・300・310・320・330・340 のフォルダと 300・310・320・340 の zip）。git add -u release でコミット＆プッシュ。共通の claude.md にも書いた

### ストアの材料を tmp/store へ ※プロンプト直接指示（2027-01-03、ikeSlideShow の作業から）
- 「docs/store の内容は tmp 内に移動して。git 共有したくないため。他のアプリも同様。メモっておいて」→ docs/store/ を tmp/store/ へ移し、git の管理から外した（git rm --cached。過去の履歴には残っている）。共通の claude.md のストアの項にも「tmp/store に置く。docs/store には置かない」と書いた

### tmp/ を履歴からも消す ※プロンプト直接指示

- 「完全に消しておいて」→ tmp/ が履歴にあった 4 つ（ikePon・NayuStamp・game-music-emu-morokoshi・morokoshi）で、複製（clone --mirror）の上で git filter-branch（index-filter で tmp を外す、--prune-empty、タグも）→ GitHub に強制プッシュ → 手元は reset --mixed で新しい履歴に合わせ（未コミットの変更はそのまま）、reflog を消して gc。コミットの ID はすべて変わった（タグも付け直し）
- 失敗と戻し: morokoshi で複製のミラー設定のまま push --all したため GitHub の master が消えた → すぐ元の master を上げ直し、書き換えた master・main をブランチを指定して強制プッシュ。game-music-emu-morokoshi では手元だけにあった元プロジェクトのタグ 0.6.5 が上がったので消した
- 残るもの: morokoshi の stash 2 件は古いコミットを指すので、手元に古い履歴が残る（消していない）。GitHub は古いコミットを ID 直打ちでしばらく表示できることがある（完全に消すには GitHub のサポートへの依頼が必要）

### tmp/ を git の管理から外す ※プロンプト直接指示

- 「tmp ファイルはすべて外して。他のプロジェクトも同様。メモっておいて」→ ClaudeCode 配下の git のプロジェクト 7 つ（ManekiProject・NayuStamp・etc・game-music-emu-morokoshi・ikePon・ikeSlideShow・morokoshi）で、.gitignore に tmp/ を入れ、git rm -r --cached tmp（ファイルはローカルに残す）→ コミット・プッシュ（NayuStamp はリモートが無いのでコミットだけ）。ikePon は 17 ファイル、NayuStamp 22、game-music-emu-morokoshi 3、morokoshi 1 が外れた（過去のコミットには残る）
- ikePon の .gitignore の tmp/x_post.txt の行は tmp/ に置き換えた
- 共通 claude.md のフォルダ構成に「tmp/ は git で管理しない」を追記（元の写しを .bak）

### X の宣伝ポスト ※プロンプト直接指示

- 「X の宣伝ポスト、日本語と英語」→ 案を作って tmp/x_post.txt に保存（日本語 重み 272、英語 271 / 280）。投稿は利用者
- 最初の案は「140 文字」を普通の文字数で数えていた → X の仕様を確かめた（重み付けで 280、英数字 1・日本語 2・URL は 23）。共通 claude.md（C:\Users\ike09\.claude\CLAUDE.md、元の写しを .bak）のストアの節にメモ

### BOOTH・itch.io に YouTube のリンク ※プロンプト直接指示

- 「YouTube へのリンクを BOOTH（日本語）、itch（英語）に追加」→ 本文の冒頭の説明のあと・主な機能の前に置いた（booth_ja.txt・itch_en.txt も。元の写しを .bak）
  - BOOTH: 【紹介動画（YouTube）】 https://youtu.be/F6jrMyw5mOM 。確認のうえ「公開で保存する」
  - itch.io: 太字の [Video (YouTube)] と https://youtu.be/eyeJQWQRJRE のリンク。「Gameplay video or trailer」欄にも URL を入れた（ページの上部に埋め込み）。確認のうえ Save
  - 公開ページでリンク（itch は埋め込みも）を確認

### YouTube の説明の読み仮名 ※プロンプト直接指示

- 利用者が YouTube の説明文の「いけぽん」を「イケポン」に変えた → youtube_ja.txt の説明文も同じに（タグの「いけぽん」は検索用にそのまま）
- 「BOOTH も変えて」→ booth_ja.txt の商品名・本文を「イケポン」に。編集ページも書き換えたが、「公開で保存する」は利用者が押した
- 「タグは書き足しで」→ YouTube（日本語版）のタグの最後に「イケポン」を足して保存（「いけぽん」も残す）。youtube_ja.txt も同じに

### YouTube の公開と説明の URL ※プロンプト直接指示

- 利用者が確認して日英 2 本を公開し、旧版（_pyazXn3Kto）は利用者が削除 → youtube_ja.txt から旧版の URL を消し、youtube_*.txt を公開済みに
- 「https:// を付けて」→ 付けると「1 回限りの確認」のメッセージで受け付けられない（保存せず元に戻した）。機能の利用資格を見ると中級者向けは有効で、上級者向け（動画による確認か身分証明書）が未確認。「時間がかかりそうなので https 追加は私がやります」→ 利用者に任せた

### 紹介動画: MIDI の図・英語のサムネイル・YouTube（非公開）・tmp の整理 ※プロンプト直接指示

- 「MIDI コントローラーとキーボードの紹介ページ、2 つの画像が段違い。縦中央寄せに」→ make_graphics.py / make_graphics_en.py で 2 枚の縦の真ん中を y 565 にそろえ、日英とも合成し直した
- 「サムネ、英語も」→ tmp/promo_video/thumb/make_thumb_en.py → thumb_en.png（「For Events & Stage Shows」「Cue Player」、v3.5.0 の英語のメイン画面、FREE・Windows）
- 「日英ともに YouTube に非公開で」「文言は BOOTH や itch を参考に、URL リンクなど」→ docs/store/youtube_ja.txt（元の写しを .bak）・youtube_en.txt に題名・説明・目次・タグ・設定をまとめ、Chrome の YouTube Studio から非公開でアップロード。日本語 https://youtu.be/F6jrMyw5mOM 、英語 https://youtu.be/eyeJQWQRJRE 。サムネイル・タグ・子ども向けでない・改変コンテンツなし・言語・カテゴリ（科学と技術）も設定
  - ブラウザから渡せるのは 10 MB までなので、2 パスで 10 MB 未満にした tmp/promo_video/upload/ を上げた
  - 説明の https:// 付きの URL は「1 回限りの確認」をしていないチャンネルでは入れられない → https:// を外した文字で入れた（確認後に差し替える）
  - 「同じ URL にできる？」→ 画面・字幕が日英で違うので別の動画に（YouTube の多言語音声は音声だけの差し替え）
- 「promo_video 内のゴミを削除、次回修正に必要なものは残す」→ 確認用の画像・v1〜v5 の台本・収録・合成・古いナレーション・.bak・控えの settings などを消した。v6・英語版の作り方一式・素材・完成品（旧版 ikepon_promo_ja.mp4 も）は残した
- 「tmp の不要ファイルを削除」→ 確認用の画像、決まった案の見本（keybadge_samples・talk_mock・talk_samples・wave_samples・slideshow_mock）、dist_debug_leftovers、ui_test の撮影画像を消した。ui_test の道具、check（1 バンクの確認用）、asio_buzz_investigation、アイコンの元（ikepon_icon.xcf・Gemini の画像）は残した

### 紹介動画 英語版 ※プロンプト直接指示

- 「英語版。低音ボイスの男性がいい気がするが、海外受けの良い声で任せます」→ tmp/promo_video/ikepon_promo_en.mp4（126.5 秒）
- 声: Kokoro TTS（kokoro-onnx、Apache 2.0。モデルは tmp/promo_video/kokoro/）の am_michael（アメリカ英語の男性、落ち着いた低め。F0 の中央 118 Hz）。男性 8 声を試し、音声認識で確かめて選んだ（もっと低い am_onyx は 89 Hz、試聴用 kokoro/sample_*.wav）。ikePon の読みは音素で「イケポン」（ˌikɛpˈɔn）
- 台本: make_narration_en.py の LINES（日本語版の 13 場面を英語に）。文ごとに作って 0.6 秒の間でつなぎ、文の頭の時刻を sentences.txt に。check_asr_en.py で全文が台本どおりに聞き取れることを確認
- 画面: ikePon を英語の画面で、demo/demo6_en.ikp（make_demo_en.py。バンク名・パッド名を英語に、PIC は quiz_title_en.png）、ドラッグ用は demo/Assets（Jingle.mp3・Event BGM/）。収録は run_record_en.ps1 → record_demo_en.py（v6 の写し、言葉の位置を英語の文に）、絵は make_graphics_en.py（gfx_en/。エンドカードは itch.io を先に、クレジットは Kokoro）、合成は compose_en.py（字幕・機能名は Segoe UI）
- エクスプローラーの画面は Windows が日本語なので日本語のまま

### 紹介動画 v6: 右の列の並び ※プロンプト直接指示

- 「画面右側は上から 機能名・DISPLAY・キーボード押しなど の順に」→ compose_v6.py だけの変更（録り直しなし）。機能名のパネルをメイン画面の上端にそろえて置き、動画ウィンドウはその下へずらして重ねる（動画ウィンドウを囲む赤枠も同じだけずらす）。キーは動画ウィンドウの下のパネルの真ん中。場面 3 のエクスプローラーは録画の位置のまま（動画ウィンドウの下の端に少し重なる）
- 「キー操作を表示している右中央部分、背景の四角は不要」→ キーの所のパネル（四角と影）を消した。機能名のパネルはそのまま

### 紹介動画 v6 の直し（利用者の指摘） ※プロンプト直接指示

- 関西っぽい所（ドラッグアンドドロップ・左側にそのまま対応・「何かあっても」の行）は、FIXES の pat / seq の指定をやめてアクセントの位置だけ決め（新しい "acc"）、東京式に寄せる処理に任せた。「マウス」が高すぎる → 頭高の 1 拍目の持ち上げを弱め、マウスは平板に
- 文の切れ目（。）の間を 0.6 秒にそろえ（一呼吸）、字幕も文の頭の時刻（narration_v6/sentences.txt）で切り替える。場面の間は詰めた（LEAD 0.5・TAIL 0.6）
- 続けて押すキー（表示の出るもの）は 1.5 秒以上空ける
- 文: 「別途出力する動画ウィンドウ」「映像の中身を小窓で」。フォルダのドロップはバンクのボタンへ（パッドに落とすとスライドショーになるため）、文も「フォルダをバンクのボタンにドロップすれば」に
- 配置: メイン画面と動画ウィンドウを四隅に余白を取ってずらして置き、合成で窓だけ切り抜いて影付きで背景に重ねる。字幕の帯を狭く、機能名・キーは動画ウィンドウの下のパネル（キーは下寄り）
- カーソルの待機位置を窓の間の隙間に（合成で背景になるので映らない）
- 出来上がり 125.2 秒。音声認識で「別途」が「ベッド」と取られる（声で確かめてもらう）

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
