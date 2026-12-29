#!/usr/bin/env python3
"""
マニュアル用の説明図を生成する。
使い方: python gen_manual_figs.py

出力:
  pic/pad_anatomy.png / pad_anatomy_en.png … 4.5 パッドボタンの見方（日本語 / 英語）
  pic/pc_keys_pad.png                       … 5.1 パッドキーの配置（日英共通）
  pic/pc_keys_bank.png                      … 7.1 バンクキーの配置（日英共通）
"""

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT_DIR = Path(__file__).parent / "pic"
S = 2

F = "C:/Windows/Fonts/"
FONT_JP_B = F + "meiryob.ttc"
FONT_JP_R = F + "meiryo.ttc"
FONT_UI_B = F + "segoeuib.ttf"
FONT_SYM  = F + "seguisym.ttf"
FONT_MONO = F + "consolab.ttf"


def font(path, size): return ImageFont.truetype(path, int(size * S))


def text_size(d, t, f):
    b = d.textbbox((0, 0), t, font=f)
    return b[2] - b[0], b[3] - b[1], b


def draw_center(d, cx, cy, t, f, fill):
    w, h, b = text_size(d, t, f)
    d.text((cx - w / 2 - b[0], cy - h / 2 - b[1]), t, font=f, fill=fill)


# ═══════════════════════════════════════════════════════════
# 4.5 パッドボタンの見方
# ═══════════════════════════════════════════════════════════
PAD_TEXT = {
    "ja": {
        "name": "司会紹介",
        "items": [("カテゴリ", "MOV, PIC, BGM, SE"),
                  ("一時停止", "緑 = 再生中タップで一時停止、薄い = 停止。クリックで切り替え"),
                  ("音量", "パッド個別の音量"),
                  ("フェードイン", "明るい ＜ = ON、薄い ＜ = OFF。クリックで切り替え"),
                  ("フェードアウト", "明るい ＞ = ON、薄い ＞ = OFF。クリックで切り替え"),
                  ("再生終了位置での挙動", "クリックで切り替え（下の表を参照）"),
                  ("表示名", "空欄ならファイル名"),
                  ("時間表示", "現在位置と長さ。ドラッグ・ホイールでシーク"),
                  ("キーバッジ", "対応する PC キー。クリックで背景色を切り替え"),
                  ("プログレスバー", "クリックした位置へシーク")],
        "font_b": FONT_JP_B, "font_r": FONT_JP_R,
    },
    "en": {
        "name": "MC Intro",
        "items": [("Category", "MOV, PIC, BGM, SE"),
                  ("Pause", "Green = tap while playing pauses, dim = stops. Click to toggle"),
                  ("Volume", "Per-pad volume"),
                  ("Fade In", "Bright < = ON, dim < = OFF. Click to toggle"),
                  ("Fade Out", "Bright > = ON, dim > = OFF. Click to toggle"),
                  ("At End Position", "Click to change (see the table below)"),
                  ("Display name", "File name if left blank"),
                  ("Time display", "Position and length. Drag or use the wheel to seek"),
                  ("Key badge", "Matching PC key. Click to change the background color"),
                  ("Progress bar", "Click to seek to that position")],
        "font_b": FONT_UI_B, "font_r": F + "segoeui.ttf",
    },
}

C_MARK = (220, 60, 40)


def marker(d, cx, cy, n, r=13):
    d.ellipse([cx - r * S, cy - r * S, cx + r * S, cy + r * S], fill=C_MARK, outline=(255, 255, 255), width=2 * S)
    draw_center(d, cx, cy - S, str(n), font(FONT_UI_B, 15), (255, 255, 255))


def render_pad(lang):
    T = PAD_TEXT[lang]
    W, H = 1500 * S, 370 * S
    img = Image.new("RGB", (W, H), (255, 255, 255))
    d = ImageDraw.Draw(img)

    # パッド本体（再生中＝黄色枠）
    pw, ph = 380 * S, 300 * S
    px, py = 30 * S, 35 * S
    d.rounded_rectangle([px, py, px + pw, py + ph], radius=8 * S, fill=(22, 58, 22), outline=(255, 210, 0), width=3 * S)

    f_badge = font(FONT_UI_B, 14)
    cat = (px + 12 * S, py + 12 * S, px + 62 * S, py + 38 * S)
    d.rounded_rectangle(cat, radius=3 * S, fill=(60, 60, 60))
    draw_center(d, (cat[0] + cat[2]) / 2, (cat[1] + cat[3]) / 2, "BGM", f_badge, (80, 140, 230))
    tap = (px + 68 * S, py + 12 * S, px + 98 * S, py + 38 * S)
    d.rounded_rectangle(tap, radius=3 * S, fill=(60, 60, 60))
    tcx, tcy = (tap[0] + tap[2]) / 2, (tap[1] + tap[3]) / 2
    # 一時停止バッジ ‖（ON = 緑 #44CC44）
    for dx in (-3.5, 3.5):
        d.rectangle([tcx + (dx - 1.5) * S, tcy - 7 * S, tcx + (dx + 1.5) * S, tcy + 7 * S], fill=(68, 204, 68))
    vol_c = (px + pw / 2, py + 25 * S)
    draw_center(d, *vol_c, "100%", font(FONT_MONO, 15), (255, 255, 255))
    aft = (px + pw - 42 * S, py + 12 * S, px + pw - 12 * S, py + 38 * S)
    d.rounded_rectangle(aft, radius=3 * S, fill=(70, 70, 70))
    draw_center(d, (aft[0] + aft[2]) / 2, (aft[1] + aft[3]) / 2, "↻", font(FONT_SYM, 18), (210, 210, 210))
    # フェードアウトバッジ（＞ デクレッシェンド。ON = 明るい）
    fout = (aft[0] - 32 * S, aft[1], aft[0] - 6 * S, aft[3])
    d.rounded_rectangle(fout, radius=3 * S, fill=(70, 70, 70))
    ocx, ocy = (fout[0] + fout[2]) / 2, (fout[1] + fout[3]) / 2
    d.line([(ocx - 5 * S, ocy - 6 * S), (ocx + 5 * S, ocy), (ocx - 5 * S, ocy + 6 * S)],
           fill=(210, 210, 210), width=2 * S, joint="curve")
    # フェードインバッジ（＜ クレッシェンド。ON = 明るい）
    fin = (fout[0] - 32 * S, aft[1], fout[0] - 6 * S, aft[3])
    d.rounded_rectangle(fin, radius=3 * S, fill=(70, 70, 70))
    fcx, fcy = (fin[0] + fin[2]) / 2, (fin[1] + fin[3]) / 2
    d.line([(fcx + 5 * S, fcy - 6 * S), (fcx - 5 * S, fcy), (fcx + 5 * S, fcy + 6 * S)],
           fill=(210, 210, 210), width=2 * S, joint="curve")
    name_c = (px + pw / 2, py + ph / 2 - 6 * S)
    draw_center(d, *name_c, T["name"], font(T["font_b"], 26), (255, 255, 255))
    time_c = (px + 70 * S, py + ph - 38 * S)
    draw_center(d, *time_c, "1:12 / 9:08", font(FONT_MONO, 15), (255, 255, 255))
    key = (px + pw - 40 * S, py + ph - 50 * S, px + pw - 14 * S, py + ph - 24 * S)  # 正方形（v2.6.0〜 アプリのキー表示と同じ）
    d.rounded_rectangle(key, radius=3 * S, fill=(68, 68, 68), outline=(106, 106, 106), width=S)
    draw_center(d, (key[0] + key[2]) / 2, (key[1] + key[3]) / 2, "1", font(FONT_UI_B, 17), (240, 240, 240))
    bar_y0, bar_y1 = py + ph - 14 * S, py + ph - 4 * S
    d.rectangle([px + 4 * S, bar_y0, px + pw - 4 * S, bar_y1], fill=(15, 35, 15))
    d.rectangle([px + 4 * S, bar_y0, px + 4 * S + (pw - 8 * S) * 0.13, bar_y1], fill=(255, 210, 0))

    # 番号マーカー（要素に重ならない位置）
    nw, _, _ = text_size(d, T["name"], font(T["font_b"], 26))
    marks = [
        ((cat[0] + cat[2]) / 2, cat[3] + 16 * S),          # 1 カテゴリ
        (tcx, tap[3] + 16 * S),                            # 2 タップ
        (vol_c[0] + 46 * S, vol_c[1]),                     # 3 音量
        (fcx, fin[3] + 16 * S),                            # 4 フェードイン
        (ocx, fout[3] + 16 * S),                           # 5 フェードアウト
        ((aft[0] + aft[2]) / 2, aft[3] + 16 * S),          # 5 再生終了位置での挙動（4 と同じ高さ）
        (name_c[0] - nw / 2 - 22 * S, name_c[1]),          # 5 表示名
        (time_c[0], time_c[1] - 24 * S),                   # 6 時間
        ((key[0] + key[2]) / 2, key[1] - 18 * S),          # 7 キー
        (px + pw * 0.55, (bar_y0 + bar_y1) / 2 - 2 * S),   # 8 プログレスバー
    ]
    for i, (mx, my) in enumerate(marks):
        marker(d, mx, my, i + 1)

    # 説明一覧（右側）
    f_t = font(T["font_b"], 20)
    f_s = font(T["font_r"], 17)
    lx = px + pw + 40 * S
    ly = py + 2 * S
    step = (ph - 4 * S) / len(T["items"])
    right = 0
    for i, (title, sub) in enumerate(T["items"]):
        y = ly + i * step
        marker(d, lx + 13 * S, y + 19 * S, i + 1, r=12)
        d.text((lx + 34 * S, y + 1 * S), title, font=f_t, fill=(20, 20, 20))
        tw, _, _ = text_size(d, title, f_t)
        d.text((lx + 34 * S + tw + 14 * S, y + 4 * S), sub, font=f_s, fill=(100, 100, 100))
        right = max(right, lx + 34 * S + tw + 14 * S + text_size(d, sub, f_s)[0])

    img = img.crop((0, 0, int(right + 24 * S), H))
    name = "pad_anatomy.png" if lang == "ja" else "pad_anatomy_en.png"
    img.save(OUT_DIR / name, optimize=True)
    print(f"  -> pic/{name} ({img.width}x{img.height})")


# ═══════════════════════════════════════════════════════════
# 5.1 / 7.1 PC キー配置（JIS 配列のメイン部）
# ═══════════════════════════════════════════════════════════
ROWS = [
    (0.0,  list("1234567890-^") + ["\u00A5"]),
    (0.5,  list("QWERTYUIOP@[")),
    (0.75, list("ASDFGHJKL;:]")),
    (1.25, list("ZXCVBNM,./\\")),
]
PAD_KEYS = {k: i + 1 for i, k in enumerate("1234QWERASDFZXCV")}
BANK_KEYS = {"U": "A", "I": "B", "O": "C", "P": "D", "J": "E", "K": "F", "L": "G", ";": "H"}  # v2.6.0〜

C_PAD, C_PADTXT = (255, 236, 160), (90, 70, 0)
C_BANK = (225, 135, 25)


def render_keys(mode, out_name):
    k = 62 * S      # キーの大きさ
    gap = 6 * S
    unit = k + gap
    margin = 20 * S
    cols = max(off + len(keys) for off, keys in ROWS)
    W = int(margin * 2 + cols * unit)
    H = int(margin * 2 + len(ROWS) * unit)
    img = Image.new("RGB", (W, H), (255, 255, 255))
    d = ImageDraw.Draw(img)
    f_cap  = font(FONT_UI_B, 13)
    f_big  = font(FONT_UI_B, 24)
    f_none = font(FONT_UI_B, 17)

    for r, (off, keys) in enumerate(ROWS):
        for c, ch in enumerate(keys):
            x = margin + (off + c) * unit
            y = margin + r * unit
            box = [x, y, x + k, y + k]
            if mode == "pad" and ch in PAD_KEYS:
                d.rounded_rectangle(box, radius=7 * S, fill=C_PAD, outline=(170, 140, 40), width=S * 2)
                d.text((x + 7 * S, y + 4 * S), ch, font=f_cap, fill=C_PADTXT)
                draw_center(d, x + k / 2 + 6 * S, y + k / 2 + 6 * S, str(PAD_KEYS[ch]), f_big, C_PADTXT)
            elif mode == "bank" and ch in BANK_KEYS:
                d.rounded_rectangle(box, radius=7 * S, fill=C_BANK, outline=(170, 95, 10), width=S * 2)
                d.text((x + 7 * S, y + 4 * S), ch, font=f_cap, fill=(255, 255, 255))
                draw_center(d, x + k / 2 + 6 * S, y + k / 2 + 6 * S, BANK_KEYS[ch], f_big, (255, 255, 255))
            else:
                d.rounded_rectangle(box, radius=7 * S, fill=(240, 240, 240), outline=(200, 200, 200), width=S)
                draw_center(d, x + k / 2, y + k / 2, ch, f_none, (175, 175, 175))

    img.save(OUT_DIR / out_name, optimize=True)
    print(f"  -> pic/{out_name} ({img.width}x{img.height})")


if __name__ == "__main__":
    render_pad("ja")
    render_pad("en")
    render_keys("pad", "pc_keys_pad.png")
    render_keys("bank", "pc_keys_bank.png")
