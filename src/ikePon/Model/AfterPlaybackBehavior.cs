namespace ikePon.Model;

public enum AfterPlaybackBehavior
{
    Stop,            // そのまま終了（デフォルト）。フェードアウト ON なら終了位置でちょうど消えるようにフェードアウト
    FreezeLastFrame, // 最終フレームで止める（MOVIE のみ有効）
    Loop,            // ループ再生（SE は無効）
    FadeOut,         // 旧形式（v2.1.1 以前）。読み込み時に Stop + PadSettings.FadeOut=true へ変換する（v2.1.2〜）。
                     // 映像ウィンドウへは「そのまま終了＋フェードアウト ON」をこの値で渡す（PlaybackController.VideoAfterOf）
    PlayNext         // 次の同じカテゴリのパッドを再生（v2.3.1〜。SE は無効）。終わり方は「そのまま終了」と同じ。
                     // 同じバンクの同じカテゴリの次のパッド（左→右・上→下、16 番の次は 1 番）を続けて出す
}
