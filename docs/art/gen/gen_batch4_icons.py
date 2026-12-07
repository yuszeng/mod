from PIL import Image, ImageDraw
import os

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
items_dir = os.path.join(PROJECT_ROOT, "Textures", "Items")

BG_DARK   = (35, 30, 48, 255)     # 原版节点深紫灰底色
BORDER_IN = (55, 53, 65, 255)     # 内暗框
BORDER_HI = (156, 214, 108, 255)  # 原版亮黄绿外框
OUTLINE   = (32, 28, 42, 255)     # 像素描边

GLOVE_D   = (95, 104, 104, 255)   # 灰手套暗部
GLOVE_M   = (161, 171, 166, 255)  # 灰手套主体
GLOVE_HI  = (213, 210, 184, 255)  # 灰手套高光


def make_node_base():
    """创建 72x72 原版风格节点底图（无气泡，纯正锐利像素边框）"""
    img = Image.new("RGBA", (72, 72), BG_DARK)
    d = ImageDraw.Draw(img)
    # 2px 亮黄绿外框（切角像素风）
    d.rectangle([1, 1, 70, 70], outline=BORDER_HI, width=2)
    # 1px 内暗框
    d.rectangle([4, 4, 67, 67], outline=BORDER_IN, width=1)
    return img


# 1. 职业解锁图标：skill_counterfeiter.png（72x72 原生精绘：立体圆柱滚筒 + 竖向印出的 100 元钞票）
im_skill = make_node_base()
sd = ImageDraw.Draw(im_skill)

# 上方：立体圆柱印版滚筒 (x=15..56, y=13..29)
# 滚筒主体圆柱
sd.rectangle([16, 14, 55, 28], fill=(78, 110, 142, 255), outline=OUTLINE)
sd.line([(17, 15), (54, 15)], fill=(161, 171, 166, 255))     # 顶部亮高光
sd.line([(17, 17), (54, 17)], fill=(112, 148, 182, 255))     # 次高光
sd.line([(17, 26), (54, 26)], fill=(48, 72, 100, 255))       # 底部暗影
sd.line([(17, 27), (54, 27)], fill=(38, 54, 78, 255))
# 滚筒印版凹槽纹路
for rx in (24, 35, 46):
    sd.line([(rx, 18), (rx, 25)], fill=(48, 72, 100, 255))
    sd.line([(rx + 1, 18), (rx + 1, 25)], fill=(112, 148, 182, 255))
# 左右铜色圆形轴头
sd.ellipse([11, 17, 17, 25], fill=(178, 107, 78, 255), outline=OUTLINE)
sd.point([(13, 19), (14, 19)], fill=(204, 152, 102, 255))
sd.ellipse([54, 17, 60, 25], fill=(178, 107, 78, 255), outline=OUTLINE)
sd.point([(56, 19), (57, 19)], fill=(204, 152, 102, 255))

# 竖着从滚筒下方印出的绿色 100 元钞票 (x=25..46, y=28..59)
sd.rectangle([25, 28, 46, 59], fill=(61, 130, 63, 255), outline=OUTLINE)
sd.rectangle([27, 30, 44, 57], outline=(118, 178, 112, 255))  # 钞票内框线
sd.line([(26, 29), (45, 29)], fill=(42, 82, 52, 255))         # 滚筒压出的顶部阴影
# 中心椭圆徽章
sd.ellipse([30, 34, 41, 46], fill=(213, 210, 184, 255), outline=(42, 82, 52, 255))
sd.ellipse([33, 37, 38, 43], fill=(61, 130, 63, 255))
# 底部 "100" 像素字样
# 1
sd.line([(30, 50), (30, 54)], fill=(213, 210, 184, 255))
# 0
sd.rectangle([33, 50, 36, 54], outline=(213, 210, 184, 255))
# 0
sd.rectangle([38, 50, 41, 54], outline=(213, 210, 184, 255))

skill_path = os.path.join(items_dir, "skill_counterfeiter.png")
im_skill.save(skill_path)


# 2. 灰手套买假钞图标：victor_buy_cash.png（72x72 原生精绘：左右两只手捏住交易一张绿色钞票）
im_buy = make_node_base()
bd = ImageDraw.Draw(im_buy)

# 中央：绿色 100 元钞票 (x=21..50, y=26..44)
bd.rectangle([21, 26, 50, 44], fill=(61, 130, 63, 255), outline=OUTLINE)
bd.rectangle([23, 28, 48, 42], outline=(118, 178, 112, 255))
bd.ellipse([31, 30, 40, 40], fill=(213, 210, 184, 255), outline=(42, 82, 52, 255))
bd.ellipse([34, 33, 37, 37], fill=(61, 130, 63, 255))

# 左手（从左下伸出，水平/微仰捏住钞票左端）
# 袖口
bd.polygon([(8, 48), (15, 42), (20, 48), (13, 54)], fill=GLOVE_D, outline=OUTLINE)
# 手掌
bd.polygon([(14, 41), (22, 36), (27, 42), (19, 47)], fill=GLOVE_M, outline=OUTLINE)
bd.line([(16, 41), (22, 38)], fill=GLOVE_HI)
# 大拇指（压在钞票正面左侧）
bd.rounded_rectangle([20, 32, 28, 37], radius=2, fill=GLOVE_M, outline=OUTLINE)
bd.line([(22, 33), (26, 33)], fill=GLOVE_HI)
# 托底手指
bd.rounded_rectangle([22, 41, 29, 45], radius=1, fill=GLOVE_D, outline=OUTLINE)

# 右手（从右上伸出，捏住钞票右端）
# 袖口
bd.polygon([(52, 23), (59, 17), (64, 23), (57, 29)], fill=GLOVE_D, outline=OUTLINE)
# 手掌
bd.polygon([(45, 29), (53, 24), (58, 30), (50, 35)], fill=GLOVE_M, outline=OUTLINE)
bd.line([(47, 29), (53, 26)], fill=GLOVE_HI)
# 大拇指（压在钞票正面右侧）
bd.rounded_rectangle([43, 33, 51, 38], radius=2, fill=GLOVE_M, outline=OUTLINE)
bd.line([(45, 34), (49, 34)], fill=GLOVE_HI)
# 托底手指
bd.rounded_rectangle([43, 26, 50, 30], radius=1, fill=GLOVE_D, outline=OUTLINE)

buy_path = os.path.join(items_dir, "victor_buy_cash.png")
im_buy.save(buy_path)

# 3. 指南书图标：guide_counterfeiter.png（32x32，书本本体 24x32 = 2x2 格）
# 先画 12x16 的像素草稿，再用 NEAREST 放大 2 倍贴到 32x32 中间，
# 配色与三张参考图里的“灰紫封面 + 米色文字条”一致（冷灰底、暗紫描边、奶油色字块）。
def make_guide_icon():
    small = Image.new("RGBA", (12, 16), (0, 0, 0, 0))
    sd = ImageDraw.Draw(small)
    outline = (40, 32, 42, 255)    # 最外层描边
    cover   = (56, 45, 59, 255)    # 深紫封面/边框
    gray    = (121, 116, 110, 255) # 灰色底板
    brown   = (100, 83, 85, 255)   # 中间标题带
    cream   = (213, 210, 184, 255) # 米色文字条

    sd.rectangle([0, 0, 11, 15], fill=outline)
    sd.rectangle([1, 1, 10, 2], fill=gray)    # 顶部灰带
    sd.rectangle([1, 3, 10, 8], fill=brown)   # 标题带
    sd.rectangle([2, 4, 8, 4], fill=cream)    # 标题第一行
    sd.rectangle([2, 6, 5, 6], fill=cream)    # 标题第二行
    sd.rectangle([7, 7, 9, 7], fill=cream)    # 标题第三行（短）
    sd.rectangle([1, 9, 10, 10], fill=cream)  # 分隔条
    sd.rectangle([1, 11, 10, 14], fill=gray)  # 底部灰块
    sd.rectangle([6, 12, 9, 12], fill=cream)  # 底部小字
    sd.rectangle([6, 13, 8, 13], fill=cream)

    book = small.resize((24, 32), Image.NEAREST)
    icon = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    icon.alpha_composite(book, (4, 0))
    return icon


guide_path = os.path.join(items_dir, "guide_counterfeiter.png")
make_guide_icon().save(guide_path)

# 4. 灰手套山姆高 NPC 半身立绘：sam_gao_npc.png（透明背景、无边框，用于柜台来访顾客立绘）
im_sam = Image.new("RGBA", (64, 80), (0, 0, 0, 0))
vd = ImageDraw.Draw(im_sam)

# 深色高领风衣双肩与躯干
vd.polygon([(10, 79), (18, 44), (45, 44), (53, 79)], fill=(55, 53, 65, 255), outline=OUTLINE)
# 领口白色衬衫 V 领
vd.polygon([(26, 44), (37, 44), (32, 58)], fill=(213, 210, 184, 255), outline=OUTLINE)
# 脸部轮廓
vd.rounded_rectangle([20, 20, 43, 44], radius=6, fill=(196, 170, 146, 255), outline=OUTLINE)
# 墨镜
vd.rectangle([22, 28, 30, 32], fill=(32, 28, 42, 255))
vd.rectangle([33, 28, 41, 32], fill=(32, 28, 42, 255))
vd.line([(30, 29), (33, 29)], fill=(32, 28, 42, 255))
vd.point([(24, 29), (35, 29)], fill=(161, 171, 166, 255))
# 礼帽（帽冠 + 宽帽檐）
vd.rectangle([20, 10, 43, 21], fill=(48, 46, 58, 255), outline=OUTLINE)
vd.line([(21, 18), (42, 18)], fill=(178, 107, 78, 255))
vd.rectangle([13, 20, 50, 24], fill=(68, 70, 76, 255), outline=OUTLINE)
vd.line([(14, 21), (49, 21)], fill=(128, 146, 155, 255))
# 胸前抬起的灰手套
vd.rounded_rectangle([34, 48, 48, 60], radius=3, fill=GLOVE_M, outline=OUTLINE)
vd.line([(36, 50), (45, 50)], fill=GLOVE_HI)
vd.rectangle([30, 49, 35, 55], fill=GLOVE_M, outline=OUTLINE)

sam_path = os.path.join(items_dir, "sam_gao_npc.png")
im_sam.save(sam_path)

print("Generated:", skill_path, buy_path, guide_path, sam_path)
