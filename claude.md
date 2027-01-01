・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---


---

## 作業記録 (v3.5.0 / 2027-01-01)

### v3.5.0 リリース ※プロンプト直接指示

- 「これを 3.5.0 としてリリースビルド、マニュアルも更新。2 つのストアにあげる」「3.4 は非公開なので履歴まとめる」→ 公開版のため、v3.4.0〜v3.4.4 の作業記録を消去（内容は git 履歴・仕様書のバージョン履歴に残っている）
- マニュアル: 表紙・題名を v3.5。中身の小窓の説明に「Windows で再生できない動画（HEVC, 10bit など）は VLC で（コマを間引く）」。更新履歴は v3.4.0 の行を v3.5.0 の 1 行にまとめ、小窓の VLC・PIC のあと MOV が押せない不具合の修正を足した（日英）
- 仕様書のバージョン履歴に v3.5.0、ストアの紹介文を ikePon350.zip に・更新履歴の v3.4.0 を v3.5.0 に
- メイン画面の写真を撮り直し（日英。タイトルが v3.5.0）。Debug（無音）で scratchpad の abc.ikp の写し、撮影の間だけ settings.json を変えて戻した
- 使用中の様子の GIF（docs/store/screenshot_inuse_ja.gif / _en.gif、元の動画 inuse_*.mp4）を v3.5.0 で撮り直し。「1 バンクだけの ikp つかって」→ バンク名・色はそのままで、ほかのバンクのパッドを空にした写しで（読み込みが速い）
- **Release publish**: `dotnet publish src/ikePon/ikePon.csproj -c Release -o release/ikePon350`（ikeSlideShow はコミット済みの a5bcab1）。gen_pdf.py で PDF を作ってリリースフォルダに入れ、`release/ikePon350.zip` を作成（54.6 MB）。起動してタイトルが v3.5.0 になることを確認。publish で dist が Release になるので Debug を --no-incremental で作り直した
