"""生成 RePKG Studio 的应用图标（蓝青渐变 + 叠层图片 + 提取箭头）。"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src" / "RePkgStudio.App" / "Assets"
DOCS = ROOT / "docs"
SIZE = 1024


def lerp(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def diagonal_gradient(size, start, end):
    image = Image.new("RGB", (size, size))
    pixels = image.load()
    for y in range(size):
        for x in range(size):
            t = (x + y) / (2 * (size - 1))
            pixels[x, y] = lerp(start, end, t)
    return image


def rounded_mask(size, box, radius):
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius=radius, fill=255)
    return mask


def build_icon():
    gradient = diagonal_gradient(SIZE, (18, 108, 240), (0, 176, 196))
    tile_mask = rounded_mask(SIZE, (36, 36, SIZE - 36, SIZE - 36), 220)
    icon = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    icon.paste(gradient, (0, 0), tile_mask)

    # 顶部柔光
    glow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((-160, -420, 760, 360), fill=(255, 255, 255, 62))
    glow = glow.filter(ImageFilter.GaussianBlur(110))
    glow.putalpha(Image.composite(glow.getchannel("A"), Image.new("L", (SIZE, SIZE), 0), tile_mask))
    icon = Image.alpha_composite(icon, glow)

    # 后层半透明“图层”
    back = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    bd = ImageDraw.Draw(back)
    bd.rounded_rectangle((268, 168, 884, 706), radius=86, fill=(255, 255, 255, 56))
    icon = Image.alpha_composite(icon, back)

    # 前层白色相片卡片阴影
    shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.rounded_rectangle((150, 286, 878, 872), radius=92, fill=(3, 34, 78, 120))
    shadow = shadow.filter(ImageFilter.GaussianBlur(34))
    icon = Image.alpha_composite(icon, Image.composite(shadow, Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0)), tile_mask))

    # 前层相片
    front = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    fd = ImageDraw.Draw(front)
    fd.rounded_rectangle((140, 262, 868, 850), radius=86, fill=(255, 255, 255, 255))

    # 相片内部的风景（朝阳 + 蓝青色山峦）
    art = diagonal_gradient(SIZE, (35, 132, 246), (10, 190, 190))
    ad = ImageDraw.Draw(art)
    ad.ellipse((590, 340, 742, 492), fill=(255, 214, 102))
    ad.ellipse((606, 356, 726, 476), fill=(255, 232, 150))
    ad.polygon([(330, 760), (548, 468), (704, 700), (752, 640), (904, 800)], fill=(10, 79, 162))
    ad.polygon([(470, 760), (640, 560), (790, 760)], fill=(9, 63, 135))
    ad.polygon([(492, 760), (548, 608), (604, 760)], fill=(147, 224, 255))
    ad.polygon([(534, 648), (548, 608), (562, 650), (548, 630)], fill=(255, 255, 255))
    ad.polygon([(760, 760), (838, 686), (920, 760)], fill=(7, 53, 118))
    art_mask = rounded_mask(SIZE, (176, 298, 832, 814), 56)
    front.paste(art, (0, 0), art_mask)

    # 内部高光描边
    fd.rounded_rectangle((140, 262, 868, 850), radius=86, outline=(255, 255, 255, 255), width=16)
    icon = Image.alpha_composite(icon, front)

    # 右下角圆形“提取”徽章
    badge = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    bdraw = ImageDraw.Draw(badge)
    bdraw.ellipse((636, 628, 900, 892), fill=(9, 42, 96, 110))
    badge = badge.filter(ImageFilter.GaussianBlur(18))
    icon = Image.alpha_composite(icon, badge)

    badge = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    bdraw = ImageDraw.Draw(badge)
    bdraw.ellipse((626, 614, 890, 878), fill=(255, 255, 255, 255))
    bdraw.ellipse((648, 636, 868, 856), fill=(13, 99, 216, 255))
    # 向下箭头
    bdraw.rounded_rectangle((746, 678, 770, 790), radius=12, fill=(255, 255, 255, 255))
    bdraw.polygon([(704, 774), (812, 774), (758, 828)], fill=(255, 255, 255, 255))
    # 底部托盘
    bdraw.rounded_rectangle((704, 816, 812, 832), radius=8, fill=(255, 255, 255, 235))
    icon = Image.alpha_composite(icon, badge)

    return icon


def main():
    ASSETS.mkdir(parents=True, exist_ok=True)
    DOCS.mkdir(parents=True, exist_ok=True)
    icon = build_icon()
    icon.resize((512, 512), Image.LANCZOS).save(ASSETS / "logo.png")
    icon.resize((256, 256), Image.LANCZOS).save(ASSETS / "logo-256.png")
    icon.resize((128, 128), Image.LANCZOS).save(ASSETS / "logo-128.png")
    icon.save(ASSETS / "app.ico", format="ICO", sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (24, 24), (16, 16)])
    preview = Image.new("RGB", (880, 560), (24, 26, 32))
    preview.paste(icon.resize((512, 512), Image.LANCZOS), (36, 24), icon.resize((512, 512), Image.LANCZOS))
    small = icon.resize((160, 160), Image.LANCZOS)
    preview.paste(small, (620, 70), small)
    tiny = icon.resize((64, 64), Image.LANCZOS)
    preview.paste(tiny, (668, 290), tiny)
    preview.save(DOCS / "logo-preview.png")
    print("generated", ASSETS)


if __name__ == "__main__":
    main()
