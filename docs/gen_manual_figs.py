#!/usr/bin/env python3
"""
マニュアル用の説明図を生成する。
使い方: python gen_manual_figs.py

出力:
  pic/pad_anatomy.png / pad_anatomy_en.png … 4.5 パッドボタンの見方（日本語 / 英語）
  pic/pc_keys_pad.png                       … 5.1 パッドキーの配置（日英共通）
  pic/pc_keys_bank.png                      … 7.1 バンクキーの配置（日英共通）
  pic/pc_keys_all.png / pc_keys_all_en.png  … 12 キーボード全体（通常）
  pic/pc_keys_ctrl.png / pc_keys_ctrl_en.png … 12 キーボード全体（Ctrl を押しながら）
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


# ═══════════════════════════════════════════════════════════
# 12 キーボード全体の配置（v2.6.0〜。通常 / Ctrl を押しながら、日本語 / 英語）
# ═══════════════════════════════════════════════════════════
# (キー表記, x 位置, 幅, 行)  単位はキー 1 個分。行 0 = ファンクション、行 5 = スペースの段
FULL_KEYS = []
def _row(r, x, items):
    for cap, w in items:
        FULL_KEYS.append((cap, x, w, r))
        x += w
_row(0, 0, [("Esc", 1)])
_row(0, 2, [(f"F{i}", 1) for i in range(1, 5)])
_row(0, 6.5, [(f"F{i}", 1) for i in range(5, 9)])
_row(0, 11, [(f"F{i}", 1) for i in range(9, 13)])
_row(1, 0, [("半/全", 1)] + [(c, 1) for c in "1234567890-^"] + [("¥", 1), ("BS", 1)])
_row(2, 0, [("Tab", 1.5)] + [(c, 1) for c in "QWERTYUIOP@["])
_row(3, 0, [("Caps", 1.75)] + [(c, 1) for c in "ASDFGHJKL;:]"])
_row(4, 0, [("Shift", 2.25)] + [(c, 1) for c in "ZXCVBNM,./\\"] + [("Shift ", 1.75)])
_row(5, 0, [("Ctrl", 1.5), ("Win", 1), ("Alt", 1), ("無変換", 1.25), ("Space", 4.5), ("変換", 1.25),
            ("かな", 1.25), ("Alt ", 1), ("Menu", 1), ("Ctrl ", 1.25)])
ENTER = ("Enter", 13.75, 1.25, 2)  # 2 段分の高さ
_row(1, 15.5, [("Ins", 1), ("Home", 1), ("PgUp", 1)])
_row(2, 15.5, [("Del", 1), ("End", 1), ("PgDn", 1)])
_row(4, 16.5, [("↑", 1)])
_row(5, 15.5, [("←", 1), ("↓", 1), ("→", 1)])

C_CUT, C_FADE, C_PAUSE = (200, 40, 40), (40, 80, 200), (40, 150, 60)
C_LOCK, C_SCR, C_TALK = (140, 30, 30), (30, 110, 60), (20, 150, 200)
C_STBY = (30, 60, 120)  # STANDBY PIC（紺。画面のボタンと同じく TALK と同じ系統の色、v2.9.3〜）
C_YES, C_NO = (225, 95, 95), (95, 125, 225)
C_ARROW, C_EDIT, C_VIEW = (130, 80, 190), (90, 90, 100), (70, 110, 150)
C_FILE, C_CTRL, C_UNDO = (55, 90, 160), (60, 60, 60), (30, 130, 130)

FULL_TEXT = {
    "ja": {
        "font": FONT_JP_B,
        "normal": {
            "Esc": (["ALL", "CUT"], C_CUT), "Space": (["ALL FADE"], C_FADE), "Enter": (["PAUSE"], C_PAUSE),
            "7": (["LOCK"], C_LOCK), "8": (["FULL", "SCRN"], C_SCR), "9": (["DISP", "LAY"], C_SCR), "0": (["STBY", "PIC"], C_STBY),
            "M": (["TALK"], C_TALK), "Y": (["はい"], C_YES), "N": (["いいえ"], C_NO),
            "F11": (["全画面"], C_VIEW), "Del": (["削除"], C_EDIT),
            "↑": (["音量", "+"], C_ARROW), "↓": (["音量", "−"], C_ARROW),
            "←": (["戻る"], C_ARROW), "→": (["進む"], C_ARROW),
        },
        "ctrl": {
            "Ctrl": (["Ctrl"], C_CTRL), "Ctrl ": (["Ctrl"], C_CTRL),
            "N": (["新規"], C_FILE), "O": (["開く"], C_FILE), "S": (["保存"], C_FILE), "Q": (["終了"], C_FILE),
            "Z": (["元に", "戻す"], C_UNDO), "Y": (["やり", "直し"], C_UNDO), "E": (["設定"], C_FILE),
            "0": (["初期", "サイズ"], C_VIEW),
            "R": (["名前"], C_EDIT), "D": (["詳細"], C_EDIT), "X": (["カット"], C_EDIT), "C": (["コピー"], C_EDIT), "V": (["ペー", "スト"], C_EDIT),
        },
        "legend_normal": [("パッド 1〜16", [C_PAD]), ("バンク A〜H", [C_BANK]),
                          ("ALL CUT, ALL FADE, PAUSE", [C_CUT, C_FADE, C_PAUSE]), ("LOCK, FULL SCREEN, DISPLAY, STANDBY PIC", [C_LOCK, C_SCR, C_STBY]),
                          ("TALK", [C_TALK]), ("確認の Y / N", [C_YES, C_NO]), ("メイン画面の全画面", [C_VIEW]),
                          ("削除（マウスを乗せたパッド・バンク）", [C_EDIT]),
                          ("マウスを乗せたパッドの音量・再生位置（波形の上では拡大・縮小・スクロール）", [C_ARROW])],
        "legend_ctrl": [("ファイル・設定", [C_FILE]), ("元に戻す・やり直し", [C_UNDO]), ("メイン画面を初期サイズに戻す", [C_VIEW]), ("編集（マウスを乗せたパッド・バンク）", [C_EDIT])],
    },
    "en": {
        "font": FONT_UI_B,
        "normal": {
            "Esc": (["ALL", "CUT"], C_CUT), "Space": (["ALL FADE"], C_FADE), "Enter": (["PAUSE"], C_PAUSE),
            "7": (["LOCK"], C_LOCK), "8": (["FULL", "SCRN"], C_SCR), "9": (["DISP", "LAY"], C_SCR), "0": (["STBY", "PIC"], C_STBY),
            "M": (["TALK"], C_TALK), "Y": (["YES"], C_YES), "N": (["NO"], C_NO),
            "F11": (["Full", "screen"], C_VIEW), "Del": (["Delete"], C_EDIT),
            "↑": (["Vol", "+"], C_ARROW), "↓": (["Vol", "−"], C_ARROW),
            "←": (["Back"], C_ARROW), "→": (["Fwd"], C_ARROW),
        },
        "ctrl": {
            "Ctrl": (["Ctrl"], C_CTRL), "Ctrl ": (["Ctrl"], C_CTRL),
            "N": (["New"], C_FILE), "O": (["Open"], C_FILE), "S": (["Save"], C_FILE), "Q": (["Exit"], C_FILE),
            "Z": (["Undo"], C_UNDO), "Y": (["Redo"], C_UNDO), "E": (["Set-", "tings"], C_FILE),
            "0": (["Reset", "size"], C_VIEW),
            "R": (["Re-", "name"], C_EDIT), "D": (["Det-", "ails"], C_EDIT), "X": (["Cut"], C_EDIT), "C": (["Copy"], C_EDIT), "V": (["Paste"], C_EDIT),
        },
        "legend_normal": [("Pads 1–16", [C_PAD]), ("Banks A–H", [C_BANK]),
                          ("ALL CUT, ALL FADE, PAUSE", [C_CUT, C_FADE, C_PAUSE]), ("LOCK, FULL SCREEN, DISPLAY, STANDBY PIC", [C_LOCK, C_SCR, C_STBY]),
                          ("TALK", [C_TALK]), ("Y / N for confirmations", [C_YES, C_NO]), ("Main window full screen", [C_VIEW]),
                          ("Delete (pad or bank under the mouse)", [C_EDIT]),
                          ("Volume and position of the pad under the mouse (zoom and scroll over the waveform)", [C_ARROW])],
        "legend_ctrl": [("File, settings", [C_FILE]), ("Undo, redo", [C_UNDO]), ("Reset main window size", [C_VIEW]), ("Edit (pad or bank under the mouse)", [C_EDIT])],
    },
}


def render_full_keys(lang, layer, out_name):
    T = FULL_TEXT[lang]
    k = 60 * S
    gap = 6 * S
    unit = k + gap
    margin = 20 * S
    cols = 18.5
    W = int(margin * 2 + cols * unit - gap)
    rows_y = [margin + r * unit + (10 * S if r > 0 else 0) for r in range(6)]  # ファンクションの段だけ少し離す
    img = Image.new("RGB", (W, 2000 * S), (255, 255, 255))
    d = ImageDraw.Draw(img)
    f_cap = font(FONT_UI_B, 12)
    f_cap_jp = font(FONT_JP_B, 11)
    f_none = font(FONT_UI_B, 14)
    f_none_jp = font(FONT_JP_B, 12)
    f_lab = font(T["font"], 15)
    f_lab_s = font(T["font"], 13)
    f_big = font(FONT_UI_B, 22)

    def is_ascii(t): return all(ord(c) < 128 for c in t)

    def key(cap, x, w, r, h_rows=1):
        x0 = margin + x * unit
        y0 = rows_y[r]
        x1 = x0 + w * unit - gap
        y1 = rows_y[r + h_rows - 1] + k
        box = [x0, y0, x1, y1]
        name = cap.strip()
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        fc = f_cap if is_ascii(name) else f_cap_jp
        if layer == "normal" and cap in PAD_KEYS:
            d.rounded_rectangle(box, radius=7 * S, fill=C_PAD, outline=(170, 140, 40), width=S * 2)
            d.text((x0 + 6 * S, y0 + 3 * S), name, font=fc, fill=C_PADTXT)
            draw_center(d, cx + 5 * S, cy + 5 * S, str(PAD_KEYS[cap]), f_big, C_PADTXT)
            return
        if layer == "normal" and cap in BANK_KEYS:
            d.rounded_rectangle(box, radius=7 * S, fill=C_BANK, outline=(170, 95, 10), width=S * 2)
            d.text((x0 + 6 * S, y0 + 3 * S), name, font=fc, fill=(255, 255, 255))
            draw_center(d, cx + 5 * S, cy + 5 * S, BANK_KEYS[cap], f_big, (255, 255, 255))
            return
        fn = T[layer].get(cap)
        if fn:
            lines, col = fn
            d.rounded_rectangle(box, radius=7 * S, fill=col, outline=tuple(max(0, c - 50) for c in col), width=S * 2)
            d.text((x0 + 6 * S, y0 + 3 * S), name, font=fc, fill=(255, 255, 255))
            fl = f_lab if max(len(l) for l in lines) <= 4 or w > 1.5 else f_lab_s
            lh = 17 * S
            top = cy + 6 * S - lh * (len(lines) - 1) / 2
            for i, l in enumerate(lines):
                draw_center(d, cx, top + i * lh, l, fl, (255, 255, 255))
            return
        d.rounded_rectangle(box, radius=7 * S, fill=(242, 242, 242), outline=(205, 205, 205), width=S)
        draw_center(d, cx, cy, name, f_none if is_ascii(name) else f_none_jp, (180, 180, 180))

    for cap, x, w, r in FULL_KEYS:
        key(cap, x, w, r)
    key(*ENTER, h_rows=2)

    # 凡例（入りきらなければ折り返す）
    items = T["legend_" + layer]
    f_leg = font(T["font"], 14)
    sw, line_h = 18 * S, 34 * S
    lx = margin
    ly = rows_y[5] + k + 24 * S
    for text, cols_ in items:
        w_item = len(cols_) * (sw + 3 * S) + 6 * S + text_size(d, text, f_leg)[0]
        if lx > margin and lx + w_item > W - margin:
            lx = margin
            ly += line_h
        for i, col in enumerate(cols_):
            x = lx + i * (sw + 3 * S)
            d.rounded_rectangle([x, ly + 5 * S, x + sw, ly + 5 * S + sw], radius=4 * S, fill=col)
        tx = lx + len(cols_) * (sw + 3 * S) + 6 * S
        d.text((tx, ly + 1 * S), text, font=f_leg, fill=(60, 60, 60))
        lx += w_item + 28 * S
    img = img.crop((0, 0, W, int(ly + line_h + 6 * S)))
    img.save(OUT_DIR / out_name, optimize=True)
    print(f"  -> pic/{out_name} ({img.width}x{img.height})")


if __name__ == "__main__":
    render_pad("ja")
    render_pad("en")
    render_keys("pad", "pc_keys_pad.png")
    render_keys("bank", "pc_keys_bank.png")
    render_full_keys("ja", "normal", "pc_keys_all.png")
    render_full_keys("en", "normal", "pc_keys_all_en.png")
    render_full_keys("ja", "ctrl", "pc_keys_ctrl.png")
    render_full_keys("en", "ctrl", "pc_keys_ctrl_en.png")
