# -*- coding: utf-8 -*-
"""更新打包说明文案，并把图注宽度对齐内容区。"""
import json

PATH = "Books/guide_counterfeiter.json"

ZH_OLD = "打包机不用电池、不用模块：把假钞拖进左边的格子，先在右边选目标档位，再点「打包」。\n\n5 张 → 散叠\u3000\u30002 散叠 → 一捆\n5 捆 → 一盒\u3000\u30004 盒 → 一提箱\n\n打好的东西都能双击打开，随时查看、取出或补进里面的钱。"
ZH_NEW = "打包机不用电池、不用模块：把散钞拖进左边的格子，先在右边选目标档位，再点「打包」。\n\n5 张 → 散叠\u3000\u300010 张 → 一捆\n50 张 → 一盒\u3000\u3000200 张 → 一提箱\n\n散钞可以直接打成任意档位；每种包装双击打开都是一张张钞票，随时能取出或补进。"
EN_NEW = ("The packer needs neither battery nor modules: drop loose notes into the left grid, "
          "pick a target tier, then click Pack.\n\n5 notes -> stack\u3000\u300010 notes -> bundle\n"
          "50 notes -> box\u3000\u3000200 notes -> case\n\nLoose notes go straight into any tier; "
          "every pack opens as individual notes you can take out or top up.")

CAPTIONS = ("造纸机 / 调墨机 / 印钞机 / 打包机", "单张 — 散叠 — 捆 — 盒 — 提箱")


def main():
    with open(PATH, encoding="utf-8") as handle:
        data = json.load(handle)

    replaced = 0
    for page in data["pages"]:
        for element in page["elements"]:
            if element.get("text") == ZH_OLD:
                element["text"] = ZH_NEW
                element.setdefault("translations", {})["en"] = EN_NEW
                replaced += 1
            if element.get("text") in CAPTIONS:
                element["w"] = 242.0

    with open(PATH, "w", encoding="utf-8") as handle:
        json.dump(data, handle, ensure_ascii=False, indent=2)
        handle.write("\n")
    print("text replaced:", replaced)


if __name__ == "__main__":
    main()
