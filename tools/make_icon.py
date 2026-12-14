#!/usr/bin/env python3
"""
Generates a crisp multi-size Windows .ico (256, 128, 64, 48, 32, 16)
showing a single 3D-styled mechanical keycap with S, І, and Ы on the same key,
plus a small switch-arrows badge.
"""

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT_PATH = Path(__file__).resolve().parent.parent / "src" / "KeySwitcher.App" / "Assets" / "app.ico"
PREVIEW_PATH = Path(r"C:\Users\stasy\.gemini\antigravity\brain\6bf60d26-31b7-4826-9a71-47ff27bf7b20\scratch\icon_preview.png")


def load_font(size: int, bold: bool = True) -> ImageFont.FreeTypeFont:
    candidates = [
        "C:/Windows/Fonts/segoeuib.ttf" if bold else "C:/Windows/Fonts/segoeui.ttf",
        "C:/Windows/Fonts/arialbd.ttf" if bold else "C:/Windows/Fonts/arial.ttf",
    ]
    for c in candidates:
        if Path(c).exists():
            return ImageFont.truetype(c, size)
    return ImageFont.load_default()


def make_icon_image(size: int = 1024) -> Image.Image:
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    # Keycap outer base (3D sculpted skirt)
    pad = int(size * 0.05)
    outer_r = int(size * 0.20)
    draw.rounded_rectangle(
        [pad, pad + int(size * 0.03), size - pad, size - pad + int(size * 0.01)],
        radius=outer_r,
        fill=(2, 6, 23, 190),
    )
    draw.rounded_rectangle(
        [pad, pad, size - pad, size - pad],
        radius=outer_r,
        fill=(30, 41, 59, 255),
        outline=(59, 130, 246, 255),
        width=int(size * 0.024),
    )

    # Raised top keycap dish (shifted slightly up like a real sculpted keycap)
    top_l = int(size * 0.13)
    top_t = int(size * 0.10)
    top_r = int(size * 0.87)
    top_b = int(size * 0.82)
    draw.rounded_rectangle(
        [top_l, top_t, top_r, top_b],
        radius=int(size * 0.14),
        fill=(15, 23, 42, 255),
        outline=(96, 165, 250, 180),
        width=int(size * 0.014),
    )

    # Subtle inner highlight along top edge of keycap face
    draw.rounded_rectangle(
        [top_l + 8, top_t + 8, top_r - 8, top_b - 8],
        radius=int(size * 0.13),
        fill=(23, 37, 84, 255),
    )

    # Key legends:
    # Top-left: S (white, EN/PL)
    # Bottom-left: І (bright gold, UK)
    # Bottom-right: Ы (coral/sky, RU)
    font_s = load_font(int(size * 0.34), bold=True)
    font_cyr = load_font(int(size * 0.28), bold=True)

    draw.text(
        (int(size * 0.31), int(size * 0.30)),
        "S",
        font=font_s,
        fill=(248, 250, 252, 255),
        anchor="mm",
    )

    draw.text(
        (int(size * 0.31), int(size * 0.63)),
        "І",
        font=font_cyr,
        fill=(250, 204, 21, 255),  # warm gold
        anchor="mm",
    )

    draw.text(
        (int(size * 0.66), int(size * 0.63)),
        "Ы",
        font=font_cyr,
        fill=(56, 189, 248, 255),  # bright sky cyan
        anchor="mm",
    )

    # Switch arrows badge in top-right corner of the keycap
    ax, ay = int(size * 0.72), int(size * 0.28)
    r = int(size * 0.11)
    draw.ellipse(
        [ax - r, ay - r, ax + r, ay + r],
        fill=(16, 185, 129, 255),
        outline=(255, 255, 255, 235),
        width=int(size * 0.014),
    )
    sw = int(size * 0.020)
    # Right-pointing top arrow
    draw.line([ax - int(r * 0.45), ay - int(r * 0.22), ax + int(r * 0.38), ay - int(r * 0.22)], fill=(255, 255, 255, 255), width=sw)
    draw.polygon([
        (ax + int(r * 0.56), ay - int(r * 0.22)),
        (ax + int(r * 0.18), ay - int(r * 0.50)),
        (ax + int(r * 0.18), ay + int(r * 0.06)),
    ], fill=(255, 255, 255, 255))
    # Left-pointing bottom arrow
    draw.line([ax - int(r * 0.38), ay + int(r * 0.22), ax + int(r * 0.45), ay + int(r * 0.22)], fill=(255, 255, 255, 255), width=sw)
    draw.polygon([
        (ax - int(r * 0.56), ay + int(r * 0.22)),
        (ax - int(r * 0.18), ay - int(r * 0.06)),
        (ax - int(r * 0.18), ay + int(r * 0.50)),
    ], fill=(255, 255, 255, 255))

    return img


def main() -> None:
    OUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    PREVIEW_PATH.parent.mkdir(parents=True, exist_ok=True)
    master = make_icon_image(1024)
    sizes = [(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (16, 16)]
    master.save(OUT_PATH, format="ICO", sizes=sizes)
    master.resize((256, 256), Image.Resampling.LANCZOS).save(PREVIEW_PATH, format="PNG")
    print(f"Created {OUT_PATH} ({OUT_PATH.stat().st_size} bytes)")


if __name__ == "__main__":
    main()
