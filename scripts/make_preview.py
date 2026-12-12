#!/usr/bin/env python3
"""Render faithful UI previews for DZ STREAM BOOST with PIL.
Dark glass glowing tokens. English labels (Arabic shaping in PIL is unreliable);
the real UI ships AR RTL + EN + FR. Every image is labeled PREVIEW.
Outputs: docs/assets/ and the goal files dir (PNG + GIF)."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUT_DIRS = [ROOT / "docs" / "assets",
            Path.home() / "workspace/goals/dz-win-tweak-windows-program/files"]

BG = (11, 15, 30)          # #0B0F1E
PANEL = (20, 27, 51)       # #141B33
PANEL2 = (26, 35, 66)
VIOLET = (124, 92, 255)    # #7C5CFF
CYAN = (34, 211, 238)      # #22D3EE
PINK = (244, 114, 182)     # #F472B6
TEXT = (238, 242, 255)     # #EEF2FF
MUTED = (154, 166, 199)    # #9AA6C7
GREEN = (52, 211, 153)
RADIUS = 16
W, H = 1600, 1000

FONT_DIR = Path("/usr/share/fonts/truetype/dejavu")


def font(size, bold=False):
    name = "DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf"
    return ImageFont.truetype(str(FONT_DIR / name), size)


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def glow_panel(img, box, fill=PANEL, outline=VIOLET, glow=60, radius=RADIUS):
    x0, y0, x1, y1 = box
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rounded_rectangle(box, radius, outline=outline + (glow,), width=6)
    img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(10)))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle(box, radius, fill=fill + (235,), outline=outline + (140,), width=1)


def toggle(d, x, y, on, t=1.0):
    w, h = 52, 28
    color = lerp((60, 70, 100), VIOLET, t if on else 0)
    d.rounded_rectangle([x, y, x + w, y + h], h // 2, fill=color + (255,))
    knob_x = x + 3 + (w - h) * (t if on else 1 - t if t < 1 else 0)
    d.ellipse([knob_x, y + 3, knob_x + h - 6, y + h - 3], fill=TEXT + (255,))


def sidebar(d, active="Dashboard", hover=None):
    items = ["Dashboard", "Profiles", "Gaming", "Streaming", "Privacy",
             "Debloat", "Cleanup", "Network", "Apps", "Fixes", "RAM",
             "Startup", "Scripts", "Settings"]
    d.rounded_rectangle([24, 24, 300, H - 24], RADIUS, fill=PANEL + (235,),
                        outline=VIOLET + (90,), width=1)
    d.text((48, 48), "DZ STREAM", font=font(30, True), fill=TEXT)
    d.text((48, 86), "BOOST", font=font(30, True), fill=CYAN)
    d.text((48, 128), "1.0.0-beta.1", font=font(15), fill=MUTED)
    y = 180
    for item in items:
        if item == active:
            d.rounded_rectangle([40, y - 6, 284, y + 36], 12, fill=VIOLET + (70,),
                                outline=VIOLET + (200,), width=1)
            d.ellipse([56, y + 8, 66, y + 18], fill=CYAN + (255,))
            d.text((80, y), item, font=font(19, True), fill=TEXT)
        elif item == hover:
            d.rounded_rectangle([40, y - 6, 284, y + 36], 12, fill=PANEL2 + (255,),
                                outline=CYAN + (120,), width=1)
            d.text((80, y), item, font=font(19), fill=TEXT)
        else:
            d.text((80, y), item, font=font(19), fill=MUTED)
        y += 52
    d.text((48, H - 70), "AR / EN / FR", font=font(15), fill=MUTED)


def base():
    img = Image.new("RGBA", (W, H), BG + (255,))
    # ambient glows
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([-200, -250, 700, 450], fill=VIOLET + (70,))
    gd.ellipse([1050, 550, 1800, 1250], fill=CYAN + (45,))
    gd.ellipse([700, -300, 1400, 300], fill=PINK + (35,))
    img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(120)))
    return img


def stat_card(img, x, y, w, label, value, sub, color, frac):
    glow_panel(img, [x, y, x + w, y + 150], outline=color, glow=50)
    d = ImageDraw.Draw(img)
    d.text((x + 24, y + 20), label, font=font(16, True), fill=MUTED)
    d.text((x + 24, y + 48), value, font=font(38, True), fill=TEXT)
    d.text((x + 24, y + 98), sub, font=font(15), fill=MUTED)
    d.rounded_rectangle([x + 24, y + 126, x + w - 24, y + 134], 4, fill=(40, 48, 80, 255))
    d.rounded_rectangle([x + 24, y + 126, x + 24 + (w - 48) * frac, y + 134], 4, fill=color + (255,))


def dashboard(active="Dashboard", hover=None, toggle_t=1.0, page_alpha=1.0, slide=0):
    img = base()
    d = ImageDraw.Draw(img)
    sidebar(d, active, hover)
    # content layer (for transition fade/slide)
    content = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(content)
    x = 340 + slide
    cd.text((x, 44), "Dashboard", font=font(40, True), fill=TEXT)
    cd.text((x, 96), "Windows 11  ·  Administrator  ·  Restore point + backup: always on",
            font=font(17), fill=MUTED)
    # mode switch
    cd.rounded_rectangle([x + 820, 44, x + 1180, 96], 26, fill=PANEL + (235,),
                         outline=VIOLET + (140,), width=1)
    cd.rounded_rectangle([x + 826, 50, x + 1000, 90], 20, fill=VIOLET + (255,))
    cd.text((x + 862, 58), "Simple", font=font(18, True), fill=TEXT)
    cd.text((x + 1040, 58), "Advanced", font=font(18), fill=MUTED)

    stat_card(content, x, 150, 285, "CPU", "23%", "Ryzen / Intel · live", VIOLET, 0.23)
    stat_card(content, x + 305, 150, 285, "RAM", "9.4 / 16 GB", "Standby 2.1 GB", CYAN, 0.59)
    stat_card(content, x + 610, 150, 285, "GPU", "61%", "3D engine", PINK, 0.61)
    stat_card(content, x + 915, 150, 285, "DISK FREE", "212 GB", "of 476 GB", GREEN, 0.45)

    # profiles row
    glow_panel(content, [x, 330, x + 1200, 540], outline=VIOLET, glow=45)
    cd = ImageDraw.Draw(content)
    cd.text((x + 28, 356), "Profiles", font=font(24, True), fill=TEXT)
    profiles = [("Gaming", VIOLET, True), ("Streaming", CYAN, False),
                ("Gaming + Streaming", PINK, False), ("Daily", GREEN, False),
                ("Privacy", CYAN, False), ("Lite", MUTED, False)]
    px = x + 28
    for name, color, selected in profiles:
        w = 168 if len(name) < 12 else 232
        if px + w > x + 1170:
            break
        cd.rounded_rectangle([px, 410, px + w, 500], 14,
                             fill=(color + (60,)) if selected else PANEL2 + (255,),
                             outline=color + (220 if selected else 90,), width=2 if selected else 1)
        cd.ellipse([px + 18, 430, px + 34, 446], fill=color + (255,))
        cd.text((px + 18, 456), name, font=font(16, True), fill=TEXT)
        px += w + 16

    # tweaks + stream session
    glow_panel(content, [x, 570, x + 760, 940], outline=CYAN, glow=40)
    cd = ImageDraw.Draw(content)
    cd.text((x + 28, 596), "Quick tweaks", font=font(24, True), fill=TEXT)
    rows = [("Game Mode + GPU scheduling", True), ("Ultimate Performance plan", True),
            ("Disable Game DVR recording", True), ("Network throttling index", False),
            ("Visual effects: performance", False)]
    ry = 650
    for i, (label, on) in enumerate(rows):
        cd.text((x + 28, ry), label, font=font(18), fill=TEXT)
        toggle(cd, x + 660, ry - 2, on, toggle_t if i == 3 else 1.0)
        ry += 56

    glow_panel(content, [x + 790, 570, x + 1200, 940], outline=PINK, glow=45)
    cd = ImageDraw.Draw(content)
    cd.text((x + 818, 596), "Stream Session", font=font(24, True), fill=TEXT)
    cd.text((x + 818, 640), "Ping 12 ms · Jitter 1 ms", font=font(17), fill=CYAN)
    cd.text((x + 818, 672), "Loss 0% · OBS priority: High", font=font(17), fill=MUTED)
    cd.text((x + 818, 704), "Notifications quieted", font=font(17), fill=MUTED)
    cd.rounded_rectangle([x + 818, 770, x + 1172, 836], 16, fill=VIOLET + (255,))
    cd.text((x + 900, 788), "Start session", font=font(20, True), fill=TEXT)
    cd.text((x + 818, 866), "Auto-reverts on end", font=font(15), fill=MUTED)

    if page_alpha < 1.0:
        alpha = content.split()[3].point(lambda a: int(a * page_alpha))
        content.putalpha(alpha)
    img.alpha_composite(content)
    d = ImageDraw.Draw(img)
    d.text((W - 150, H - 44), "PREVIEW", font=font(16, True), fill=PINK)
    d.text((340, H - 44), "UI ships in Arabic RTL / English / French",
           font=font(14), fill=MUTED)
    return img.convert("RGB")


def main():
    for out in OUT_DIRS:
        out.mkdir(parents=True, exist_ok=True)

    dash = dashboard()
    menu = dashboard(active="Profiles", hover="Gaming")
    for out in OUT_DIRS:
        dash.save(out / "preview-dashboard.png")
        menu.save(out / "preview-menu.png")

    # GIF: page transition fade/slide + toggle flip + button/sidebar hover (~24 frames)
    frames = []
    for i in range(8):  # fade/slide in
        t = i / 7
        frames.append(dashboard(page_alpha=t, slide=int(40 * (1 - t))))
    for i in range(6):  # toggle flip on row 4
        frames.append(dashboard(toggle_t=i / 5))
    for i in range(5):  # hover moves down the sidebar
        frames.append(dashboard(hover=["Profiles", "Gaming", "Streaming", "Privacy", "Network"][i]))
    for i in range(5):  # settle on Profiles page
        t = i / 4
        frames.append(dashboard(active="Profiles", page_alpha=0.4 + 0.6 * t,
                                slide=int(24 * (1 - t))))
    for out in OUT_DIRS:
        frames[0].save(out / "preview-animation.gif", save_all=True,
                       append_images=frames[1:], duration=110, loop=0, optimize=True)
    print(f"frames={len(frames)}")
    for out in OUT_DIRS:
        for f in ("preview-dashboard.png", "preview-menu.png", "preview-animation.gif"):
            p = out / f
            print(p, p.stat().st_size)


if __name__ == "__main__":
    main()
