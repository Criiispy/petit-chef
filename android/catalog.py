"""Build a compact, offline lookup table using the desktop catalogue. Pillow is build-only."""
from collections import Counter
from datetime import date
from pathlib import Path
import json
import shutil
import struct
import sys

from PIL import Image, ImageFont

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "data"
COOKWARE = {
    "煮锅": "starcove-2000021.webp",
    "烤箱": "starcove-2000022.webp",
    "榨汁机": "starcove-2000023.webp",
    "通用": "",
}


def load(name):
    return json.loads((DATA / (name + ".json")).read_text(encoding="utf-8"))


def glyph(font, char):
    # Compare normalized coverage, not a specific device's point size.
    mask = font.getmask(char, mode="L")
    crop = Image.frombytes("L", mask.size, bytes(mask)).crop(mask.getbbox())
    ratio = 15.25 / max(crop.size)
    w, h = (round(n * ratio * 8) for n in crop.size)
    cell = Image.new("L", (128, 128))
    cell.paste(crop.resize((w, h)), ((128 - w) // 2, (128 - h) // 2))
    return cell.resize((16, 16), Image.Resampling.BOX).tobytes()


def portrait(file):
    im = Image.open(file).convert("RGBA")
    w, h = im.size
    side = max(w, h)
    step = max(1, side // 15)
    samples = []
    for y in range(6, h - 5, step):
        for x in range(6, w - 5, step):
            r, g, b, a = im.getpixel((x, y))
            if a >= 235:
                samples.append(struct.pack(">ffBBB", (x-w/2)/side, (y-h/2)/side, r, g, b))
    if len(samples) < 16:
        raise ValueError(f"Incomplete portrait {file}")
    return struct.pack(">H", len(samples)) + b"".join(samples)


def main(output):
    recipes = load("recipes")
    groups = load("groups")
    items = {r["name"]: r["icon"] for r in load("ingredients")}
    font = ImageFont.truetype(str(DATA / "fonts/bold.ttf"), size=96)
    output.mkdir(parents=True, exist_ok=True)
    icons = output / "icons"
    icons.mkdir(exist_ok=True)
    keep = set()
    feasts = {row["category"]: row for row in recipes if row["tier"] == "奇迹"}
    assert len(feasts) == 8 and all(r["level"] == 4 for r in feasts.values())
    # Match the catalogue totals and review stamp used by desktop, independently of APK releases.
    checked = date.fromisoformat(load("asset-index")["checked"])
    (output / "about.txt").write_text(
        f"{checked:%Y.%m.%d}\n{len(recipes)}\n{len(items)}\n", encoding="utf-8"
    )

    def select(slot):
        # The label is authoritative. A group icon is only a visual cue.
        if slot in items:
            return items[slot]
        options = groups.get(slot, [])
        return next((items[s] for s in options if s in items and not s.startswith("瘦小")),
                    items[options[0]] if options else "")

    with (output / "menu.bin").open("wb") as dest:
        def write(text):
            utf8 = text.encode("utf-8")
            dest.write(struct.pack(">H", len(utf8)) + utf8)

        dest.write(b"PK03" + struct.pack(">H", len(recipes)))
        for recipe in recipes:
            name = recipe["name"]
            write(recipe["id"])
            write(name)
            tool = recipe["tool"]
            write(tool)
            write(COOKWARE[tool])
            if COOKWARE[tool]:
                keep.add(COOKWARE[tool])
            slots = Counter(recipe["slots"])
            feast = feasts[recipe["category"]] if slots else None
            write(feast["name"] if feast else "")
            write(feast["icon"] if feast else "")
            if feast:
                keep.add(feast["icon"])
            dest.write(bytes([len(slots)]))
            for slot, count in slots.items():
                write(slot)
                icon = select(slot)
                if icon:
                    keep.add(icon)
                write(icon)
                dest.write(bytes([count]))
            for char in name:
                dest.write(glyph(font, char))
            dest.write(portrait(DATA / "icons" / recipe["icon"]))
    for file in sorted(keep):
        source = "cookware" if file in COOKWARE.values() else "icons"
        shutil.copyfile(DATA / source / file, icons / file)
    for file in icons.iterdir():
        if file.is_file() and file.name not in keep:
            file.unlink()
    shutil.copyfile(DATA / "fonts/bold.ttf", output / "round.ttf")
    shutil.copyfile(DATA / "fonts/regular.ttf", output / "body.ttf")
    notice = (ROOT / "docs/NOTICE.txt").read_text(encoding="utf-8").rstrip() + "\n\n"
    notice += (DATA / "fonts/OFL.txt").read_text(encoding="utf-8").rstrip() + "\n\n"
    notice += (ROOT / "LICENSE").read_text(encoding="utf-8")
    (output / "notice.txt").write_text(notice, encoding="utf-8")
    print(f"Kitchen: {len(recipes)} dishes, {len(keep)} icons")


if __name__ == "__main__":
    main(Path(sys.argv[1]))
