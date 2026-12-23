namespace ikePon.Model;

/// <summary>再生中タップ。Stop はフェードアウト ON ならフェードアウト、OFF ならカットアウト（v2.1.2〜）。
/// CutOut は旧形式（v2.1.1 以前）。読み込み時に Stop へ変換する。JSON は数値で保存されるため値の順番は変えない。</summary>
public enum TapBehavior { Stop, CutOut, PauseResume }
