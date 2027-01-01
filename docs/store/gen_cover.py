"""itch.io cover image (630x500): logo + title + tagline on top, part of the main window (pads) below.
Run: python gen_cover.py  ->  cover_en.png (same folder)"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = Path(__file__).resolve().parent
PIC = HERE.parent / "pic"
W, H = 630, 500
BG = (22, 24, 30)

img = Image.new("RGB", (W, H), BG)

# main window (English) below: crop the KEYPAD + part of the right side, scale to full width
shot = Image.open(PIC / "メイン画面_en.png").convert("RGB")
crop = shot.crop((8, 180, 1000, 740))            # KEYPAD rows and the start of WAVE/MIXER
scale = W / crop.width
crop = crop.resize((W, int(crop.height * scale)), Image.LANCZOS)
top = 170
img.paste(crop, (0, top))

# fade the top edge of the screenshot into the background
fade = Image.new("L", (W, 60))
for y in range(60):
    ImageDraw.Draw(fade).line([(0, y), (W, y)], fill=int(255 * (1 - y / 60)))
img.paste(Image.new("RGB", (W, 60), BG), (0, top), fade)

# logo + title + tagline
logo = Image.open(PIC / "ikepon_icon.png").convert("RGBA")
ls = 124
logo = logo.resize((ls, ls), Image.LANCZOS)
img.paste(logo, (34, 26), logo)

d = ImageDraw.Draw(img)
fb = ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 64)
fr = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 27)
d.text((180, 30), "ikePon", font=fb, fill=(255, 255, 255))
d.text((184, 110), "Cue Player for Events", font=fr, fill=(255, 210, 60))

img.save(HERE / "cover_en.png", optimize=True)
print("cover_en.png", img.size)
