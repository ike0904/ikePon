#!/usr/bin/env python3
"""
MIDI パッドモード（16 パッド＋4 フェーダー型コントローラー）の割り当て図を生成する（マニュアル用）。
使い方: python gen_midi_pad.py

出力:
  pic/midi_pad_a.png … PAD BANK A（ノート 36〜51: パッド 1〜16）
  pic/midi_pad_b.png … PAD BANK B（ノート 52〜67: グローバル操作・バンク）
  pic/midi_pad_c.png … PAD BANK C（ノート 68〜83: ミキサー・TALK。左列は ALL CUT / ALL FADE / PAUSE）
各図の右側に 4 本のフェーダー（CC 16〜19）を描く。ラベルは英語表記で日英共通。
割り当ては src/ikePon/Controller/MidiController.cs のパッドモードと一致させること。
"""

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT_DIR = Path(__file__).parent / "pic"
S = 2  # 解像度倍率

FONT_B = "C:/Windows/Fonts/segoeuib.ttf"
FONT_R = "C:/Windows/Fonts/segoeui.ttf"

# ── 色（gen_midi_keyboard.py と揃える）────────────────────────
C_BG     = (255, 255, 255)
C_BODY   = (38, 38, 42)
C_BODYBD = (20, 20, 22)
C_NONE   = (70, 70, 74)
C_PAD    = (255, 236, 160)
C_PADTXT = (90, 70, 0)
C_CUT    = (210, 45, 40)
C_FADE   = (40, 100, 200)
C_PAUSE  = (40, 150, 75)
C_SCREEN = (35, 95, 65)
C_TALK   = (20, 160, 200)
C_BANK   = (225, 135, 25)
C_STBY   = (30, 60, 120)   # STANDBY PIC（v2.9.3〜）
C_MOV    = (154, 74, 204)
C_SE     = (40, 150, 75)
C_MASTER = (120, 120, 120)
WHITE    = (255, 255, 255)

# セル: (ノート, ラベル行のリスト, 塗り色, 文字色)
def bank_a():
    rows = []
    for r in range(4):
        base = 48 - r * 4
        rows.append([(base + c, ["PAD", str(r * 4 + c + 1)], C_PAD, C_PADTXT) for c in range(4)])
    return rows

def bank_b():
    return [
        [(64 + i, ["BANK", "ABCD"[i]], C_BANK, WHITE) for i in range(4)],
        [(60 + i, ["BANK", "EFGH"[i]], C_BANK, WHITE) for i in range(4)],
        [(56, ["STANDBY", "PIC"], C_STBY, WHITE), (57, ["—"], C_NONE, (150, 150, 150)),
         (58, ["\u2014"], C_NONE, (150, 150, 150)), (59, ["\u2014"], C_NONE, (150, 150, 150))],  # 56 は STANDBY PIC（v2.9.3〜）。58, 59 の FULL SCR, DISPLAY は v2.6.0 で廃止
        [(52, ["ALL", "CUT"], C_CUT, WHITE), (53, ["ALL", "FADE"], C_FADE, WHITE),
         (54, ["PAUSE"], C_PAUSE, WHITE), (55, ["TALK"], C_TALK, WHITE)],
    ]

def bank_c():
    rows = []
    left = [(["ALL", "CUT"], C_CUT), (["ALL", "FADE"], C_FADE), (["PAUSE"], C_PAUSE)]  # TALK \u5217\uff08\u5de6\u7aef\uff09
    for r, mem in enumerate(["M1", "M2", "M3"]):
        base = 80 - r * 4
        rows.append([(base, left[r][0], left[r][1], WHITE),
                     (base + 1, ["MOV/BGM", mem], C_MOV, WHITE),
                     (base + 2, ["SE", mem], C_SE, WHITE),
                     (base + 3, ["MASTER", mem], C_MASTER, WHITE)])
    rows.append([(68, ["TALK"], C_TALK, WHITE), (69, ["MOV/BGM", "MU"], C_MOV, WHITE),
                 (70, ["SE", "MU"], C_SE, WHITE), (71, ["MASTER", "MU"], C_MASTER, WHITE)])
    return rows

FADERS = [("TALK", "CC 16", C_TALK), ("MOV/BGM", "CC 17", C_MOV), ("SE", "CC 18", C_SE), ("MASTER", "CC 19", C_MASTER)]


def font(path, size): return ImageFont.truetype(path, size * S)


def center_text(d, cx, y, text, fnt, fill):
    b = d.textbbox((0, 0), text, font=fnt)
    d.text((cx - (b[2] - b[0]) / 2 - b[0], y - b[1]), text, font=fnt, fill=fill)
    return b[3] - b[1]


def render(rows, title, out_name):
    pad, gap = 112 * S, 12 * S
    body_pad = 26 * S
    title_h = 46 * S
    grid = pad * 4 + gap * 3
    fader_w, fader_gap = 74 * S, 10 * S
    fader_area = fader_w * 4 + fader_gap * 3
    body_w = body_pad * 3 + grid + fader_area
    body_h = body_pad * 2 + title_h + grid
    margin = 16 * S
    img = Image.new("RGB", (body_w + margin * 2, body_h + margin * 2), C_BG)
    d = ImageDraw.Draw(img)
    bx, by = margin, margin
    d.rounded_rectangle([bx, by, bx + body_w, by + body_h], radius=18 * S, fill=C_BODY, outline=C_BODYBD, width=2 * S)

    f_title = font(FONT_B, 20)
    f_lbl   = font(FONT_B, 17)
    f_big   = font(FONT_B, 24)
    f_note  = font(FONT_R, 13)
    f_fd    = font(FONT_B, 15)
    f_cc    = font(FONT_R, 13)

    gx, gy = bx + body_pad, by + body_pad + title_h
    center_text(d, gx + grid / 2, by + body_pad + 4 * S, title, f_title, (235, 235, 235))

    for r, row in enumerate(rows):
        for c, (note, lines, fill, tc) in enumerate(row):
            x = gx + c * (pad + gap)
            y = gy + r * (pad + gap)
            d.rounded_rectangle([x, y, x + pad, y + pad], radius=10 * S, fill=fill)
            # ラベル（1 行ならやや大きく、2 行目が短い場合は大きく）
            if len(lines) == 1:
                fnt = f_lbl if len(lines[0]) > 4 else f_big
                center_text(d, x + pad / 2, y + pad / 2 - 18 * S, lines[0], fnt, tc)
            else:
                center_text(d, x + pad / 2, y + 20 * S, lines[0], f_lbl, tc)
                center_text(d, x + pad / 2, y + 46 * S, lines[1], f_big, tc)
            note_col = tuple(int(v * 0.75) for v in tc) if fill != C_PAD else C_PADTXT
            center_text(d, x + pad / 2, y + pad - 24 * S, str(note), f_note, note_col)

    # フェーダー
    fx0 = gx + grid + body_pad
    slot_top = gy + 34 * S
    slot_bot = gy + grid - 56 * S
    for i, (name, cc, col) in enumerate(FADERS):
        cx = fx0 + i * (fader_w + fader_gap) + fader_w / 2
        center_text(d, cx, gy + 4 * S, cc, f_cc, (200, 200, 200))
        d.rounded_rectangle([cx - 4 * S, slot_top, cx + 4 * S, slot_bot], radius=4 * S, fill=(15, 15, 15))
        # TALK はアプリの初期値（一番下 = 0）、ほかは初期値 100 の位置
        ky = slot_bot - 11 * S if name == "TALK" else slot_top + (slot_bot - slot_top) * 0.35
        d.rounded_rectangle([cx - 24 * S, ky - 11 * S, cx + 24 * S, ky + 11 * S], radius=4 * S, fill=col, outline=WHITE, width=S)
        center_text(d, cx, slot_bot + 16 * S, name, f_fd, col if col != C_MASTER else (190, 190, 190))

    img.save(OUT_DIR / out_name, optimize=True)
    print(f"  -> pic/{out_name} ({img.width}x{img.height})")


if __name__ == "__main__":
    render(bank_a(), "PAD BANK A  \u2014  PADS 1\u201316", "midi_pad_a.png")
    render(bank_b(), "PAD BANK B  \u2014  GLOBAL & BANK", "midi_pad_b.png")
    render(bank_c(), "PAD BANK C  \u2014  MIXER & TALK", "midi_pad_c.png")
