# -*- coding: utf-8 -*-
"""重建《地下印钞指南》的页面布局。

为什么重写：旧版每页元素全部用绝对 y 坐标硬排，正文一换行就会顶到下一块，
表现为截图里的“文字重叠”；同时 JSON 没有声明 designWidth/designHeight，
渲染时按背景图尺寸推断设计空间，一旦推断偏了，按钮与文字会整体错位。

新布局规则：
- 显式声明设计空间 314×402（与原版 blank notebook / DefaultChrome 一致）；
- 每页一个纵向 flow 容器，文字/图片按顺序自动堆叠，永远不会互相压住；
- 机器图鉴这类“横排一组图标”仍用绝对定位（原版没有水平 flow），
  但会先把这组图放在 flow 上方，flow 从图标下方开始。
"""
import json
import os

SRC = "Books/guide_counterfeiter.json"

# 设计空间（原版纸本默认值）
DESIGN_W = 314.0
DESIGN_H = 402.0
DISPLAY_W = 628.0
DISPLAY_H = 804.0

# 内容区：左右各留 36，宽度 242
CONTENT_X = 36.0
CONTENT_W = 242.0
BODY_SIZE = 9.0

FLOW_ID = "content"


def flow_container(x, y, w, h, align="left", spacing=8.0):
    return {
        "type": "flow",
        "id": FLOW_ID,
        "x": x,
        "y": y,
        "w": w,
        "h": h,
        "spacing": spacing,
        "align": align,
    }


def flow_text(src, size=BODY_SIZE, align=None, style=None, color=None):
    """把旧元素转成 flow 子项：只保留内容与样式，位置交给布局组。"""
    element = {"flow": FLOW_ID, "w": CONTENT_W, "autoHeight": True}
    if style:
        element["style"] = style
    elif "style" in src:
        element["style"] = src["style"]
    element["fontSize"] = size
    if align:
        element["align"] = align
    elif "align" in src:
        element["align"] = src["align"]
    if color:
        element["color"] = color
    elif "color" in src:
        element["color"] = src["color"]
    element["text"] = src["text"]
    if "translations" in src:
        element["translations"] = src["translations"]
    return element


def flow_image(sprite, w, h):
    return {
        "type": "image",
        "flow": FLOW_ID,
        "w": w,
        "h": h,
        "sprite": sprite,
        "fit": "fit",
    }


def absolute_image(sprite, x, y, w, h):
    return {
        "type": "image",
        "x": x,
        "y": y,
        "w": w,
        "h": h,
        "sprite": sprite,
        "fit": "fit",
    }


def main():
    with open(SRC, encoding="utf-8") as handle:
        data = json.load(handle)

    data["width"] = DISPLAY_W
    data["height"] = DISPLAY_H
    data["designWidth"] = DESIGN_W
    data["designHeight"] = DESIGN_H

    # chrome 直接照原版 PaperStarters.DefaultChrome(314×402, scale=2) 的算法生成，
    # 不手抄坐标，避免以后改设计尺寸时又对不上。
    scale = DISPLAY_W / DESIGN_W
    inv = 1.0 / scale

    def rnd(value):
        return round(round(value * 2.0) / 2.0, 1)

    data["chrome"] = [
        {"type": "button", "id": "close", "x": rnd(DESIGN_W - 34 * inv), "y": rnd(5 * inv),
         "w": rnd(28 * inv), "h": rnd(30 * inv), "action": "close", "locked": True},
        {"type": "button", "id": "zoom", "x": rnd(DESIGN_W - 81 * inv), "y": rnd(7 * inv),
         "w": rnd(28 * inv), "h": rnd(30 * inv), "action": "zoom", "locked": True},
        {"type": "button", "id": "flip_left", "x": rnd(DESIGN_W * 0.5 - 66 * inv), "y": rnd(DESIGN_H - 44 * inv),
         "w": rnd(32 * inv), "h": rnd(32 * inv), "action": "flip_left", "locked": True},
        {"type": "button", "id": "flip_right", "x": rnd(DESIGN_W * 0.5 + 38.5 * inv), "y": rnd(DESIGN_H - 43 * inv),
         "w": rnd(28 * inv), "h": rnd(30 * inv), "action": "flip_right", "locked": True},
        {"type": "text", "id": "page_indicator", "style": "page_number", "align": "center",
         "valign": "middle", "wrap": False, "action": "page_indicator",
         "x": rnd(DESIGN_W * 0.5 - 33 * inv), "y": rnd(DESIGN_H - 55.5 * inv),
         "w": rnd(66 * inv), "h": rnd(50 * inv), "locked": True},
    ]

    pages = data["pages"]
    old = [page["elements"] for page in pages]

    new_pages = []

    # ---------------- 0 封面 ----------------
    src = old[0]
    new_pages.append({
        "name": pages[0]["name"],
        "elements": [
            flow_container(CONTENT_X, 34, CONTENT_W, 330, align="center", spacing=10),
            flow_text(src[0], size=24, align="center"),
            flow_text(src[1], size=10, align="center"),
            flow_image("counterfeit_press:money_printer", 160, 120),
            flow_text(src[3]),
            flow_text(src[4], size=9, align="center"),
        ],
    })

    # ---------------- 1 开工之前 ----------------
    # 四台机器横排一行（flow 没有水平布局），图注与正文接在图下面
    src = old[1]
    icon_y = 58.0
    icon_size = 46.0
    icon_gap = 12.0
    icons = [
        absolute_image("counterfeit_press:paper_maker", CONTENT_X + 0 * (icon_size + icon_gap), icon_y, icon_size, icon_size),
        absolute_image("counterfeit_press:ink_mixer", CONTENT_X + 1 * (icon_size + icon_gap), icon_y, icon_size, icon_size),
        absolute_image("counterfeit_press:money_printer", CONTENT_X + 2 * (icon_size + icon_gap), icon_y, icon_size * 1.25, icon_size),
        absolute_image("counterfeit_press:cash_packer", CONTENT_X + 3 * (icon_size + icon_gap) + 12, icon_y, icon_size, icon_size),
    ]
    caption = dict(src[6])
    caption["x"] = CONTENT_X
    caption["y"] = icon_y + icon_size + 6
    new_pages.append({
        "name": pages[1]["name"],
        "elements": [
            flow_container(CONTENT_X, 30, CONTENT_W, 22, align="center", spacing=6),
            flow_text(src[0], size=13, align="center"),
        ] + icons + [caption, {
            "type": "flow",
            "id": FLOW_ID + "body",
            "x": CONTENT_X,
            "y": caption["y"] + 20,
            "w": CONTENT_W,
            "h": 402 - (caption["y"] + 30),
            "spacing": 8,
            "align": "left",
        }, dict(flow_text(src[1]), flow=FLOW_ID + "body"),
            dict(flow_text(src[7]), flow=FLOW_ID + "body")],
    })

    # ---------------- 2 造纸机 ----------------
    src = old[2]
    new_pages.append({
        "name": pages[2]["name"],
        "elements": [
            flow_container(CONTENT_X, 30, CONTENT_W, 340, align="left", spacing=9),
            flow_text(src[0], size=13, align="center"),
            flow_image("counterfeit_press:paper_maker", 72, 72),
            flow_text(src[2]),
            flow_text(src[3]),
            flow_text(src[4]),
        ],
    })

    # ---------------- 3 调墨机 ----------------
    src = old[3]
    new_pages.append({
        "name": pages[3]["name"],
        "elements": [
            flow_container(CONTENT_X, 30, CONTENT_W, 340, align="left", spacing=9),
            flow_text(src[0], size=13, align="center"),
            flow_image("counterfeit_press:ink_mixer", 72, 72),
            flow_text(src[2]),
            flow_text(src[3]),
            flow_text(src[4]),
        ],
    })

    # ---------------- 4 印钞机 ----------------
    src = old[4]
    new_pages.append({
        "name": pages[4]["name"],
        "elements": [
            flow_container(CONTENT_X, 30, CONTENT_W, 340, align="left", spacing=9),
            flow_text(src[0], size=13, align="center"),
            flow_image("counterfeit_press:money_printer", 108, 81),
            flow_text(src[2]),
            flow_text(src[3]),
            flow_text(src[4]),
        ],
    })

    # ---------------- 5 打包与售价 ----------------
    src = old[5]
    chain_y = 62.0
    chain = [
        absolute_image("counterfeit_press:cash_note_100", CONTENT_X + 2, chain_y + 8, 32, 16),
        absolute_image("counterfeit_press:cash_stack_100", CONTENT_X + 50, chain_y, 32, 32),
        absolute_image("counterfeit_press:cash_bundle_100", CONTENT_X + 98, chain_y, 32, 32),
        absolute_image("counterfeit_press:cash_box_100", CONTENT_X + 146, chain_y, 32, 32),
        absolute_image("counterfeit_press:cash_case_100", CONTENT_X + 194, chain_y, 32, 32),
    ]
    chain_caption = dict(src[7])
    chain_caption["x"] = CONTENT_X
    chain_caption["y"] = chain_y + 38
    new_pages.append({
        "name": pages[5]["name"],
        "elements": [
            flow_container(CONTENT_X, 30, CONTENT_W, 22, align="center", spacing=6),
            flow_text(src[0], size=13, align="center"),
        ] + chain + [chain_caption, {
            "type": "flow",
            "id": FLOW_ID + "body",
            "x": CONTENT_X,
            "y": chain_caption["y"] + 20,
            "w": CONTENT_W,
            "h": 402 - (chain_caption["y"] + 30),
            "spacing": 9,
            "align": "left",
        }, dict(flow_text(src[1]), flow=FLOW_ID + "body"),
            dict(flow_text(src[8]), flow=FLOW_ID + "body")],
    })

    # ---------------- 6 注意事项 ----------------
    src = old[6]
    new_pages.append({
        "name": pages[6]["name"],
        "elements": [
            flow_container(CONTENT_X, 30, CONTENT_W, 340, align="left", spacing=9),
            flow_text(src[0], size=13, align="center"),
            flow_text(src[1]),
            flow_text(src[2]),
            flow_text(src[3]),
            flow_text(src[4], size=9, align="center"),
        ],
    })

    data["pages"] = new_pages

    with open(SRC, "w", encoding="utf-8") as handle:
        json.dump(data, handle, ensure_ascii=False, indent=2)
        handle.write("\n")

    print("rewritten:", SRC)
    for index, page in enumerate(data["pages"]):
        print(" page", index, page["name"], "elements", len(page["elements"]))


if __name__ == "__main__":
    main()
