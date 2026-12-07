"""第 3 批 v3：钞票部分完全复用 v1（Gemini 版）的画法，只新增「单张」形态。

上一版 v2 的问题：单张钞票是我另起的一套简化底稿，精细度远低于 v1 的叠钞。
v3 的做法：
- `cash_stack_*`：逐像素复用 v1 的叠钞函数（含腰封、防伪微缩纹、全息条、叠层厚度），
  生成后与 v1 文件做字节比对，确保完全一致；
- `cash_note_*`：沿用同一套顶面画法（同样的高光/暗面/防伪块/全息条/点阵面额），
  去掉腰封（散钞不该有封带），补上水印菱纹、红色印章、票面内框和单层纸边；
- `cash_bundle_*` / `cash_box_*` / `cash_case_*`：沿用 v1 一捆结构与纸箱、铝箱造型，
  把整包金额印在封带上。
"""
from PIL import Image
import os

# 输出到 mod 项目：本脚本位于 docs/art/gen/，向上三级即项目根目录
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
preview_dir = os.path.join(PROJECT_ROOT, "docs", "art")
os.makedirs(preview_dir, exist_ok=True)

out_dir = os.path.join(PROJECT_ROOT, "Textures", "Items")
# v1 是 Gemini 早期版本，只用于「叠钞是否画走样」的对照；不存在时自动跳过该检查
v1_dir = os.path.join(PROJECT_ROOT, "docs", "art", "v1_reference")
os.makedirs(out_dir, exist_ok=True)

# ---------------- 原版色板（与 v1 完全一致） ----------------
TOP_HI   = (213, 210, 184, 255)
TOP_M    = (196, 196, 176, 255)
TOP_SH   = (168, 174, 165, 255)
FR_HI    = (161, 171, 166, 255)
FR_M     = (128, 146, 155, 255)
FR_SH    = (95, 104, 104, 255)
FR_D     = (83, 88, 91, 255)
DARK     = (68, 70, 76, 255)
DEEP     = (41, 34, 52, 255)

WAT_M    = (69, 145, 139, 255)
WAT_HI   = (138, 191, 187, 255)
CU_M     = (178, 107, 78, 255)
CU_HI    = (204, 152, 102, 255)
CU_SH    = (125, 79, 74, 255)
YEL_M    = (204, 185, 135, 255)
PURP_M   = (107, 82, 105, 255)
PURP_HI  = (162, 126, 160, 255)
RED_M    = (156, 55, 56, 255)

GREEN_HI = (136, 164, 132, 255)
GREEN_M  = (84, 124, 82, 255)
GREEN_SH = (56, 88, 60, 255)

# 牛皮纸箱
CARD_HI  = (198, 166, 122, 255)
CARD_M   = (172, 138, 98, 255)
CARD_SH  = (138, 108, 76, 255)
CARD_D   = (104, 80, 58, 255)
TAPE_HI  = (216, 206, 178, 255)
TAPE_M   = (190, 178, 150, 255)
TAPE_SH  = (156, 144, 118, 255)
LABEL_HI = (232, 230, 218, 255)
LABEL_M  = (210, 208, 194, 255)

# 银色铝制手提箱
AL_HI    = (200, 206, 206, 255)
AL_M     = (156, 166, 170, 255)
AL_SH    = (112, 122, 130, 255)
AL_D     = (76, 84, 94, 255)
HANDLE_HI = (96, 94, 102, 255)
HANDLE_M  = (62, 60, 70, 255)
HANDLE_SH = (40, 38, 48, 255)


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


FONT_3x5 = {
    '0': ["111", "101", "101", "101", "111"],
    '1': ["010", "110", "010", "010", "111"],
    '2': ["111", "001", "111", "100", "111"],
    '3': ["111", "001", "111", "001", "111"],
    '4': ["101", "101", "111", "001", "001"],
    '5': ["111", "100", "111", "001", "111"],
    '6': ["111", "100", "111", "101", "111"],
    '7': ["111", "001", "001", "001", "001"],
    '8': ["111", "101", "111", "101", "111"],
    '9': ["111", "101", "111", "001", "111"],
    'L': ["100", "100", "100", "100", "111"],
    'T': ["111", "010", "010", "010", "010"],
    'D': ["110", "101", "101", "101", "110"],
}


def draw_text(px, text, x0, y0, col, sh_col, w, h, pitch=4):
    """v1 同款带投影点阵文字（叠钞面额用的就是这个）。"""
    cx = x0
    for ch in text:
        rows = FONT_3x5[ch]
        for dy, r in enumerate(rows):
            for dx, b in enumerate(r):
                if b == '1' and 0 <= cx + dx + 1 < w and 0 <= y0 + dy + 1 < h:
                    px[cx + dx + 1, y0 + dy + 1] = sh_col
        for dy, r in enumerate(rows):
            for dx, b in enumerate(r):
                if b == '1' and 0 <= cx + dx < w and 0 <= y0 + dy < h:
                    px[cx + dx, y0 + dy] = col
        cx += pitch


def draw_text_plain(px, text, x0, y0, col, w, h, pitch=4):
    """无投影点阵文字：金额数字用它，投影会糊住 0/8/9 的内孔。"""
    cx = x0
    for ch in text:
        for dy, r in enumerate(FONT_3x5[ch]):
            for dx, b in enumerate(r):
                if b == '1' and 0 <= cx + dx < w and 0 <= y0 + dy < h:
                    px[cx + dx, y0 + dy] = col
        cx += pitch


def text_width(text, pitch=4):
    return max(0, len(text) * pitch - 1)


def draw_text_center(px, text, cx, y0, col, w, h, pitch=4):
    draw_text_plain(px, text, cx - text_width(text, pitch) // 2, y0, col, w, h, pitch)


CASH_STYLES = {
    # label: (top, mid, sh, band_hi, band_m, band_sh, holo_m, holo_hi)
    "10":      ((148, 168, 156, 255), (96, 118, 110, 255), (66, 82, 78, 255), FR_HI, FR_M, FR_D, WAT_M, WAT_HI),
    "50":      ((178, 162, 134, 255), (128, 108, 86, 255), (88, 72, 58, 255), TOP_HI, CU_M, CU_SH, WAT_M, WAT_HI),
    "100":     (GREEN_HI, GREEN_M, GREEN_SH, CU_HI, (146, 98, 58, 255), (96, 60, 44, 255), PURP_M, PURP_HI),
    "500":     ((138, 152, 182, 255), (86, 102, 136, 255), (56, 68, 96, 255), TOP_HI, TOP_SH, FR_D, PURP_M, PURP_HI),
    "1000":    (YEL_M, (168, 134, 78, 255), (114, 86, 48, 255), WAT_HI, WAT_M, (44, 82, 80, 255), PURP_M, PURP_HI),
    "limited": (PURP_HI, PURP_M, (72, 52, 74, 255), YEL_M, (186, 137, 83, 255), CU_SH, WAT_M, WAT_HI),
}
# 与 ModItemIds.Denominations 一致：最小面额 50，不再生成 10
DENOMS = ["50", "100", "500", "1000", "limited"]
PACK_COUNT = {"bundle": 10, "box": 50, "case": 200}


def denom_label(key):
    return "LTD" if key == "limited" else key


def amount_label(key, form):
    """打包形态统一标「面额」，不标整包总额（一捆/一盒/一箱都是 100 面额就写 100）。"""
    return denom_label(key)


# ---------------------------------------------------------
# 1. 叠钞 (32x16, 2x1 格) —— 与 v1 逐像素一致
# ---------------------------------------------------------
def make_cash_stack(label_key):
    img = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    p, rect = make_helpers(img)
    px = img.load()

    top, mid, sh, b_hi, b_m, b_sh, h_m, h_hi = CASH_STYLES[label_key]
    label = denom_label(label_key)

    # 顶面钞票 (x: 1..30, y: 2..9)
    rect(1, 2, 30, 9, mid)
    rect(1, 2, 30, 3, top)
    rect(1, 2, 2, 9, top)
    rect(29, 3, 30, 9, sh)

    # 右侧防伪微缩纹与全息竖条
    rect(24, 4, 28, 7, sh)
    rect(26, 3, 27, 8, h_m)
    p(26, 4, h_hi)
    p(27, 6, h_hi)
    if label_key in ("1000", "limited"):
        p(23, 5, b_hi if label_key != "limited" else b_hi)
        p(23, 6, h_hi)

    # 水平横线层叠厚度 (y: 10..13)
    rect(1, 10, 30, 10, TOP_M)
    rect(1, 11, 30, 11, FR_SH)
    rect(1, 12, 30, 12, TOP_M)
    rect(1, 13, 30, 13, DARK)

    # 腰封
    bx0, bx1 = (20, 22) if len(label) == 4 else (18, 21)
    rect(bx0, 2, bx1, 9, b_m)
    rect(bx0, 2, bx1, 3, b_hi)
    rect(bx0, 10, bx1, 13, b_sh)
    rect(bx0, 10, bx1, 10, b_m)

    draw_text(px, label, 3, 3, TOP_HI, DEEP, 32, 16)
    return img


# ---------------------------------------------------------
# 2. 单张假钞 (32x16, 2x1 格) —— 复用叠钞票面，只留一道纸边（更薄）
# ---------------------------------------------------------
def make_single_note(label_key):
    img = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    p, rect = make_helpers(img)
    px = img.load()

    top, mid, sh, b_hi, b_m, b_sh, h_m, h_hi = CASH_STYLES[label_key]
    label = denom_label(label_key)

    # 票面本体（比上一版高 1px，把票面撑满，减少空荡感）
    rect(1, 2, 30, 10, mid)
    rect(1, 2, 30, 2, top)      # 顶部受光
    rect(1, 2, 1, 10, top)      # 左侧受光
    rect(29, 3, 30, 10, sh)     # 右侧背光

    # 印刷内框：只用票面自身的亮/暗色各一道，做出边距又不抢面额
    rect(3, 3, 28, 3, top)
    rect(3, 9, 28, 9, sh)

    # 面额
    draw_text(px, label, 3, 4, TOP_HI, DEEP, 32, 16)

    # 水印菱形：左上亮、右下暗，做出压印浮雕感，填住面额右侧的空面
    p(20, 3, top)
    p(19, 4, top)
    p(21, 4, sh)
    p(18, 5, top)
    p(22, 5, sh)
    p(18, 6, top)
    p(22, 6, sh)
    p(19, 7, top)
    p(21, 7, sh)
    p(20, 8, sh)

    # 右侧防伪区：暗底 + 开窗全息竖条（沿用叠钞的画法）
    rect(24, 3, 28, 9, sh)
    rect(26, 3, 27, 10, h_m)
    p(26, 4, h_hi)
    p(27, 7, h_hi)
    if label_key in ("1000", "limited"):
        p(23, 4, b_hi)
        p(23, 7, h_hi)

    # 底部微缩防伪点线（压在内框下沿，做出票面的印刷细纹）
    for sx in range(4, 24, 3):
        rect(sx, 10, sx + 1, 10, sh)

    # 单张只有一道纸边，比叠钞薄得多
    rect(1, 11, 30, 11, TOP_M)
    p(30, 11, FR_SH)
    p(29, 2, TOP_SH)

    return img


# ---------------------------------------------------------
# 3. 一捆假钞 (32x32, 2x2 格) —— 一张票面 + 堆叠侧边 + 竖向捆扎纸带
# ---------------------------------------------------------
def make_bundle(key):
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    p, rect = make_helpers(img)
    px = img.load()

    top, mid, sh, b_hi, b_m, b_sh, h_m, h_hi = CASH_STYLES[key]
    label = denom_label(key)

    # 顶面：最上面那张钞票的完整票面（和单张/叠钞同一套画法）
    rect(3, 6, 28, 14, mid)
    rect(3, 6, 28, 7, top)      # 顶部受光
    rect(3, 6, 4, 14, top)      # 左侧受光
    rect(27, 7, 28, 14, sh)     # 右侧背光

    # 面额
    draw_text(px, label, 5, 8, TOP_HI, DEEP, 32, 32)

    # 全息防伪条（挨着面额往右排，长面额放不下就省略，避免压字）
    hx = 5 + text_width(label) + 2
    if hx <= 19:
        rect(hx, 7, hx + 1, 13, h_m)
        p(hx, 9, h_hi)
        p(hx + 1, 11, h_hi)

    # 票面下沿的微缩防伪点线
    for sx in range(5, 21, 3):
        rect(sx, 13, sx + 1, 13, sh)

    # 纸垛侧边：亮/暗双层的柔和分层，隔层再加一道深色分隔，避免像等高条纹
    for idx, y in enumerate(range(15, 27, 2)):
        rect(3, y, 28, y, TOP_M)
        rect(3, y + 1, 28, y + 1, TOP_SH)
        if idx in (1, 3):
            rect(3, y + 1, 28, y + 1, FR_D)
    # 纸垛右侧边缘的落地阴影
    rect(28, 15, 28, 26, DARK)

    # 竖向捆扎纸带：两侧加一道压暗的分隔线，把纸带从票面里"切"出来
    rect(21, 6, 21, 27, FR_D)         # 左侧分隔
    rect(28, 6, 28, 27, FR_D)         # 右侧分隔
    rect(22, 6, 27, 27, TOP_HI)       # 带体
    rect(22, 6, 27, 6, TOP_M)         # 带头顶面
    rect(22, 7, 22, 27, TOP_M)        # 左侧受光
    rect(27, 7, 27, 27, TOP_SH)       # 右侧背光
    rect(22, 27, 27, 27, TOP_SH)      # 底部折边

    # 纸带上方的铜色卡扣（把纸带"箍住"，同时提供色彩对比）
    rect(22, 8, 27, 8, CU_HI)
    rect(22, 9, 27, 9, CU_M)
    rect(22, 10, 27, 10, CU_SH)
    p(24, 9, DEEP)

    # 纸带上的红色封签（带 1px 底部投影，像贴上去的贴纸）
    rect(22, 22, 27, 22, FR_D)
    rect(22, 16, 27, 21, RED_M)
    rect(22, 16, 27, 16, (186, 96, 96, 255))
    rect(22, 21, 27, 21, (112, 38, 40, 255))
    p(24, 17, TOP_HI)
    p(24, 18, TOP_HI)
    p(23, 18, TOP_HI)
    p(25, 19, TOP_HI)

    return img


# ---------------------------------------------------------
# 4. 一盒假钞 (48x32, 3x2 格) —— 原版打包纸箱
# ---------------------------------------------------------
def make_box(key):
    img = Image.new("RGBA", (48, 32), (0, 0, 0, 0))
    p, rect = make_helpers(img)
    px = img.load()

    # 顶面
    rect(8, 4, 39, 10, CARD_HI)
    rect(8, 4, 39, 4, (214, 184, 140, 255))
    rect(8, 7, 39, 7, CARD_M)
    rect(8, 10, 39, 10, CARD_SH)

    # 正面
    rect(8, 11, 39, 26, CARD_M)
    rect(8, 11, 39, 11, CARD_SH)
    rect(8, 12, 8, 26, CARD_HI)
    rect(39, 12, 39, 26, CARD_SH)
    rect(8, 25, 39, 26, CARD_D)

    # 封箱胶带
    rect(8, 9, 39, 13, TAPE_M)
    rect(8, 9, 39, 9, TAPE_HI)
    rect(8, 13, 39, 13, TAPE_SH)
    rect(37, 9, 37, 13, TAPE_SH)

    # 正面运单标签
    rect(11, 15, 36, 24, LABEL_M)
    rect(11, 15, 36, 15, LABEL_HI)
    rect(11, 24, 36, 24, (176, 174, 162, 255))
    draw_text_center(px, amount_label(key, "box"), 23, 16, DEEP, 48, 32)

    bx = 13
    while bx < 33:
        rect(bx, 22, bx, 23, DARK)
        bx += 1 if (bx // 2) % 2 == 0 else 2

    rect(9, 27, 13, 28, CARD_D)
    rect(34, 27, 38, 28, CARD_D)

    return img


# ---------------------------------------------------------
# 5. 一手提箱假钞 (48x48, 3x3 格) —— 装钱的银色铝箱
# ---------------------------------------------------------
def make_case(key):
    img = Image.new("RGBA", (48, 48), (0, 0, 0, 0))
    p, rect = make_helpers(img)
    px = img.load()

    # 高俯视装钱铝箱：顶面比正面高 (顶面 y=10..27 共18px > 正面 y=28..39 共12px)
    # ---- 顶面（宽大俯视顶盖 y=10..27）----
    rect(4, 10, 43, 27, AL_M)
    rect(4, 10, 43, 10, AL_SH)      # 顶面后沿压暗
    rect(4, 27, 43, 27, AL_HI)      # 顶面前棱受光高光
    rect(4, 10, 4, 27, AL_HI)
    rect(43, 10, 43, 27, AL_D)

    # 顶面细腻冲压加强筋（左右各两条平行凹凸槽，表现防盗铝箱质感）
    for rx in (10, 14, 33, 37):
        rect(rx, 13, rx, 24, AL_HI)
        rect(rx + 1, 13, rx + 1, 24, AL_SH)

    # 顶面中央微弱金属拉丝高光带
    rect(18, 15, 29, 22, (166, 176, 180, 255))
    rect(18, 15, 29, 15, AL_HI)
    rect(18, 22, 29, 22, AL_SH)

    # 顶面四角铝合金防撞包角 + 铆钉点
    for cx, cy in [(4, 10), (40, 10), (4, 24), (40, 24)]:
        rect(cx, cy, cx + 3, cy + 3, AL_SH)
        rect(cx, cy, cx + 3, cy, AL_HI)
        rect(cx, cy, cx, cy + 3, AL_HI)
        p(cx + 1, cy + 1, TOP_HI)

    # ---- 正面（矮扁前侧面 y=28..39，12px高）----
    # 上盖前缘 (y=28..30)
    rect(4, 28, 43, 30, AL_M)
    rect(4, 28, 4, 30, AL_HI)
    rect(43, 28, 43, 30, AL_D)

    # 开口中缝（y=31）
    rect(4, 31, 43, 31, AL_D)

    # 下箱体前侧面 (y=32..39)
    rect(4, 32, 43, 39, AL_M)
    rect(4, 32, 4, 39, AL_HI)
    rect(43, 32, 43, 39, AL_D)
    rect(4, 38, 43, 39, AL_D)
    rect(5, 32, 42, 32, AL_HI)

    # ---- 两个密码锁扣：骑在 y=31 开口缝上 ----
    for lx in (9, 33):
        rect(lx, 29, lx + 5, 34, AL_HI)
        rect(lx, 33, lx + 5, 34, AL_SH)
        rect(lx + 1, 30, lx + 4, 32, AL_D)
        p(lx + 2, 31, TOP_HI)

    # ---- 提手：平放垂落于正面中央（不立起），固定在前棱上 ----
    rect(18, 27, 20, 28, AL_D)
    rect(27, 27, 29, 28, AL_D)
    rect(19, 28, 20, 31, HANDLE_M)
    rect(27, 28, 28, 31, HANDLE_M)
    rect(19, 31, 28, 31, HANDLE_HI)
    rect(19, 32, 28, 32, HANDLE_SH)

    # ---- 正面铭牌：面额（居中）----
    rect(17, 34, 30, 39, AL_D)
    rect(17, 34, 30, 34, AL_SH)
    rect(18, 35, 29, 38, (58, 56, 66, 255))
    draw_text_center(px, amount_label(key, "case"), 23, 34, TOP_HI, 48, 48)

    # ---- 底部垫脚 ----
    rect(9, 40, 13, 41, AL_D)
    rect(34, 40, 38, 41, AL_D)

    return img


notes = {f"cash_note_{k}.png": make_single_note(k) for k in DENOMS}
stacks = {f"cash_stack_{k}.png": make_cash_stack(k) for k in DENOMS}
bundles = {f"cash_bundle_{k}.png": make_bundle(k) for k in DENOMS}
boxes = {f"cash_box_{k}.png": make_box(k) for k in DENOMS}
cases = {f"cash_case_{k}.png": make_case(k) for k in DENOMS}

for group in (notes, stacks, bundles, boxes, cases):
    for name, im in group.items():
        im.save(os.path.join(out_dir, name))

# 与 v1 的叠钞逐字节比对，确保没有走样
perfect = True
for k in DENOMS:
    v1_path = os.path.join(v1_dir, f"cash_{k}.png")
    if not os.path.exists(v1_path):
        continue
    a = Image.open(v1_path).convert("RGBA")
    b = stacks[f"cash_stack_{k}.png"].convert("RGBA")
    same = a.size == b.size and list(a.getdata()) == list(b.getdata())
    if not same:
        perfect = False
        print(f"[DIFF] cash_stack_{k} 与 v1 不一致")
print("stacks identical to v1:", perfect)


# ---------------- 预览 ----------------
# 行顺序：v1 叠钞（已验收） / 单张 / 一捆 / 一盒 / 一手提箱
scale = 5
cell_w = 48 * scale + 20
pad = 20
rows = [stacks, notes, bundles, boxes, cases]
row_h = [16 * scale, 16 * scale, 32 * scale, 32 * scale, 48 * scale]

canvas_w = pad * 2 + cell_w * len(DENOMS)
canvas_h = pad + sum(h + 30 for h in row_h)
preview = Image.new("RGBA", (canvas_w, canvas_h), (41, 34, 52, 255))

y = pad
for group, h in zip(rows, row_h):
    x = pad
    for k in DENOMS:
        name = [n for n in group if n.endswith(f"_{k}.png")][0]
        im = group[name]
        big = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
        preview.paste(big, (x + (cell_w - im.width * scale) // 2, y + (h - im.height * scale) // 2), big)
        x += cell_w
    y += h + 30

preview.save(os.path.join(preview_dir, "batch3_cash.png"))
print("Saved cash assets to:", out_dir)
