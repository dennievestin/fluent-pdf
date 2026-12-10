"""Renders the README screenshots in docs/images from the example PDFs in docs/examples.

Usage (from the repository root):

    dotnet run --project samples/FluentPdf.Samples -- docs/examples
    pip install pymupdf pillow
    python tools/render_screenshots.py

Each page is drawn with a thin border and a soft shadow on a transparent background, so the
images look good in both GitHub's light and dark themes.
"""

from pathlib import Path

import pymupdf
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
EXAMPLES = ROOT / "docs" / "examples"
IMAGES = ROOT / "docs" / "images"

DPI = 144  # Twice the PDF resolution, so text stays sharp on high-density screens.
SHADOW = 18  # Blur radius of the shadow, in pixels.
PADDING = 36  # Transparent space around each page for the shadow.

# (PDF file, page number starting at 1, output image name)
SCREENSHOTS = [
    ("invoice.pdf", 1, "invoice.png"),
    ("transactions.pdf", 1, "transactions.png"),
    ("bank-statement.pdf", 1, "bank-statement.png"),
    ("price-list.pdf", 1, "price-list.png"),
]


def render_page(pdf_name: str, page_number: int, dpi: int = DPI) -> Image.Image:
    with pymupdf.open(EXAMPLES / pdf_name) as document:
        pixmap = document[page_number - 1].get_pixmap(dpi=dpi, alpha=False)
        return Image.frombytes("RGB", (pixmap.width, pixmap.height), pixmap.samples)


def with_shadow(page: Image.Image) -> Image.Image:
    """Puts the page on a transparent canvas with a 1 px border and a soft drop shadow."""
    width, height = page.size
    canvas = Image.new("RGBA", (width + 2 * PADDING, height + 2 * PADDING), (0, 0, 0, 0))

    shadow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rectangle(
        (PADDING, PADDING + SHADOW // 3, PADDING + width, PADDING + height + SHADOW // 3),
        fill=(0, 0, 0, 90),
    )
    canvas = Image.alpha_composite(canvas, shadow.filter(ImageFilter.GaussianBlur(SHADOW)))

    bordered = page.convert("RGBA")
    ImageDraw.Draw(bordered).rectangle((0, 0, width - 1, height - 1), outline=(208, 213, 221, 255))
    canvas.paste(bordered, (PADDING, PADDING))
    return canvas


def hero() -> Image.Image:
    """The landscape bank statement behind, with the invoice in front of its right side, a little lower.
    Both pages use the same scale, so their text sizes match."""
    back = with_shadow(render_page("bank-statement.pdf", 1, dpi=120))
    front = with_shadow(render_page("invoice.pdf", 1, dpi=120))

    front_x = back.width - front.width * 45 // 100
    front_y = back.height * 22 // 100
    canvas = Image.new("RGBA", (front_x + front.width, front_y + front.height), (0, 0, 0, 0))
    canvas.alpha_composite(back, (0, 0))
    canvas.alpha_composite(front, (front_x, front_y))
    return canvas


def main() -> None:
    IMAGES.mkdir(parents=True, exist_ok=True)

    for pdf_name, page_number, image_name in SCREENSHOTS:
        with_shadow(render_page(pdf_name, page_number)).save(IMAGES / image_name, optimize=True)
        print(f"docs/images/{image_name}")

    hero().save(IMAGES / "hero.png", optimize=True)
    print("docs/images/hero.png")


if __name__ == "__main__":
    main()
