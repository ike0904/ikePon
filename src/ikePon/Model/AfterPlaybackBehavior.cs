namespace ikePon.Model;

public enum AfterPlaybackBehavior
{
    Stop,            // そのまま終了（デフォルト）。フェードアウト ON なら終了位置でちょうど消えるようにフェードアウト
    FreezeLastFrame, // 最終フレームで止める（MOVIE のみ有効）
    Loop,            // ループ再生（SE は無効）
    FadeOut          // 旧形式（v2.1.1 以前）。読み込み時に Stop + PadSettings.FadeOut=true へ変換する（v2.1.2〜）。
                     // 映像ウィンドウへは「そのまま終了＋フェードアウト ON」をこの値で渡す（PlaybackController.VideoAfterOf）
}
