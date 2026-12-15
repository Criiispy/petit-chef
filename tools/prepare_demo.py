"""Create an offline build fixture without downloading game data or modifying artwork."""
from pathlib import Path
import io
import json

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ART = "android/app/src/main/res/drawable-nodpi"
INGREDIENTS = [("苹果", "水果"), ("草莓", "水果"), ("奶", "其他"), ("金针菇", "蔬菜"),
               ("小麦", "谷物"), ("蛋", "其他"), ("菠萝", "水果")]
DISHES = [
    ("苹果汁", "饮品", "榨汁机", ["苹果", "苹果"]),
    ("草莓奶蛋糕", "甜点", "烤箱", ["草莓", "奶", "蛋", "小麦"]),
    ("菌菇汤", "汤羹", "煮锅", ["蘑菇", "蘑菇"]),
    ("菠萝烩饭", "主食", "煮锅", ["菠萝", "谷物"]),
]
SPECIALS = [("烧烤", "大烤串"), ("炖菜", "大锅炖"), ("汤羹", "瓦罐汤"), ("炸物", "炸串碗"),
            ("甜点", "甜点塔"), ("炒菜", "极火炒"), ("饮品", "畅饮桶"), ("主食", "丰年饭")]


def fixture_graphic(index, webp=False, banner=False):
    """Synthetic test pattern. Color points intentionally differ from game icons."""
    width = 512 if banner else 160
    image = Image.new("RGBA", (width, 240 if banner else 160))
    draw = ImageDraw.Draw(image)
    colors = ["#d96245", "#e69243", "#418b76", "#556fb1", "#9f638c", "#be8f49"]
    for n in (range(3) if banner else range(1)):
        x = (width - 160) // 2 + (n - 1) * 128 if banner else 0
        y = (20 if n == 1 else 60) if banner else 0
        draw.ellipse((x+8, y+8, x+152, y+152), fill="#fff3d7", outline="#855430", width=5)
        color = "#073452" if index == 10 else colors[(index+n) % len(colors)]
        draw.ellipse((x+25, y+25, x+135, y+135), fill=color)
        for dot in range(1 + index // len(colors) % 4):
            pos = 42 + 18*dot
            draw.ellipse((x+pos, y+71, x+pos+14, y+85), fill="#fffcf0")
    stream = io.BytesIO()
    image.save(stream, "WEBP" if webp else "PNG", lossless=True)
    return stream.getvalue()


def launcher():
    # The ICO includes a native 256px frame.
    tile = Image.new("RGB", (320, 320), "#24755e")
    draw = ImageDraw.Draw(tile)
    draw.ellipse((32, 32, 288, 288), fill="#fff6d9")
    draw.ellipse((92, 92, 228, 228), fill="#efa93e")
    stream = io.BytesIO()
    tile.save(stream, "PNG")
    return stream.getvalue()


def build():
    files = {"src/kitchen.png": launcher(),
             # The desktop toolbar and empty state use these two fixed resource keys.
             "data/icons/dishes_d580.png": fixture_graphic(1),
             "data/icons/dishes_d470.png": fixture_graphic(5),
             f"{ART}/feast_picnic.webp": fixture_graphic(1, True, True),
             f"{ART}/secret_recipe.webp": fixture_graphic(3, True, True)}
    for i in range(3):
        files[f"data/cookware/starcove-{2000021+i}.webp"] = fixture_graphic(i+2, True)
    groups = {"蘑菇": ["金针菇"], "谷物": ["小麦"]}
    ingredients, recipes = [], []
    for i, (name, kind) in enumerate(INGREDIENTS):
        icon = f"sample_{i}.png"
        files[f"data/icons/{icon}"] = fixture_graphic(i)
        ingredients.append(dict(name=name, kind=kind, rank="普通", icon=icon, price=None, buy=None,
                                groups=[k for k,v in groups.items() if name in v],
                                source="示例食材", islands=[], url=""))
    specials = [("奇迹盛宴"+title, category, "通用", []) for category, title in SPECIALS]
    for i, (name, category, tool, slots) in enumerate(DISHES+specials):
        key = f"d{9000+i}"
        icon = f"dishes_{key}.png"
        files[f"data/icons/{icon}"] = fixture_graphic(i+8)
        recipes.append(dict(id=key, name=name, category=category, tool=tool, slots=slots, icon=icon,
                            quality=1 if slots else 3, level=1 if slots else 4, tier="简单" if slots else "奇迹",
                            learn=["示例配方"], seconds=10, energy=0, taste="", flavor="", expiry="", effect=None))
    for name, rows in [("recipes", recipes), ("ingredients", ingredients), ("groups", groups),
                       ("asset-index", {"checked": "2026-12-16", "demo": True})]:
        files[f"data/{name}.json"] = json.dumps(rows, ensure_ascii=False, indent=2).encode()
    return files


if __name__ == "__main__":
    assets = build()
    # Refuse mixed catalogues before writing anything. Re-running with the same fixture is safe.
    for name, content in assets.items():
        path = ROOT / name
        if path.exists() and path.read_bytes() != content:
            raise SystemExit(f"Different assets found at {name}. Use a fresh checkout for the demo.")
    for name, content in assets.items():
        path = ROOT / name
        path.parent.mkdir(parents=True, exist_ok=True)
        if not path.exists():
            with path.open("xb") as handle:
                handle.write(content)
    print("Demo catalogue ready. These samples are not real game recipes or recognition templates.")
