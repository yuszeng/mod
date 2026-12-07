"""
指南书的翻页 / 关闭 / 放大按钮图标。

为什么需要自制：原版的 chrome 按钮贴图（paper_buttons_close1 等）只作为场景里的直接引用存在，
游戏的 PaperAssetCatalog 资源并没有随包发出，PaperAssets.Resolve 拿不到就回退成纯蓝色方块，
玩家在书里看到的就是几个蓝色矩形。所以这四张图显式挂到模组贴图里，
由 Books/guide_counterfeiter.json 的 chrome 段用 counterfeit_press:xxx 直接引用。

尺寸严格按设计稿（书是 314x402，显示时 ×2）：
关闭 / 放大 14x15 → 28x30 px，左右翻页 16x16 → 32x32 px。
先用小格绘制再最近邻放大，保持像素边缘锐利。
"""
import os

from PIL import Image, ImageDraw

# 脚本位于 docs/art/gen/，向上三级即项目根目录
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Textures", "Items")
os.makedirs(OUT_DIR, exist_ok=True)

# 与米黄书页协调的暖棕墨色
INK = (92, 74, 58, 255)
INK_DARK = (58, 44, 34, 255)
INK_LIGHT = (150, 124, 100, 255)
CLEAR = (0, 0, 0, 0)


def _save(img, name, scale):
    """最近邻放大到显示尺寸后保存。"""
    out = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    path = os.path.join(OUT_DIR, name)
    out.save(path)
    print("Saved:", path, out.size)


def make_close(width=14, height=15):
    """关闭：一个加粗的 X。"""
    img = Image.new("RGBA", (width, height), CLEAR)
    d = ImageDraw.Draw(img)
    x0, x1 = 2, width - 3
    y0, y1 = 3, height - 4
    steps = max(x1 - x0, y1 - y0)
    # 两条对角各铺 2 像素宽，避免 1 像素线条放大后看不清
    for i in range(steps + 1):
        ratio = i / steps
        x = round(x0 + (x1 - x0) * ratio)
        y = round(y0 + (y1 - y0) * ratio)
        for offset in (0, 1):
            d.point((x + offset, y), fill=INK)
            d.point((x + offset, y1 - (y - y0)), fill=INK_DARK)
    return img


def make_zoom(width=14, height=15):
    """放大：一个放大镜（圆环 + 手柄）。"""
    img = Image.new("RGBA", (width, height), CLEAR)
    d = ImageDraw.Draw(img)
    d.ellipse([2, 2, 9, 9], outline=INK_DARK, width=1)
    d.ellipse([3, 3, 8, 8], outline=INK, width=1)
    # 高光，让镜片有玻璃感
    d.point((4, 4), fill=INK_LIGHT)
    d.point((5, 5), fill=INK_LIGHT)
    # 手柄
    d.line([(9, 9), (11, 12)], fill=INK_DARK)
    d.line([(10, 9), (12, 12)], fill=INK)
    return img


def make_arrow(direction, size=16):
    """左右翻页：一个 chevron（‹ / ›）。"""
    img = Image.new("RGBA", (size, size), CLEAR)
    d = ImageDraw.Draw(img)
    mid = size // 2
    thickness = 2
    for offset in range(thickness):
        if direction < 0:
            d.line([(mid + 3 - offset, 3), (mid - 4 - offset, mid)], fill=INK)
            d.line([(mid - 4 - offset, mid), (mid + 3 - offset, size - 4)], fill=INK)
        else:
            d.line([(mid - 4 + offset, 3), (mid + 3 + offset, mid)], fill=INK)
            d.line([(mid + 3 + offset, mid), (mid - 4 + offset, size - 4)], fill=INK)
    return img


# 绘制 1x 小图，再 ×2 对齐游戏显示尺寸
_save(make_close(), "paper_btn_close.png", 2)     # 28x30
_save(make_zoom(), "paper_btn_zoom.png", 2)       # 28x30
_save(make_arrow(-1), "paper_btn_left.png", 2)    # 32x32
_save(make_arrow(1), "paper_btn_right.png", 2)    # 32x32
