#!/usr/bin/env python3
"""
MIDI キーボードモードの鍵盤割り当て図を生成する（マニュアル用）。
使い方: python gen_midi_keyboard.py

出力:
  pic/midi_kb25.png  … 25鍵（C3〜C5）
  pic/midi_kb49.png  … 49鍵（C3〜C7 ※オクターブ補正 +1 で C2〜C6 の鍵盤に対応）
  pic/midi_kb25_simple.png … 25鍵・キーボード（シンプル）モード（パッドと ALL CUT/ALL FADE/PAUSE のみ）
ラベルは英語表記のため日英共通で使用する。
割り当ては src/ikePon/Controller/MidiController.cs のキーボードモードと一致させること。
"""

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT_DIR = Path(__file__).parent / "pic"
S = 2  # 解像度倍率

FONT_B = "C:/Windows/Fonts/segoeuib.ttf"
FONT_R = "C:/Windows/Fonts/segoeui.ttf"

# ── 色 ──────────────────────────────────────────────────────
C_BG       = (255, 255, 255)
C_OUTLINE  = (40, 40, 40)
C_BLACKKEY = (34, 34, 34)
C_NONE_W   = (235, 235, 235)  # 割り当てなし（白鍵）
C_PAD      = (255, 236, 160)  # パッド
C_PAD_TXT  = (90, 70, 0)
C_CUT      = (210, 45, 40)
C_FADE     = (40, 100, 200)
C_PAUSE    = (40, 150, 75)
C_SCREEN   = (35, 95, 65)
C_TALK     = (20, 160, 200)
C_BANK     = (225, 135, 25)
C_STBY     = (30, 60, 120)   # STANDBY PIC（v2.9.3〜）
C_MOV      = (154, 74, 204)
C_SE       = (40, 150, 75)
C_MASTER   = (110, 110, 110)
C_GRAY_TXT = (120, 120, 120)

# ── 割り当て（C4 = 60）──────────────────────────────────────
# note -> (ラベル, 塗り色, 文字色)
def build_map():
    m = {}
    pads = [48, 50, 52, 53, 55, 57, 59, 60, 62, 64, 65, 67, 69, 71, 72, 74]
    for i, n in enumerate(pads):
        m[n] = (f"PAD {i + 1}", C_PAD, C_PAD_TXT)
    m[70] = ("PAD 16", C_PAD, C_PAD_TXT)
    m[49] = ("PREV BANK", C_BANK, None)
    m[51] = ("NEXT BANK", C_BANK, None)
    m[54] = ("ALL CUT", C_CUT, None)
    m[56] = ("ALL FADE", C_FADE, None)
    m[58] = ("PAUSE", C_PAUSE, None)
    m[61] = ("STANDBY PIC", C_STBY, None)  # C#4（v2.9.3〜。キーボード（シンプル）は非対応）
    # 63（D#4）の DISPLAY は v2.6.0 で廃止
    m[66] = ("TALK", C_TALK, None)
    m[76] = ("TALK", C_TALK, None)
    mixer = [77, 79, 81, 83, 84, 86, 88, 89, 91, 93, 95, 96]
    cols = ["M1", "M2", "M3", "MU"]
    groups = [C_MOV, C_SE, C_MASTER]
    for i, n in enumerate(mixer):
        m[n] = (cols[i % 4], groups[i // 4], None)
    banks = [78, 80, 82, 85, 87, 90, 92, 94]
    for i, n in enumerate(banks):
        m[n] = (f"BANK {i + 1}", C_BANK, None)
    return m


# キーボード（シンプル）モードで有効なノート以外を除いた割り当て
SIMPLE_EXTRA = {70, 54, 56, 58}

def build_simple_map():
    return {n: a for n, a in build_map().items() if a[1] == C_PAD or n in SIMPLE_EXTRA}

MIXER_GROUPS = [("MOV/BGM", C_MOV, 77, 83), ("SE", C_SE, 84, 89), ("MASTER", C_MASTER, 91, 96)]

BLACK_PC = {1, 3, 6, 8, 10}
NOTE_NAMES = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"]


def is_black(n): return n % 12 in BLACK_PC
def note_name(n): return f"{NOTE_NAMES[n % 12]}{n // 12 - 1}"


def font(path, size): return ImageFont.truetype(path, size * S)


def rotated_text(text, fnt, color):
    """下から上へ読む縦書きテキスト画像（RGBA）を返す。"""
    bbox = fnt.getbbox(text)
    w, h = bbox[2] - bbox[0], bbox[3] - bbox[1]
    img = Image.new("RGBA", (w + 4 * S, h + 4 * S), (0, 0, 0, 0))
    ImageDraw.Draw(img).text((2 * S - bbox[0], 2 * S - bbox[1]), text, font=fnt, fill=color)
    return img.rotate(90, expand=True)


def blend(c, a=0.35):
    """白鍵用の淡い色"""
    return tuple(int(255 - (255 - v) * a) for v in c)


def render(lo, hi, out_name, white_w, simple=False):
    amap = build_simple_map() if simple else build_map()
    whites = [n for n in range(lo, hi + 1) if not is_black(n)]
    ww, wh = white_w * S, 190 * S
    bw, bh = int(ww * 0.62), 118 * S
    top_area = 150 * S
    bot_area = 110 * S
    margin = 20 * S
    width = margin * 2 + ww * len(whites)
    height = top_area + wh + bot_area
    img = Image.new("RGB", (width, height), C_BG)
    d = ImageDraw.Draw(img)
    kx0, ky0 = margin, top_area

    f_lbl   = font(FONT_B, 19)
    f_key   = font(FONT_B, 18)
    f_small = font(FONT_R, 15)
    f_grp   = font(FONT_B, 19)

    white_x = {}
    for i, n in enumerate(whites):
        x = kx0 + i * ww
        white_x[n] = x
        a = amap.get(n)
        if a is None:
            fill = C_NONE_W
        elif a[1] == C_PAD:
            fill = C_PAD
        else:
            fill = blend(a[1], 0.45)
        d.rectangle([x, ky0, x + ww, ky0 + wh], fill=fill, outline=C_OUTLINE, width=S)
        if a:
            label, col, txtcol = a
            tc = txtcol or col
            if label.startswith("PAD "):
                txt = label[4:]  # 番号のみ（下にまとめて「PAD」の括り線）
                tb = d.textbbox((0, 0), txt, font=f_key)
                d.text((x + (ww - (tb[2] - tb[0])) / 2 - tb[0], ky0 + wh - 40 * S), txt, font=f_key, fill=tc)
            elif label in ("M1", "M2", "M3", "MU"):
                tb = d.textbbox((0, 0), label, font=f_key)
                d.text((x + (ww - (tb[2] - tb[0])) / 2 - tb[0], ky0 + wh - 40 * S), label, font=f_key,
                       fill=tuple(int(v * 0.7) for v in col))
            else:
                r = rotated_text(label, f_key, tuple(int(v * 0.75) for v in col))
                img.paste(r, (int(x + (ww - r.width) / 2), int(ky0 + wh - 10 * S - r.height)), r)
        # C の鍵にノート名
        if n % 12 == 0:
            t = note_name(n)
            tb = d.textbbox((0, 0), t, font=f_small)
            d.text((x + (ww - (tb[2] - tb[0])) / 2 - tb[0], ky0 + wh + 4 * S), t, font=f_small, fill=C_GRAY_TXT)

    # 黒鍵
    for n in range(lo, hi + 1):
        if not is_black(n):
            continue
        left_white = n - 1
        x = white_x[left_white] + ww - bw / 2
        a = amap.get(n)
        fill = C_BLACKKEY if a is None else (C_PAD if a[1] == C_PAD else a[1])
        d.rectangle([x, ky0, x + bw, ky0 + bh], fill=fill, outline=C_OUTLINE, width=S)
        if a:
            label, col, txtcol = a
            r = rotated_text(label, f_lbl, txtcol or col if col != C_PAD else C_PAD_TXT)
            img.paste(r, (int(x + (bw - r.width) / 2), int(ky0 - 6 * S - r.height)), r)
            # 黒鍵上端からラベルへの短い線
            cx = x + bw / 2
            d.line([cx, ky0 - 5 * S, cx, ky0], fill=col if col != C_PAD else C_PAD_TXT, width=S)

    # 下の括り線（PAD / ミキサー各グループ）
    def bracket(n1, n2, text, color, y):
        x1 = white_x[n1] + 4 * S
        x2 = white_x[n2] + ww - 4 * S
        d.line([x1, y, x2, y], fill=color, width=2 * S)
        d.line([x1, y - 6 * S, x1, y], fill=color, width=2 * S)
        d.line([x2, y - 6 * S, x2, y], fill=color, width=2 * S)
        tb = d.textbbox((0, 0), text, font=f_grp)
        d.text(((x1 + x2) / 2 - (tb[2] - tb[0]) / 2 - tb[0], y + 4 * S), text, font=f_grp, fill=color)

    by = ky0 + wh + 42 * S
    pad_hi = 74 if hi >= 74 else 72
    bracket(48, pad_hi, "PAD 1\u201316" if pad_hi == 74 else "PAD 1\u201315", C_PAD_TXT, by)
    for text, col, n1, n2 in MIXER_GROUPS:
        if n2 <= hi:
            bracket(n1, n2, text, col, by)

    img.save(OUT_DIR / out_name, optimize=True)
    print(f"  -> pic/{out_name} ({img.width}x{img.height})")


if __name__ == "__main__":
    render(48, 72, "midi_kb25.png", white_w=52)
    render(48, 96, "midi_kb49.png", white_w=40)
    render(48, 72, "midi_kb25_simple.png", white_w=52, simple=True)
