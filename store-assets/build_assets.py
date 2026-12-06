#!/usr/bin/env python3
"""Build DiskMeter by GrafiGrow Store visual assets (v1.0.0) and app.ico.

Family visual language:
- Dark rounded square #0E141B, cyan #22D3EE border
- Minimal drive + segmented arc meter glyph (#FFFFFF + #34D399 emerald + #FF9100 amber)
- Vector-style supersampled drawing at 2048px downscaled with LANCZOS
"""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "store-assets")
ASSETS = os.path.join(ROOT, "assets")
MSIX_ASSETS = os.path.join(ROOT, "store", "msix", "Assets")

SS = 2048

BODY = (0x0E, 0x14, 0x1B, 255)
BORDER = (0x22, 0xD3, 0xEE, 255)
CYAN = (0x00, 0xE5, 0xFF, 255)
GREEN = (0x34, 0xD3, 0x99, 255)
AMBER = (0xFF, 0x91, 0x00, 255)
WHITE = (255, 255, 255, 255)
BG = (0x0A, 0x0F, 0x14, 255)
SUB = (0xC7, 0xD0, 0xD8, 255)
TRACK = (0x25, 0x2F, 0x3D, 255)

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_REG = r"C:\Windows\Fonts\segoeui.ttf"

TITLE = "DiskMeter by GrafiGrow"
TAGLINE = "Visual disk space & duplicate finder"


def draw_diskmeter(size=SS):
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pad = size * 0.03
    r = size * 0.22
    bw = int(size * 0.045)
    d.rounded_rectangle([pad, pad, size - pad, size - pad], radius=r, fill=BODY, outline=BORDER, width=bw)

    # Outer donut ring representing drive usage + clean drive platter center
    cx, cy = size / 2, size / 2
    ring_r = size * 0.29
    ring_w = int(size * 0.088)
    bbox = [cx - ring_r, cy - ring_r, cx + ring_r, cy + ring_r]

    # Background track circle
    d.arc(bbox, start=0, end=360, fill=TRACK, width=ring_w)
    # Cyan primary used slice
    d.arc(bbox, start=-90, end=105, fill=CYAN, width=ring_w)
    # Amber duplicate/large slice
    d.arc(bbox, start=112, end=185, fill=AMBER, width=ring_w)
    # Emerald free/reclaimable slice
    d.arc(bbox, start=192, end=255, fill=GREEN, width=ring_w)

    # Minimal white SSD / drive platter badge in center
    hub_r = size * 0.085
    d.ellipse([cx - hub_r, cy - hub_r, cx + hub_r, cy + hub_r], fill=WHITE)
    dot_r = size * 0.030
    d.ellipse([cx - dot_r, cy - dot_r, cx + dot_r, cy + dot_r], fill=BODY)
    return im


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(ASSETS, exist_ok=True)
    os.makedirs(MSIX_ASSETS, exist_ok=True)

    master = draw_diskmeter(SS)

    # Save app icons
    master.resize((512, 512), Image.LANCZOS).save(os.path.join(ASSETS, "icon-512.png"))
    ico_sizes = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]
    master.resize((256, 256), Image.LANCZOS).save(os.path.join(ASSETS, "app.ico"), format="ICO", sizes=ico_sizes)

    # Store square tiles
    for name, s in [
        ("icon-512", 512),
        ("icon-300", 300),
        ("tile-310", 310),
        ("tile-150", 150),
        ("tile-71", 71),
        ("tile-44", 44),
        ("logo-50", 50),
    ]:
        master.resize((s, s), Image.LANCZOS).save(os.path.join(OUT, f"{name}.png"))

    # Wide tile 310x150
    wide = Image.new("RGBA", (310, 150), BG)
    wd = ImageDraw.Draw(wide)
    icon_small = master.resize((80, 80), Image.LANCZOS)
    wide.paste(icon_small, (16, 35), icon_small)
    f1 = ImageFont.truetype(FONT_BOLD, 21)
    f2 = ImageFont.truetype(FONT_REG, 18)
    wd.text((112, 47), "DiskMeter", font=f1, fill=WHITE)
    wd.text((112, 76), "by GrafiGrow", font=f2, fill=SUB)
    wide.save(os.path.join(OUT, "tile-wide-310x150.png"))

    # Splash 620x300
    splash = Image.new("RGBA", (620, 300), BG)
    sd = ImageDraw.Draw(splash)
    icon_mid = master.resize((136, 136), Image.LANCZOS)
    splash.paste(icon_mid, (242, 30), icon_mid)
    f_title = ImageFont.truetype(FONT_BOLD, 30)
    tw = sd.textlength(TITLE, font=f_title)
    sd.text(((620 - tw) / 2, 186), TITLE, font=f_title, fill=WHITE)
    f_sub = ImageFont.truetype(FONT_REG, 20)
    tw3 = sd.textlength(TAGLINE, font=f_sub)
    sd.text(((620 - tw3) / 2, 232), TAGLINE, font=f_sub, fill=SUB)
    splash.save(os.path.join(OUT, "splash-620x300.png"))

    # Fallback/clean vector banner 1280x640
    banner = Image.new("RGBA", (1280, 640), BG)
    bd = ImageDraw.Draw(banner)
    icon_big = master.resize((220, 220), Image.LANCZOS)
    banner.paste(icon_big, (530, 120), icon_big)
    f_b1 = ImageFont.truetype(FONT_BOLD, 50)
    bw1 = bd.textlength(TITLE, font=f_b1)
    bd.text(((1280 - bw1) / 2, 375), TITLE, font=f_b1, fill=WHITE)
    f_b2 = ImageFont.truetype(FONT_REG, 28)
    bw2 = bd.textlength(TAGLINE + "  |  100% Free, Offline & Open Source", font=f_b2)
    bd.text(((1280 - bw2) / 2, 448), TAGLINE + "  |  100% Free, Offline & Open Source", font=f_b2, fill=SUB)
    banner.save(os.path.join(OUT, "banner-1280x640.png"))

    # Copy MSIX Assets
    msix_map = {
        "logo-50.png": "StoreLogo.png",
        "tile-150.png": "Square150x150Logo.png",
        "tile-44.png": "Square44x44Logo.png",
        "tile-wide-310x150.png": "Wide310x150Logo.png",
        "tile-310.png": "Square310x310Logo.png",
        "tile-71.png": "Square71x71Logo.png",
        "splash-620x300.png": "SplashScreen.png",
    }
    import shutil
    for src_n, dst_n in msix_map.items():
        shutil.copy2(os.path.join(OUT, src_n), os.path.join(MSIX_ASSETS, dst_n))

    print("Generated all DiskMeter icons, tiles, and MSIX assets successfully.")


if __name__ == "__main__":
    main()
