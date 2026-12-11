# -*- coding: utf-8 -*-
"""把插画转成应用图标（app.ico + Assets 用 PNG），并去掉外圈白边。

用法：
    python tools\make-icon.py <源图> [--out-dir src]

做法：
  1. 从四角对“接近白色”的区域做洪水填充，得到圆角方块外面的背景；
  2. 对内区做 1 像素腐蚀，把抗锯齿留下的那条白色描边一起切掉；
  3. 轻微高斯模糊得到平滑 alpha；
  4. 放大到 1024 后输出多尺寸 ICO 与 PNG。
"""
import os
import sys
from collections import deque

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def flood_exterior(rgb, tolerance=18, white=245):
    """返回布尔掩码：True 表示与边框连通、属于圆角方块外面的背景。"""
    h, w, _ = rgb.shape
    total = np.abs(255 - rgb).sum(axis=2)  # 距离纯白的总差
    candidate = total <= tolerance * 3
    # 只有明显偏白（三个通道都高）才算背景候选，避免吃掉插画里的浅色块。
    candidate &= rgb.min(axis=2) >= white - 25

    exterior = np.zeros((h, w), dtype=bool)
    queue = deque()
    for x in range(w):
        for y in (0, h - 1):
            if candidate[y, x] and not exterior[y, x]:
                exterior[y, x] = True
                queue.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if candidate[y, x] and not exterior[y, x]:
                exterior[y, x] = True
                queue.append((y, x))

    while queue:
        y, x = queue.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and candidate[ny, nx] and not exterior[ny, nx]:
                exterior[ny, nx] = True
                queue.append((ny, nx))
    return exterior


def main():
    if len(sys.argv) < 2:
        raise SystemExit("用法: python make-icon.py <源图> [--out-dir DIR]")
    source = sys.argv[1]
    out_dir = "src"
    if "--out-dir" in sys.argv:
        out_dir = sys.argv[sys.argv.index("--out-dir") + 1]

    img = Image.open(source).convert("RGBA")
    rgb = np.array(img.convert("RGB")).astype(np.int16)

    exterior = flood_exterior(rgb)
    inside = (~exterior).astype(np.uint8) * 255
    print("背景像素占比: %.1f%%" % (100.0 * exterior.sum() / exterior.size))

    mask = Image.fromarray(inside, mode="L")
    # 切掉抗锯齿形成的 1 像素白描边，再柔化边缘。
    mask = mask.filter(ImageFilter.MinFilter(3))
    mask = mask.filter(ImageFilter.GaussianBlur(0.6))

    # 把掩码贴回原图，并按掩码重新缩放（先放大再加 alpha，边缘更干净）。
    art = img.convert("RGB")
    big = art.resize((1024, 1024), Image.LANCZOS)
    big_mask = mask.resize((1024, 1024), Image.LANCZOS)
    icon = big.convert("RGBA")
    icon.putalpha(big_mask)

    # 校验：外圈不该再有可见的白边。
    arr = np.array(icon)
    edge_white = ((arr[:, :, 3] > 200) & (arr[:, :, :3].min(axis=2) > 244)).sum()
    print("不透明且接近纯白的像素: %d" % edge_white)

    os.makedirs(out_dir, exist_ok=True)
    assets = os.path.join(out_dir, "Assets")
    os.makedirs(assets, exist_ok=True)

    icon.resize((512, 512), Image.LANCZOS).save(os.path.join(assets, "app-icon.png"))
    icon.resize((64, 64), Image.LANCZOS).save(os.path.join(assets, "app-icon-64.png"))

    ico_path = os.path.join(out_dir, "app.ico")
    sizes = [16, 24, 32, 48, 64, 128, 256]
    icon.save(ico_path, format="ICO", sizes=[(s, s) for s in sizes])
    print("写出 %s（%d 字节）" % (ico_path, os.path.getsize(ico_path)))

    # 缩略预览：浅色和深色两种底色上检查圆角是否干净。
    sheet = Image.new("RGBA", (460, 300), (243, 243, 243, 255))
    ImageDraw.Draw(sheet)
    x = 12
    for s in (128, 64, 32, 16):
        sheet.alpha_composite(icon.resize((s, s), Image.LANCZOS), (x, 20 + (128 - s) // 2))
        x += s + 12
    dark = Image.new("RGBA", (460, 120), (32, 32, 32, 255))
    x = 12
    for s in (64, 32, 16):
        dark.alpha_composite(icon.resize((s, s), Image.LANCZOS), (x, 28 + (64 - s) // 2))
        x += s + 12
    sheet.alpha_composite(dark, (0, 160))
    sheet.save(os.path.join(out_dir, "icon-preview.png"))
    print("写出 %s" % os.path.join(out_dir, "icon-preview.png"))


if __name__ == "__main__":
    main()
