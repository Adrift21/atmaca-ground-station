"""Replaces one line of text in a raster figure of the RAD (figures of version 1.0 whose wording changed in 2.0).

The figures were drawn with Liberation Sans, which has the metrics of Arial. The size is fitted to the old text, the
old line is painted over with the background colour of its box, and the new text is drawn at the same baseline
(left-aligned at the old text, or centred on it).

    python retext.py <in.png> <out.png> <x0> <y0> <x1> <y1> "<old text>" "<new text>" [bold] [center]

(x0, y0, x1, y1) is a box that contains the old line and nothing else.
"""
import sys
from collections import Counter

from PIL import Image, ImageDraw, ImageFont

FONTS = {False: r"C:\Windows\Fonts\arial.ttf", True: r"C:\Windows\Fonts\arialbd.ttf"}
TEXT_COLOR = (46, 46, 46)


def background_of(image, box):
    return Counter(image.crop(box).get_flattened_data()).most_common(1)[0][0]


def ink_box(image, box, background):
    """Bounding box of the pixels that differ clearly from the background inside box."""
    x0, y0, x1, y1 = box
    xs, ys = [], []
    pixels = image.load()
    for y in range(y0, y1):
        for x in range(x0, x1):
            if sum(abs(a - b) for a, b in zip(pixels[x, y], background)) > 120:
                xs.append(x)
                ys.append(y)
    return min(xs), min(ys), max(xs) + 1, max(ys) + 1


def fit_font(old_text, width, bold):
    best = None
    for tenth in range(150, 900):
        font = ImageFont.truetype(FONTS[bold], tenth / 10)
        left, _, right, _ = font.getbbox(old_text)
        error = abs((right - left) - width)
        if best is None or error < best[0]:
            best = (error, font)
    return best[1]


def replace_text(image, box, old_text, new_text, bold=False, center=False, color=TEXT_COLOR):
    """Paints over the old line inside box and draws new_text in the same font size at the same baseline."""
    background = background_of(image, box)
    x0, y0, x1, y1 = ink_box(image, box, background)
    font = fit_font(old_text, x1 - x0, bold)
    left, top, right, _ = font.getbbox(old_text)
    new_left, _, new_right, _ = font.getbbox(new_text)

    draw = ImageDraw.Draw(image)
    draw.rectangle(box, fill=background)
    if center:
        middle = (x0 + x1) / 2
        x = middle - (new_right - new_left) / 2 - new_left
    else:
        x = x0 - left
    draw.text((x, y0 - top), new_text, font=font, fill=color)
    return font.size


def main():
    source, target = sys.argv[1], sys.argv[2]
    box = tuple(int(v) for v in sys.argv[3:7])
    old_text, new_text = sys.argv[7], sys.argv[8]
    options = sys.argv[9:]

    image = Image.open(source).convert("RGB")
    size = replace_text(image, box, old_text, new_text, bold="bold" in options, center="center" in options)
    image.save(target, optimize=True)
    print(f"{target}: text replaced with font size {size:.1f} px")


if __name__ == "__main__":
    main()
