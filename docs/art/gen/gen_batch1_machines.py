from PIL import Image
import os

# 输出到 mod 项目：本脚本位于 docs/art/gen/，向上三级即项目根目录
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
out_dir = os.path.join(PROJECT_ROOT, "Textures", "Items")
preview_dir = os.path.join(PROJECT_ROOT, "docs", "art")
os.makedirs(out_dir, exist_ok=True)
os.makedirs(preview_dir, exist_ok=True)

# 100% 原版色板
TOP_HI   = (213, 210, 184, 255)   # 暖米白高光
TOP_M    = (196, 196, 176, 255)   # 暖米白主色
TOP_SH   = (168, 174, 165, 255)   # 过渡阴影
TOP_LN   = (124, 141, 150, 255)   # 接缝线

FR_HI    = (161, 171, 166, 255)   # 浅冷灰蓝亮棱
FR_M     = (128, 146, 155, 255)   # 浅冷灰蓝主体
FR_SH    = (95, 104, 104, 255)    # 暗灰蓝
FR_D     = (83, 88, 91, 255)      # 分割深缝
DARK     = (68, 70, 76, 255)      # 深灰内框
GLASS    = (55, 53, 65, 255)      # 玻璃深紫灰底
GLASS_S  = (68, 70, 76, 255)      # 玻璃斜反光条
DEEP     = (41, 34, 52, 255)      # 极深槽底

BLUE_M   = (53, 82, 113, 255)     # 原版深蓝
BLUE_HI  = (92, 128, 162, 255)
WAT_M    = (69, 145, 139, 255)    # 水/青绿
WAT_HI   = (138, 191, 187, 255)
RED_M    = (156, 55, 56, 255)     # 砖红
RED_HI   = (192, 86, 82, 255)
GREEN_M  = (61, 130, 63, 255)     # 钞票/指示灯绿
GREEN_HI = (118, 178, 112, 255)
GREEN_D  = (42, 82, 52, 255)
CU_M     = (178, 107, 78, 255)    # 铜色
CU_HI    = (204, 152, 102, 255)
CU_SH    = (125, 79, 74, 255)
YEL_M    = (204, 185, 135, 255)   # 暖黄


def helpers(img):
    w, h = img.size
    px = img.load()

    def p(x, y, c):
        if 0 <= x < w and 0 <= y < h:
            px[x, y] = c

    def rect(x0, y0, x1, y1, c):
        for y in range(max(0, y0), min(h, y1 + 1)):
            for x in range(max(0, x0), min(w, x1 + 1)):
                px[x, y] = c

    def glass_rect(x0, y0, x1, y1, bottom_lip=True):
        rect(x0, y0, x1, y1, GLASS)
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                if (x + y) % 7 in (0, 1):
                    p(x, y, GLASS_S)
        if bottom_lip:
            rect(x0, y1, x1, y1, TOP_M)

    def feet(xs, y_top=43):
        for fx in xs:
            rect(fx + 1, y_top, fx + 2, y_top, DARK)
            rect(fx, y_top + 1, fx + 3, y_top + 2, FR_M)
            rect(fx + 1, y_top + 1, fx + 2, y_top + 1, TOP_HI)

    return p, rect, glass_rect, feet


# ---------------------------------------------------------
# 1. money_printer.png (64x48, 4x3 格) — 阶梯式专业印钞机（送纸塔 + 弧顶滚筒仓 + 低矮收钞台）
# ---------------------------------------------------------
def make_money_printer():
    img = Image.new("RGBA", (64, 48), (0, 0, 0, 0))
    p, rect, glass_rect, feet = helpers(img)

    # --- 1. 左侧：高耸送纸塔 (x=5..17) ---
    # 倾斜进纸托架与成叠白纸
    rect(6, 5, 16, 12, TOP_HI)
    rect(6, 11, 16, 12, TOP_SH)
    for lx in (8, 11, 14):
        rect(lx, 6, lx, 9, TOP_LN)
    # 托架底座与斜向导纸轨
    rect(5, 12, 17, 15, DARK)
    rect(5, 12, 17, 12, FR_HI)
    for i in range(4):
        p(14 + i, 13 + i, TOP_HI)   # 送入主机的白色纸带斜坡
        p(14 + i, 14 + i, TOP_SH)

    # 送纸塔机身
    rect(6, 16, 17, 42, FR_M)
    rect(6, 16, 17, 16, FR_HI)
    rect(6, 41, 17, 42, FR_SH)
    rect(17, 16, 17, 42, FR_D)   # 与主机分割缝
    # 塔身检修门与铜色送纸调节轮
    rect(8, 20, 15, 29, FR_SH)
    rect(9, 21, 14, 28, DARK)
    rect(10, 23, 13, 26, CU_M)
    rect(10, 23, 13, 23, CU_HI)
    # 底部气动管线
    rect(8, 33, 15, 39, DEEP)
    rect(9, 35, 14, 35, WAT_M)
    rect(9, 37, 14, 37, TOP_M)

    # --- 2. 中间：弧顶核心印刷滚筒仓 (x=18..43) ---
    # 弧形凸起顶盖（打破方正矩形）
    rect(21, 7, 40, 9, TOP_M)
    rect(22, 7, 39, 7, TOP_HI)
    rect(18, 10, 43, 16, TOP_M)
    rect(18, 10, 43, 10, TOP_HI)
    rect(18, 15, 43, 16, TOP_SH)
    # 顶盖双色墨斗（蓝墨 + 红墨）
    rect(23, 5, 28, 9, BLUE_M)
    rect(23, 5, 28, 5, BLUE_HI)
    rect(24, 9, 27, 10, DARK)
    rect(33, 5, 38, 9, RED_M)
    rect(33, 5, 38, 5, RED_HI)
    rect(34, 9, 37, 10, DARK)
    # 顶盖斜向接缝与压力表
    p(20, 11, TOP_LN)
    p(21, 12, TOP_LN)
    rect(40, 11, 42, 13, DEEP)
    p(41, 12, YEL_M)

    # 主机机身
    rect(18, 17, 43, 42, FR_M)
    rect(18, 17, 43, 17, FR_HI)
    rect(18, 41, 43, 42, FR_SH)
    rect(43, 17, 43, 42, FR_D)   # 右侧分割缝

    # 透明滚筒观察窗 (x=20..41, y=19..31)
    glass_rect(20, 19, 41, 31)
    # 上方左/右对压印版滚筒
    rect(22, 20, 27, 25, BLUE_M)
    rect(23, 20, 26, 20, BLUE_HI)
    p(24, 22, TOP_HI)
    p(25, 22, TOP_HI)
    rect(34, 20, 39, 25, RED_M)
    rect(35, 20, 38, 20, RED_HI)
    p(36, 22, TOP_HI)
    p(37, 22, TOP_HI)
    # 中央铜色压印主滚筒
    rect(28, 21, 33, 26, CU_M)
    rect(29, 21, 32, 21, CU_HI)
    p(30, 23, TOP_HI)
    # 正在穿过滚筒的绿色印钞纸带
    rect(21, 27, 40, 29, GREEN_M)
    rect(21, 27, 40, 27, GREEN_HI)
    rect(21, 29, 40, 29, GREEN_D)
    p(25, 28, TOP_HI)
    p(31, 28, TOP_HI)
    p(36, 28, TOP_HI)

    # 主机下半部：左侧控制面板 + 右侧大型传动飞轮
    rect(20, 33, 28, 39, DARK)
    rect(21, 34, 27, 36, DEEP)
    p(22, 35, GREEN_HI)
    p(24, 35, GREEN_HI)
    p(26, 35, YEL_M)
    rect(21, 38, 22, 38, RED_M)
    rect(24, 38, 26, 38, GREEN_M)

    # 传动飞轮/齿轮箱
    rect(31, 33, 41, 40, FR_SH)
    rect(33, 34, 39, 39, DARK)
    rect(34, 35, 38, 38, FR_HI)
    rect(35, 36, 37, 37, CU_M)
    p(36, 36, TOP_HI)

    # --- 3. 右侧：低矮延伸收钞台 (x=44..59, y=24..42) ---
    # 悬挑的机械出纸导轨/压纸臂（从主机伸出）
    rect(44, 24, 53, 26, DARK)
    rect(44, 24, 53, 24, FR_HI)
    rect(52, 26, 53, 29, CU_M)
    p(52, 29, CU_HI)

    # 收钞台底座（明显低于主机，形成阶梯轮廓）
    rect(44, 32, 59, 42, FR_M)
    rect(44, 32, 59, 32, FR_HI)
    rect(44, 41, 59, 42, FR_SH)
    # 深色接钞凹槽
    rect(44, 33, 57, 35, DEEP)
    # 整齐堆叠的绿色成品钞票（带侧面纸层与铜色捆扎带）
    rect(45, 29, 56, 34, GREEN_M)
    rect(45, 29, 56, 29, GREEN_HI)
    rect(45, 32, 56, 32, TOP_HI)
    rect(45, 34, 56, 34, GREEN_D)
    rect(49, 29, 51, 34, CU_M)
    rect(49, 29, 51, 29, CU_HI)
    # 右侧台面微调旋钮
    rect(47, 37, 56, 39, FR_SH)
    rect(48, 38, 50, 38, TOP_HI)
    rect(53, 38, 55, 38, DEEP)

    # 四个稳固底座脚
    feet([7, 20, 37, 53], 43)
    return img


# ---------------------------------------------------------
# 2. paper_maker.png (48x48, 3x3 格) — 保留原版厚实工业感的阶梯式造纸机
# ---------------------------------------------------------
def make_paper_maker():
    img = Image.new("RGBA", (48, 48), (0, 0, 0, 0))
    p, rect, glass_rect, feet = helpers(img)

    # --- 1. 左侧：梯形制浆料斗 + 水浆池 (x=4..15, 占满左上格 y<16) ---
    # 蓬松棉浆原料
    rect(6, 5, 13, 12, TOP_HI)
    p(6, 5, (0, 0, 0, 0))
    p(13, 5, (0, 0, 0, 0))
    # 梯形漏斗口（与主机衔接自然）
    rect(5, 12, 14, 15, DARK)
    rect(4, 15, 15, 18, TOP_M)
    rect(4, 15, 15, 15, TOP_HI)
    rect(4, 19, 15, 42, FR_M)
    rect(4, 41, 15, 42, FR_SH)
    # 透明水浆窗
    glass_rect(6, 22, 13, 35)
    rect(7, 26, 12, 34, WAT_M)
    rect(7, 26, 12, 27, WAT_HI)
    rect(8, 29, 11, 32, TOP_M)

    # --- 2. 中间：厚实斜角烘干压纸主舱 (x=16..34, 占满中上格 y<16) ---
    # 暖米白顶盖（带左/右斜角倒角，保留原版厚实感但不方正）
    rect(18, 6, 32, 8, TOP_M)
    rect(19, 6, 31, 6, TOP_HI)
    rect(16, 9, 34, 18, TOP_M)
    rect(16, 9, 34, 9, TOP_HI)
    rect(16, 17, 34, 18, TOP_SH)
    # 顶盖斜向接缝 + 青绿进水阀 + 散热格栅
    for i in range(3):
        p(22 + i, 9 + i, TOP_LN)
    rect(18, 12, 21, 15, WAT_M)
    rect(18, 12, 21, 12, WAT_HI)
    for gx in range(26, 33, 2):
        rect(gx, 12, gx, 15, DEEP)

    # 正面机身
    rect(16, 19, 34, 42, FR_M)
    rect(16, 19, 34, 19, FR_HI)
    rect(16, 41, 34, 42, FR_SH)
    rect(34, 19, 34, 42, FR_D)

    # 压纸烘干滚筒窗
    glass_rect(18, 22, 32, 32)
    rect(19, 23, 24, 26, FR_HI)
    rect(19, 23, 24, 23, TOP_HI)
    rect(19, 28, 24, 30, FR_SH)
    rect(26, 23, 31, 26, FR_HI)
    rect(26, 23, 31, 23, TOP_HI)
    rect(26, 28, 31, 30, FR_SH)
    rect(18, 27, 32, 27, TOP_HI)   # 穿过滚筒的白色纸带
    p(19, 24, RED_HI)
    p(30, 24, RED_HI)

    # 下方控制面板
    rect(18, 35, 32, 39, DARK)
    p(20, 37, RED_M)
    p(23, 37, GREEN_M)
    p(26, 37, WAT_HI)
    p(29, 37, TOP_HI)

    # --- 3. 右侧：阶梯式低矮收纸台 + 成品纸卷 (x=35..44, 占满右上格 y<16) ---
    # 右上角：紧凑的成品纸卷支架（高度低于主舱，形成阶梯落差）
    rect(35, 11, 43, 18, TOP_HI)
    p(35, 11, (0, 0, 0, 0))
    p(43, 11, (0, 0, 0, 0))
    rect(37, 13, 41, 16, TOP_SH)
    rect(38, 14, 40, 15, DARK)
    # 纸卷托架与低矮机身
    rect(35, 19, 44, 22, TOP_M)
    rect(35, 19, 44, 19, TOP_HI)
    rect(35, 23, 44, 42, FR_M)
    rect(35, 41, 44, 42, FR_SH)
    # 出纸口与叠放成品纸
    rect(36, 28, 43, 34, DEEP)
    rect(37, 30, 42, 35, TOP_HI)
    rect(37, 34, 42, 35, TOP_SH)
    for lx in (39, 41):
        rect(lx, 31, lx, 33, WAT_M)

    feet([7, 22, 37], 43)
    return img


# ---------------------------------------------------------
# 3. ink_mixer.png (48x48, 3x3 格) — 居中对称实验室三瓶离心调墨台
# ---------------------------------------------------------
def make_ink_mixer():
    img = Image.new("RGBA", (48, 48), (0, 0, 0, 0))
    p, rect, glass_rect, feet = helpers(img)

    # 顶部中央架着 3 个小玻璃试剂瓶（青水 / 紫色素 / 绿原液），造型辨识度拉满！
    # 试剂支架背板
    rect(13, 8, 34, 15, DARK)
    rect(14, 9, 33, 14, FR_SH)
    # 3 个小试剂瓶 + 铜盖
    bottles = [
        (15, WAT_M, WAT_HI),
        (22, (124, 88, 134, 255), (172, 132, 182, 255)),
        (29, GREEN_M, GREEN_HI),
    ]
    for bx, col_m, col_hi in bottles:
        rect(bx + 1, 4, bx + 2, 5, CU_M)
        rect(bx, 6, bx + 3, 12, GLASS)
        rect(bx, 8, bx + 3, 12, col_m)
        rect(bx, 8, bx + 3, 8, col_hi)

    # 两侧阶梯内收立柱 + 外挂导液管（打破左右笔直方正感，同时占满 3×3 顶格）
    rect(8, 6, 12, 14, FR_M)
    rect(8, 6, 12, 6, FR_HI)
    rect(35, 6, 39, 14, FR_M)
    rect(35, 6, 39, 6, FR_HI)
    # 外挂铜色导液管
    rect(6, 9, 7, 15, CU_M)
    p(6, 9, CU_HI)
    rect(40, 9, 41, 15, CU_M)
    p(41, 9, CU_HI)

    # 暖米白肩部顶盖 (y: 14..19，带斜角倒角)
    rect(7, 14, 40, 14, TOP_HI)
    rect(6, 15, 41, 19, TOP_M)
    rect(6, 18, 41, 19, TOP_SH)
    # 两侧小加注盖
    rect(8, 12, 11, 15, BLUE_M)
    rect(8, 12, 11, 12, BLUE_HI)
    rect(36, 12, 39, 15, CU_M)
    rect(36, 12, 39, 12, CU_HI)

    # 正面机身 (x: 6..41, y: 20..42)
    rect(6, 20, 41, 42, FR_M)
    rect(6, 20, 41, 20, FR_HI)
    rect(6, 41, 41, 42, FR_SH)

    # 中央宽幅离心调墨玻璃仓 (x: 10..37, y: 22..33)
    glass_rect(10, 22, 37, 33)
    # 仓内左右两个旋转搅拌轮（左蓝右铜）+ 中央绿墨桶
    rect(12, 25, 16, 29, BLUE_M)
    rect(13, 25, 15, 25, BLUE_HI)
    p(14, 27, TOP_HI)
    rect(31, 25, 35, 29, CU_M)
    rect(32, 25, 34, 25, CU_HI)
    p(33, 27, TOP_HI)
    # 中央主调墨罐
    rect(19, 23, 28, 32, DARK)
    rect(20, 24, 27, 31, GREEN_D)
    rect(20, 26, 27, 31, GREEN_M)
    rect(20, 26, 27, 26, GREEN_HI)
    rect(23, 24, 24, 30, FR_HI)     # 搅拌竖轴

    # 下半部：左侧状态灯，中间悬空铜嘴灌装瓶，右侧小仪表
    rect(9, 35, 15, 40, DARK)
    p(11, 37, RED_M)
    p(13, 37, GREEN_M)

    # 底部中央：原版水容器样式的接墨罐（玻璃瓶身 + 铜嘴 + 绿墨液面）
    rect(18, 35, 29, 41, DEEP)
    rect(19, 40, 28, 40, TOP_M)
    rect(22, 35, 25, 36, CU_M)       # 铜色灌装嘴
    rect(21, 36, 26, 40, GLASS)      # 透明玻璃容器壁
    rect(22, 37, 25, 39, GREEN_M)    # 绿色成品油墨
    rect(22, 37, 25, 37, GREEN_HI)   # 液面高光
    p(22, 38, WAT_HI)                # 玻璃反光点

    rect(32, 35, 38, 40, DARK)
    rect(33, 36, 37, 38, DEEP)
    p(34, 37, WAT_HI)
    p(36, 37, WAT_HI)

    feet([9, 22, 35], 43)
    return img


# ---------------------------------------------------------
# 4. cash_packer.png (48x48, 3x3 格) — 紧凑精密热缩封包机（带斜置膜卷+透明封包窗）
# ---------------------------------------------------------
def make_cash_packer():
    img = Image.new("RGBA", (48, 48), (0, 0, 0, 0))
    p, rect, glass_rect, feet = helpers(img)

    # 顶部：左高右低阶梯式暖米白盖（打破方正矩形，同时占满 3×3 顶格）
    rect(7, 7, 29, 17, TOP_M)
    rect(8, 7, 28, 7, TOP_HI)
    rect(7, 16, 29, 17, TOP_SH)
    # 右侧下沉阶梯平台 (x: 30..40, y: 12..17)
    rect(30, 12, 40, 17, TOP_M)
    rect(30, 12, 39, 12, TOP_HI)
    rect(30, 16, 40, 17, TOP_SH)
    for i in range(4):
        p(25 + i, 8 + i, TOP_LN)
    # 热缩膜卷轴支架与膜卷 (x: 11..25, y: 4..12)
    rect(10, 8, 12, 13, DARK)
    rect(24, 8, 26, 13, DARK)
    rect(12, 5, 24, 11, BLUE_M)
    rect(12, 5, 24, 6, BLUE_HI)
    rect(13, 7, 23, 9, WAT_HI)      # 半透明膜卷高光
    # 右上阶梯台上的铜色封带小卷
    rect(32, 8, 38, 13, CU_M)
    rect(32, 8, 38, 9, CU_HI)
    rect(34, 10, 36, 11, DARK)

    # 正面浅冷灰蓝机身 (x: 7..40, y: 18..42)
    rect(7, 18, 40, 42, FR_M)
    rect(7, 18, 40, 18, FR_HI)
    rect(7, 41, 40, 42, FR_SH)
    for hx in range(10, 38, 3):
        p(hx, 20, DEEP)
    rect(7, 33, 40, 33, FR_D)
    rect(7, 34, 40, 34, FR_HI)

    # 左侧主工作视窗：透明热缩封包室 (x: 10..28, y: 22..32)
    glass_rect(10, 22, 28, 32)
    # 两侧红色热熔封口棒（点睛之笔）
    rect(12, 24, 13, 29, RED_M)
    p(12, 24, RED_HI)
    rect(25, 24, 26, 29, RED_M)
    p(25, 24, RED_HI)
    # 中央正在被热缩捆扎的钞票捆
    rect(15, 25, 23, 30, GREEN_M)
    rect(15, 25, 23, 26, GREEN_HI)
    rect(15, 29, 23, 30, GREEN_D)
    rect(18, 25, 20, 30, CU_M)
    rect(15, 27, 23, 28, TOP_HI)    # 白色热缩捆带

    # 右侧控制区 (x: 31..38, y: 22..32)
    rect(31, 22, 38, 32, DARK)
    rect(32, 23, 37, 26, DEEP)
    rect(33, 24, 36, 25, YEL_M)     # 暖黄小屏幕
    p(32, 28, GREEN_M)
    p(34, 28, RED_M)
    p(36, 28, WAT_HI)
    rect(32, 30, 37, 31, FR_HI)

    # 下半部：左侧小检修盖，右侧宽口出包槽（吐出捆好的钞票）
    rect(10, 36, 17, 40, FR_SH)
    rect(11, 37, 16, 39, FR_M)
    p(11, 37, TOP_HI)
    p(16, 39, TOP_HI)

    rect(20, 36, 37, 40, DEEP)
    rect(21, 40, 36, 40, TOP_M)
    rect(23, 37, 34, 43, GREEN_M)
    rect(23, 37, 34, 38, GREEN_HI)
    rect(27, 37, 30, 43, CU_M)
    rect(23, 40, 34, 41, TOP_HI)

    feet([9, 22, 35], 43)
    return img


imgs = {
    "money_printer.png": make_money_printer(),
    "paper_maker.png": make_paper_maker(),
    "ink_mixer.png": make_ink_mixer(),
    "cash_packer.png": make_cash_packer(),
}

for name, im in imgs.items():
    im.save(os.path.join(out_dir, name))

scale = 5
pad = 24
total_w = (64 + 48 + 48 + 48) * scale + pad * 5
total_h = 48 * scale + pad * 2 + 24
preview = Image.new("RGBA", (total_w, total_h), (41, 34, 52, 255))

x_cursor = pad
for name in ["money_printer.png", "paper_maker.png", "ink_mixer.png", "cash_packer.png"]:
    im = imgs[name]
    big = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
    preview.paste(big, (x_cursor, pad), big)
    x_cursor += im.width * scale + pad

preview_path = os.path.join(preview_dir, "batch1_machines.png")
preview.save(preview_path)
print("Updated batch1 machines in:", out_dir)
