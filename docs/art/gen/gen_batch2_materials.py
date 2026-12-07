from PIL import Image
import os

# 输出到 mod 项目：本脚本位于 docs/art/gen/，向上三级即项目根目录
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
out_dir = os.path.join(PROJECT_ROOT, "Textures", "Items")
preview_dir = os.path.join(PROJECT_ROOT, "docs", "art")
os.makedirs(out_dir, exist_ok=True)
os.makedirs(preview_dir, exist_ok=True)

# 100% 原版色板
TOP_HI   = (213, 210, 184, 255)
TOP_M    = (196, 196, 176, 255)
TOP_SH   = (168, 174, 165, 255)
TOP_LN   = (124, 141, 150, 255)

FR_HI    = (161, 171, 166, 255)
FR_M     = (128, 146, 155, 255)
FR_SH    = (95, 104, 104, 255)
FR_D     = (83, 88, 91, 255)
DARK     = (68, 70, 76, 255)
DEEP     = (41, 34, 52, 255)

BLUE_M   = (53, 82, 113, 255)
BLUE_HI  = (92, 128, 162, 255)
WAT_M    = (69, 145, 139, 255)
WAT_HI   = (138, 191, 187, 255)
CU_M     = (178, 107, 78, 255)
CU_HI    = (204, 152, 102, 255)
CU_SH    = (125, 79, 74, 255)
YEL_M    = (204, 185, 135, 255)
PURP_M   = (107, 82, 105, 255)
PURP_HI  = (162, 126, 160, 255)
RED_M    = (156, 55, 56, 255)


def make_helpers(img):
    w, h = img.size
    px = img.load()

    def p(x, y, c):
        if 0 <= x < w and 0 <= y < h:
            px[x, y] = c

    def rect(x0, y0, x1, y1, c):
        for y in range(max(0, y0), min(h, y1 + 1)):
            for x in range(max(0, x0), min(w, x1 + 1)):
                px[x, y] = c

    return p, rect


# ---------------------------------------------------------
# 1. 高细节多层整版特种纸 (32x32, 2x2 格)
# ---------------------------------------------------------
def make_paper_v4(kind):
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    p, rect = make_helpers(img)

    if kind == "rough":
        hi, mid, sh, d1, d2 = (196, 184, 154, 255), (168, 156, 128, 255), (138, 128, 104, 255), (96, 88, 70, 255), (68, 62, 50, 255)
        wm = (152, 142, 116, 255)
    elif kind == "security":
        hi, mid, sh, d1, d2 = (220, 218, 198, 255), TOP_M, TOP_SH, FR_SH, DARK
        wm = (176, 184, 172, 255)
    else:  # polymer
        hi, mid, sh, d1, d2 = (228, 232, 224, 255), (196, 208, 206, 255), (144, 162, 166, 255), (92, 110, 118, 255), (58, 70, 78, 255)
        wm = (176, 192, 192, 255)

    # 底层与中层纸张错落（带水平切边层次）
    rect(5, 8, 26, 28, d2)
    rect(5, 27, 26, 27, d1)
    rect(4, 6, 25, 24, d1)
    rect(4, 24, 25, 24, sh)
    rect(4, 25, 25, 25, d2)
    rect(4, 26, 25, 26, sh)

    # 顶层主纸 (x: 6..27, y: 4..21)
    rect(6, 4, 27, 21, mid)
    rect(6, 4, 27, 5, hi)
    rect(6, 4, 7, 21, hi)
    rect(26, 5, 27, 21, sh)
    rect(6, 20, 27, 21, sh)

    # 顶层底部水平厚边 (y: 22..23)
    rect(6, 22, 27, 22, hi)
    rect(6, 23, 27, 23, d1)

    # 纸面底纹（避免大片纯色寡淡）
    for y in range(7, 19):
        for x in range(9, 25):
            if (x + y) % 4 == 0:
                p(x, y, wm)

    # 右下角精致小翻角
    p(27, 21, (0, 0, 0, 0))
    p(27, 20, (0, 0, 0, 0))
    p(26, 21, (0, 0, 0, 0))
    p(25, 20, hi)
    p(26, 20, hi)
    p(25, 21, sh)
    p(25, 19, sh)
    p(26, 19, sh)

    if kind == "rough":
        # 粗糙再生纸：微折痕、纤维丝、小标签贴、侧面绑绳
        for fx, fy in [(10, 8), (18, 9), (13, 13), (22, 14), (9, 17), (16, 18)]:
            p(fx, fy, sh)
            p(fx + 1, fy, d1)
        # 十字/竖向麻绳捆扎感 + 质检小贴条
        rect(14, 4, 15, 23, CU_M)
        rect(14, 4, 15, 5, CU_HI)
        rect(14, 23, 15, 23, CU_SH)
        rect(9, 7, 13, 10, TOP_HI)   # 小白标签贴
        rect(10, 8, 12, 9, d1)
    elif kind == "security":
        # 防伪水印纸：微缩钞票版面线框 + 开窗式金属安全线 + 红色编号小印章
        rect(9, 7, 20, 18, wm)
        rect(10, 8, 19, 17, mid)
        # 中央菱形水印花纹
        p(14, 10, sh); p(15, 10, sh)
        p(13, 11, sh); p(16, 11, sh)
        p(13, 12, sh); p(16, 12, sh)
        p(14, 13, sh); p(15, 13, sh)
        # 左下红色微缩印章编号
        rect(10, 15, 13, 16, RED_M)
        # 右侧开窗式金属安全线（青绿+银白交替闪光）
        for y in range(4, 22):
            c = WAT_HI if (y % 3 == 0) else WAT_M
            p(22, y, c)
            p(23, y, FR_M if (y % 3 == 1) else WAT_M)
        # 右侧边缘微缩打孔防伪点
        for py in (7, 10, 13, 16):
            p(25, py, d1)
    else:  # polymer
        # 特种防伪纸：高精光学全息贴 + 双色开窗防伪带 + 微缩网格边框
        rect(8, 6, 20, 18, wm)
        rect(9, 7, 19, 17, mid)
        # 左中精致光学防伪标（多层菱形反光核）
        rect(10, 10, 16, 15, FR_M)
        rect(11, 11, 15, 14, DEEP)
        p(12, 12, WAT_HI); p(14, 12, PURP_HI)
        p(13, 13, TOP_HI); p(12, 13, PURP_M); p(14, 13, WAT_M)
        # 右上角紫红批号小标
        rect(17, 7, 19, 9, PURP_M)
        p(18, 8, TOP_HI)
        # 紫绿双色全息安全条
        for y in range(4, 22):
            p(22, y, PURP_HI if (y % 4 < 2) else WAT_HI)
            p(23, y, PURP_M if (y % 4 < 2) else WAT_M)
            p(24, y, hi if (y % 4 == 0) else sh)

    return img


# ---------------------------------------------------------
# 2. 高细节精密金属冲压刻版 (32x16, 2x1 格)
# ---------------------------------------------------------
FONT_3x5 = {
    '0': ["111", "101", "101", "101", "111"],
    '1': ["010", "110", "010", "010", "111"],
    '5': ["111", "100", "111", "001", "111"],
    'L': ["100", "100", "100", "100", "111"],
    'T': ["111", "010", "010", "010", "010"],
    'D': ["110", "101", "101", "101", "110"],
}


def draw_engraved_text(px, text, x0, y0, hi_c, sh_c, w, h):
    cx = x0
    for ch in text:
        rows = FONT_3x5[ch]
        for dy, r in enumerate(rows):
            for dx, b in enumerate(r):
                if b == '1':
                    if 0 <= cx + dx < w and 0 <= y0 + dy + 1 < h:
                        px[cx + dx, y0 + dy + 1] = hi_c
                    if 0 <= cx + dx < w and 0 <= y0 + dy < h:
                        px[cx + dx, y0 + dy] = sh_c
        cx += 4


def make_plate_v4(label, style):
    img = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    p, rect = make_helpers(img)
    px = img.load()

    if style == "iron":
        top, face, edge, front_th, slot_bg, num_c, num_sh, accent = FR_HI, FR_M, FR_SH, DARK, (54, 62, 68, 255), TOP_HI, DEEP, WAT_M
    elif style == "steel":
        top, face, edge, front_th, slot_bg, num_c, num_sh, accent = TOP_HI, TOP_SH, FR_M, FR_D, (74, 82, 88, 255), (235, 232, 212, 255), DEEP, BLUE_HI
    elif style == "blue":
        top, face, edge, front_th, slot_bg, num_c, num_sh, accent = BLUE_HI, BLUE_M, (44, 68, 94, 255), (32, 46, 66, 255), (36, 54, 78, 255), TOP_HI, DEEP, YEL_M
    elif style == "copper":
        top, face, edge, front_th, slot_bg, num_c, num_sh, accent = CU_HI, CU_M, (148, 86, 66, 255), CU_SH, (112, 62, 46, 255), TOP_HI, (56, 30, 26, 255), YEL_M
    elif style == "gold":
        top, face, edge, front_th, slot_bg, num_c, num_sh, accent = YEL_M, (186, 137, 83, 255), (146, 102, 58, 255), CU_SH, (118, 80, 44, 255), (244, 236, 204, 255), (58, 36, 26, 255), PURP_HI
    else:  # limited
        top, face, edge, front_th, slot_bg, num_c, num_sh, accent = PURP_HI, PURP_M, (86, 64, 88, 255), (58, 42, 62, 255), (68, 48, 70, 255), YEL_M, DEEP, WAT_HI

    # 端正厚金属冲压模底板 (x: 2..29, y: 1..11) + 前立面厚度 (y: 12..14)
    rect(2, 1, 29, 11, face)
    rect(2, 1, 29, 2, top)        # 顶边亮棱
    rect(2, 1, 3, 11, top)        # 左边亮棱
    rect(28, 2, 29, 11, edge)     # 右边暗棱
    # 两侧精密定位卡榫耳
    rect(1, 4, 1, 9, top)
    p(1, 9, edge)
    rect(30, 4, 30, 9, edge)
    p(30, 9, front_th)

    # 四角精密铆钉/定位孔
    for rx, ry in [(3, 2), (28, 2), (3, 10), (28, 10)]:
        p(rx, ry, num_sh)
        p(rx, ry - 1 if ry == 10 else ry + 1, top)

    # 中央双层凹陷雕刻区 (x: 5..26, y: 3..10) —— 用更深的 slot_bg 衬托亮色文字
    rect(5, 3, 26, 10, edge)
    rect(6, 4, 25, 9, front_th)
    rect(6, 9, 25, 9, top)        # 凹槽下沿反光
    rect(6, 4, 25, 8, slot_bg)

    # 金属拉丝斜向反光与花纹只放在最外侧左右边框，保证中间数字区干净清晰
    p(4, 5, accent); p(4, 7, accent)
    p(27, 5, accent); p(27, 7, accent)
    p(6, 4, top); p(25, 4, top)

    # 前立面垂直厚度 (y: 12..14) + 金属接缝齿纹
    rect(2, 12, 29, 12, edge)
    rect(2, 13, 29, 14, front_th)
    for tx in range(5, 27, 4):
        p(tx, 12, top)
        p(tx, 13, edge)

    # 凹槽内居中高对比亮色数字 + 投影
    tw = len(label) * 4 - 1
    tx = 6 + (20 - tw) // 2
    draw_engraved_text(px, label, tx, 4, num_sh, num_c, 32, 16)

    return img


papers = {
    "paper_rough.png": make_paper_v4("rough"),
    "paper_security.png": make_paper_v4("security"),
    "paper_polymer.png": make_paper_v4("polymer"),
}
plates = {
    "plate_50.png": make_plate_v4("50", "steel"),
    "plate_100.png": make_plate_v4("100", "blue"),
    "plate_500.png": make_plate_v4("500", "copper"),
    "plate_1000.png": make_plate_v4("1000", "gold"),
    "plate_limited.png": make_plate_v4("LTD", "limited"),
}

for group in (papers, plates):
    for name, im in group.items():
        im.save(os.path.join(out_dir, name))

scale = 5
pad = 22
preview = Image.new("RGBA", (1120, 340), (41, 34, 52, 255))

x = pad
for name in ["paper_rough.png", "paper_security.png", "paper_polymer.png"]:
    im = papers[name]
    big = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
    preview.paste(big, (x, pad), big)
    x += im.width * scale + pad

x = pad
y2 = pad + 32 * scale + 32
for name in ["plate_50.png", "plate_100.png", "plate_500.png", "plate_1000.png", "plate_limited.png"]:
    im = plates[name]
    big = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
    preview.paste(big, (x, y2), big)
    x += im.width * scale + pad

preview_path = os.path.join(preview_dir, "batch2_paper_plate.png")
preview.save(preview_path)
print("Saved batch2 materials to:", out_dir)
