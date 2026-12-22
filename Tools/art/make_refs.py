"""Готує опорні картинки юнітів для відеогенерації: спрайт із гри на рівному зеленому тлі 16:9.

Запуск: python3 Tools/art/make_refs.py <куди> [тека зі спрайтами]   (потрібен Pillow)
"""
import sys
from pathlib import Path

from PIL import Image

UNITS = Path(__file__).resolve().parents[2] / "Assets" / "Art" / "Units"
W, H = 1280, 720
GREEN = (0, 255, 0)


def main():
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    units = Path(sys.argv[2]) if sys.argv[2:] else UNITS
    for unit in ("knight", "archer", "golem", "imp", "drake"):
        for suffix in ("", "_back"):
            path = units / f"{unit}_blue{suffix}.png"
            if not path.exists():
                continue
            im = Image.open(path).convert("RGBA")
            im = im.crop(im.getbbox())
            target = 330 if unit == "drake" else 400      # запас полів для зброї та крил
            k = target / im.height
            im = im.resize((round(im.width * k), target), Image.LANCZOS)
            bg = Image.new("RGBA", (W, H), GREEN + (255,))
            y = (H - target) // 2 if unit == "drake" else H - target - 90
            bg.alpha_composite(im, ((W - im.width) // 2, y))
            bg.convert("RGB").save(out / f"{unit}{suffix}.png")


if __name__ == "__main__":
    main()
