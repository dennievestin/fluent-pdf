"""Draws the sample logo for the fictional "Redwood Bank": a tall redwood tree beside the name.

Usage (from the repository root):

    pip install pillow
    python tools/draw_logo.py

Writes samples/FluentPdf.Samples/assets/logo.png (transparent) and logo.jpg (on white).
The text uses Noto Sans Bold from the samples' fonts folder (SIL Open Font License).
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "samples" / "FluentPdf.Samples" / "assets"

WIDTH, HEIGHT = 600, 200
SCALE = 4  # Drawn four times larger, then scaled down, for smooth edges.

FOLIAGE_DARK = (24, 77, 50)
FOLIAGE_LIGHT = (46, 110, 72)
BARK = (150, 62, 38)
BARK_SHADE = (112, 44, 27)
TEXT_GREEN = (24, 61, 41)


def s(value: float) -> int:
    return round(value * SCALE)


def draw_tree(draw: ImageDraw.ImageDraw, center_x: float, top: float, bottom: float) -> None:
    """A redwood: a tall, slightly tapering red trunk and a narrow crown of drooping layers."""
    height = bottom - top

    # Trunk: wide at the base with a little flare, running up into the crown.
    base_half, top_half = 11, 3.5
    trunk_top = top + height * 0.12
    draw.polygon(
        [(s(center_x - top_half), s(trunk_top)), (s(center_x + top_half), s(trunk_top)),
         (s(center_x + base_half), s(bottom - 6)), (s(center_x + base_half + 5), s(bottom)),
         (s(center_x - base_half - 5), s(bottom)), (s(center_x - base_half), s(bottom - 6))],
        fill=BARK,
    )
    # A shaded right half gives the trunk some roundness.
    draw.polygon(
        [(s(center_x + 0.5), s(trunk_top)), (s(center_x + top_half), s(trunk_top)),
         (s(center_x + base_half), s(bottom - 6)), (s(center_x + base_half + 5), s(bottom)),
         (s(center_x + 2), s(bottom))],
        fill=BARK_SHADE,
    )

    # Crown: layers from the bottom (widest) to the top (narrowest). Each layer is a drooping
    # branch shape; the lower ones stop well above the ground so the trunk shows, as on a redwood.
    crown_bottom = top + height * 0.68
    layers = 7
    for i in range(layers):
        t = i / (layers - 1)  # 0 at the bottom layer, 1 at the top.
        layer_bottom = crown_bottom - t * (crown_bottom - top - 18)
        layer_height = 30 - 10 * t
        half_width = 52 - 40 * t
        color = FOLIAGE_DARK if i % 2 == 0 else FOLIAGE_LIGHT
        tip_y = layer_bottom - layer_height
        draw.polygon(
            [(s(center_x), s(tip_y)),
             (s(center_x + half_width * 0.55), s(layer_bottom - layer_height * 0.35)),
             (s(center_x + half_width), s(layer_bottom + 4)),  # Drooping branch tip.
             (s(center_x + half_width * 0.45), s(layer_bottom - 2)),
             (s(center_x), s(layer_bottom + 2)),
             (s(center_x - half_width * 0.45), s(layer_bottom - 2)),
             (s(center_x - half_width), s(layer_bottom + 4)),
             (s(center_x - half_width * 0.55), s(layer_bottom - layer_height * 0.35))],
            fill=color,
        )

    # The pointed top of the tree.
    draw.polygon(
        [(s(center_x), s(top)), (s(center_x + 8), s(top + 26)), (s(center_x - 8), s(top + 26))],
        fill=FOLIAGE_DARK,
    )


def draw_logo(background: tuple[int, int, int, int]) -> Image.Image:
    image = Image.new("RGBA", (s(WIDTH), s(HEIGHT)), background)
    draw = ImageDraw.Draw(image)

    draw_tree(draw, center_x=62, top=6, bottom=194)

    fonts = ASSETS / "fonts"
    name_font = ImageFont.truetype(str(fonts / "NotoSans-Bold.ttf"), s(68))
    bank_font = ImageFont.truetype(str(fonts / "NotoSans-Bold.ttf"), s(30))

    draw.text((s(138), s(100)), "Redwood", font=name_font, fill=TEXT_GREEN, anchor="ls")

    # "BANK" in widely spaced capitals under the name, in the bark colour.
    x = s(141)
    for letter in "BANK":
        draw.text((x, s(146)), letter, font=bank_font, fill=BARK, anchor="ls")
        x += draw.textlength(letter, font=bank_font) + s(14)

    # A thin line from the end of "BANK" to the end of "Redwood" ties the two words together.
    name_right = s(138) + draw.textlength("Redwood", font=name_font)
    draw.line([(x + s(4), s(135)), (name_right, s(135))], fill=BARK, width=s(3))

    return image.resize((WIDTH, HEIGHT), Image.LANCZOS)


def main() -> None:
    transparent = draw_logo((255, 255, 255, 0))
    on_white = draw_logo((255, 255, 255, 255))

    # Crop both versions to the drawing, with a small margin, so no empty space is scaled into the page.
    left, top, right, bottom = transparent.getbbox()
    box = (max(0, left - 4), 0, min(WIDTH, right + 4), HEIGHT)

    transparent.crop(box).save(ASSETS / "logo.png", optimize=True)
    on_white.crop(box).convert("RGB").save(ASSETS / "logo.jpg", quality=92)
    print("samples/FluentPdf.Samples/assets/logo.png")
    print("samples/FluentPdf.Samples/assets/logo.jpg")


if __name__ == "__main__":
    main()
