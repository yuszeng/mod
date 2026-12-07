# 地下印钞 Mod · 制作计划

> 最后更新：2026-12-07
> 当前状态：**Phase 1～3 核心功能均已进游戏并跑通试玩（含电子元件拖拽升级、自动打包、打包机全档互转、灰手套·山姆高名片/电话/次日上门/收购）。**
> 本文档就是本项目的唯一事实来源。新会话请先读完本文，再动手。

## 剩余待完成

1. **最终实机验收**：确认指南新排版与封面、油墨 20 mL 耗墨、限定版刻版耐久与小偷掉落、打包机大转小多余变散钞、山姆高立绘与名片大小

<details>
<summary>历史收工记录（2026-12-07 晚上已全部解决）</summary>

明天先改这两件，不要从猜测重写：

1. **电子元件拖到印钞机上仍然不能升级。**
   - 原版工厂是 `MaterialDirectory.Electronic()` / `RareElectronic()`，物品 ID 是 `common_electronic`（+1）、`rare_electronic`（+3），贴图键是 `electronic1` / `electronic2`。不是 `electronic_parts`。
   - 已挂的补丁：`MaterialDirectory.Electronic/RareElectronic` 后置补丁（`Delegate.Combine` 追加 `may/can/onThisTargetItemFunc`），以及 `GameItem.MayTarget` / `CanTarget` / `Target`。方法名是 `Target`，不是 `OnTarget`。
   - `mayThisTargetItemFunc` 是 AND 聚合，回调里对非印钞机必须返回 true，否则会否决原版冰箱升级；对印钞机即使返回 true，也会被原版回调的 false 一起否掉。所以真正生效应该靠 `MayTarget` 后置补丁把结果改成 true。
   - 印钞机 identifier 是 `counterfeit_printer`（`ModItemIds.Printer` 已含前缀），不要再拼 `modId:`。
   - 存档里已经生成的旧电子元件不会重新走工厂，测的时候要用新拿的元件。

2. **灰手套 · 山姆高的电话打不通，也没有名片。**
   - 号码定为 **8813**（曾写成 0813 / 555199，以 8813 为准）。
   - 原版结构：`PlayerStore.PhoneClientDict` 的值是 `StorePhoneClient`。卖矿商是 `PhoneClientList.CreateMining()`：`phoneClientType = Supplier`、`cooldownDuration = 5`、`dialogFuncId` + `locID` + `displayName`。电话簿要显示还得 `dialedBefore = true`（`ShownInPhoneBook` 看的是这个，外加 `phoneState` 不能是 5）。
   - 对话表是 `PhoneClientList.DialogFuncs`，类型 `Func<StorePhoneClient, Dialogue>`。现在的对话函数只打日志并 `return new Dialogue()`，没有真正的台词。
   - 原版名片是物品，不是头像：`card_mining` / `card_pharma` / `card_chem` / `card_brewer` / `card_rev`。解锁中间人时应发一张自己的名片，用过之后才写入电话簿。这张名片还没做。
   - 人脉卡上的灰手套立绘是 `Textures/Items/sam_gao_npc.png`（裁切半身）。完整原图在 `docs/art/sam_gao_npc_full.png`。人脉节点图标仍是 `skill_counterfeiter.png`、`victor_buy_cash.png`。

另外已经改过、明天如果存档还是旧表现，先确认是不是旧档：
</details>

- 解锁「地下印钞」曾用错误 ID 在地上生成 4 个问号物品，丢掉即可。补发已改为 `DirectoryMaster.Item(ModItemIds.PaperMaker/InkMixer/Printer/Packer)`，店里已有的不重复给。
- 基础材料分类已从 `BASIC_MATERIAL` 改成 `MATERIAL_TAG` + `TypeHelper.MATERIAL`。
- 自动打包代码在 `MoneyPrinter.FinishBatch`，读 `PrinterUpgrade.GetLevel`。升级本身没生效时，等级会一直是 0。

---

## 〇、已锁定决策（2026-12-06 确认，不再反复讨论）

| 项目 | 决定 |
|---|---|
| 模组 ID / 名称 | `counterfeit_press` / “地下印钞”。`manifest.xml` 与 `csproj` 安装目录一次改到位；程序集/DLL 仍叫 `MyFirstMod.dll`，只改 ID，不做工程级重命名 |
| 油墨 | **注册 4 种自定义液体** `ink_poor / ink_normal / ink_high / ink_color`（一档一色，原版瓶子靠液体颜色上色），油墨罐走原版液体容器（mL）逻辑，见 6.4 |
| 机器运行方式 | 造纸机 / 调墨机 / 印钞机 = 原版风格（电池 + 模块 + 每日进度）；**打包机例外**：按钮即时制作，不接电池/模块/天数 |
| `cash_stack_*` | 作为“散叠 5 张”，可散卖（Phase 2 注册；Phase 1 先用单张 + 散叠两种形态验收） |
| 限定版面额 | **1500** |
| 电话系统 | 做真正的电话呼叫：写入 `PlayerStore.PhoneClientDict` + `PhoneClientList.DialogFuncs`（已验证可行，见 6.2） |
| 印钞机升级 | 用实物电子元件分 3 级升级：Lv1 自动装订 → Lv2 自动装箱 → Lv3 自动装柜，见 4.4 / 6.5 |
| 升级交互 | **原版拖拽**：把电子元件拖到印钞机上，`common` +1 点、`rare` +3 点，需求 4 / 10 / 20 点 |
| 每周期产量 | **工作量模型**：一次任务 = 1 批（1 版纸 + 半罐墨 = 30 张小额 / 10 张大额），工作量 劣20/普30/高40/顶50，性能模块提速 → 天数 2/3/4/5，见 4.3 |
| 自动打包 | 带开/关开关；每级额外耗电 +2 / +4 / +6 |
| 假钞定价 | **面额 × 品质折扣（25/50/75/100%）**，售价永不超过面额；5 面额 × 4 品质全部正毛利，见 10.6 |
| 上线方式 | 三台机器**照抄基因编辑机的“工作量”模型**：基础速度 10，进度满才产出一批；工作量 劣20/普30/高40/顶50，性能模块提速 |
| 博士货架 | 常驻，但每样只卖一台：已拥有不上架，卖掉后自动重新出现（`IsItemOwned` 判断） |
| 数值配置 | 全部数值走原生 `ModConfig`，游戏内「主菜单 → 模组 → 齿轮」可调，见第十二节 |

---

## 一、项目基本信息

| 项目 | 内容 |
|---|---|
| 游戏 | 《深空当铺：可能是偷的》（Probably Stolen） |
| 游戏实际版本 | **0.46D**（`Application.version`，取自 `globalgamemanagers` 的 bundleVersion；`<GameVersions>` 据此写 `0.46D`，归一化后等价于 `0.46`） |
| 引擎 / 加载器 | Unity + 游戏原生 C# Mod 加载器（`IMod` 接口）+ Harmony |
| 工程目录 | `D:\gitProject\MyFirstMod` |
| 目标框架 | `netstandard2.1` |
| 游戏目录 | `C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen` |
| 编译安装 | `dotnet build -c Release` → 自动复制 DLL/贴图到 `Mods\MyFirstMod\` |
| 官方文档仓库 | `D:\gitProject\probably-stolen-modding`（`ModdingGuide.zh-CN.md` 为必读） |
| 反编译工具 | `ilspycmd`（已安装，用于确认游戏内部 API） |
| Python | 3.12 + Pillow（美术生成脚本） |

**坐标基准**：背包 1 格 = 16×16 像素（`UISettings.gridSize = 16`）。所有物品贴图尺寸 = 格数 × 16。

---

## 二、玩法闭环

```
博士处购买设备/刻版
        ↓
造纸机（原版水 + 韧棉纤维）→ 整版纸（30 印位：30 张小额 / 10 张大额）
调墨机（原版水纯度 + 金属锭纯度 + 梦帽菇）→ 油墨（液体，按 mL 消耗）
        ↓
印钞机（刻版 + 纸 + 墨）→ 散钞（4 档品质 × 5 种面额，按工作量出批：劣1天/普2天/高3天/顶4天）
        ↓
两条打包路线：
  ① 前期：打包机手动  → 散叠 → 一捆(10) → 一盒(5 捆) → 一提箱(4 盒)
  ② 后期：印钞机拖电子元件升级 → 自动打包，直接产出一捆/一盒/一提箱
        ↓
出货：柜台散卖（议价高、有被查风险） / 维克托批发（秒收、价 80~90%）
        ↓
通缉值上升 → 价格惩罚 / 拒接电话 → 花钱消灾
```

设计目标：前期用脏水 + 废料挣启动资金；中期靠净水 + 高纯度金属锭稳定出货，并用电子元件把印钞机升成自动打包；后期用 98% 极纯水 + 完美金属锭做顶级假钞（去掉【违禁品】标签，可合法流通）。

---

## 三、已定稿美术资产（已复制到 `Textures\Items\`）

全部为透明背景 PNG 像素画，风格：顶面暖米白（`#D5D2B8`）、正面冷灰蓝（`#80929B`）、无 1px 纯黑外描边、2.5D 俯视不露侧面、数字用 3×5 点阵无阴影。

### 3.1 机器（第 1 批，4 张）

| 文件名 | 尺寸 | 格数 | 说明 |
|---|---|---|---|
| `money_printer.png` | 64×48 | 4×3 | 假钞印钞机：进纸斗、观察窗、出钞口、指示灯 |
| `paper_maker.png` | 48×48 | 3×3 | 特种造纸机：压辊 + 烘烤灯流水线 |
| `ink_mixer.png` | 48×48 | 3×3 | 调墨机：三瓶离心搅拌台 |
| `cash_packer.png` | 48×48 | 3×3 | 打包机：热缩封包 + 膜卷 |

> 机器的格数现在**必须铺满整张贴图**：`SetSpriteAndShapeFromMod` 是按 alpha 采样算形状的，
> 贴图里空一行就会缺一格。2026-12-06 已把三台 3×3 机器的顶格画满，并在代码里用
> `GridShapeBuilder(w,h).SetDataFill(1)` 显式兜底。

### 3.2 纸张与刻版（第 2 批，9 张）

| 文件名 | 尺寸 | 格数 | 说明 |
|---|---|---|---|
| `paper_rough.png` | 32×32 | 2×2 | 再生粗糙纸（灰黄、毛边） |
| `paper_security.png` | 32×32 | 2×2 | 防伪水印纸（偏白、安全线） |
| `paper_polymer.png` | 32×32 | 2×2 | 特种防伪纸（微反光、金色压膜） |
| `plate_50.png` ~ `plate_1000.png` | 32×16 | 2×1 | 金属刻版 4 种面额（钢/蓝/铜/金）；`plate_10.png` 保留但不启用 |
| `plate_limited.png` | 32×16 | 2×1 | 限定刻版（镀金 + 星徽，刻字 `LTD`） |

### 3.3 假钞与打包（第 3 批，30 张）

每个形态都有 6 个文件，后缀为 `_10 / _50 / _100 / _500 / _1000 / _limited`（`_10` 保留但不启用）。

| 文件名 | 尺寸 | 格数 | 说明 |
|---|---|---|---|
| `cash_note_*.png` | 32×16 | 2×1 | **单张**假钞，印钞机一次产出一张（有水印菱纹、红色印章、全息条） |
| `cash_stack_*.png` | 32×16 | 2×1 | **散叠 5 张**，可直接散卖（Phase 2 注册） |
| `cash_bundle_*.png` | 32×32 | 2×2 | **一捆**：6 层叠放 + 十字封带 + 红封签，印面额 |
| `cash_box_*.png` | 48×32 | 3×2 | **一盒**：牛皮纸打包箱 + 封箱胶带 + 运单标签（印面额） |
| `cash_case_*.png` | 48×48 | 3×3 | **一提箱**：银色铝箱 + 拱形提手 + 双密码锁 + 铭牌（印面额） |

### 3.4 第 4 批（已定稿）

| 文件名 | 尺寸 | 用途 |
|---|---|---|
| `victor_contact.png` | 72×72 | “灰手套”维克托头像，用于王尔德人脉卡片 |
| `guide_counterfeiter.png` | 32×32 | 指南书物品图标（`Books/guide_counterfeiter.json` 的 `item.sprite`） |
| `preview.png` | 16:9 | Steam 创意工坊封面 |

> 封面上架才需要，`csproj` 里已用 `Condition="Exists(...)"` 处理缺失，不会导致编译失败。

### 3.5 美术生成脚本（可重新生成/微调）

脚本已归档到 `docs\art\gen\`，输出目录已改为项目的 `Textures\Items`，可直接运行：

```powershell
cd D:\gitProject\MyFirstMod\docs\art\gen
python gen_batch1_machines.py   # 4 台机器
python gen_batch2_materials.py  # 3 种纸 + 6 个刻版
python gen_batch3_cash.py       # 单张/一捆/一盒/一提箱
python gen_batch4_icons.py      # 职业图标 + 维克托图标 + 指南书图标
```

`gen_batch3_cash.py` 会拿 `docs\art\v1_reference\cash_*.png` 做逐字节比对，确认“叠钞”没有被画走样。
预览图在 `docs\art\`。

---

## 四、内容设计（配方 / 消耗 / 品质）

### 4.1 造纸机（每张整版纸消耗 **250 mL 原版水**）

| 产出纸张 | 水纯度要求 | 材料（韧棉纤维） |
|---|---|---|
| 再生粗糙纸 | 任意（脏水也行） | `kotton_fiber` ×2 |
| 防伪水印纸 | ≥ 70% | `kotton_fiber` ×4 |
| 特种防伪纸 | ≥ 98% | `kotton_fiber` ×6 |

> **2026-12-06 配方统一**：三档纸只用「韧棉纤维」（`kotton_fiber`）一种原料，档位越高只是用量更多。
> 之前“任意纤维 / 线材 / 菌菇”的候选全部取消——玩家只需种一种作物，说明与机器摘要也不会再和配方打架。

整版纸有 **30 个印位**（`DurabilityHelper.InitItemWithDurability(item, 30)`），**小面额每张 −1、大面额每张 −3**，即一版纸能印 30 张小额或 10 张大额。
游戏 `GameItem` 已有 `durability` / `maxDurability` 字段，优先直接复用（见技术方案）。

> 大面额吃 3 印位而不是 2：500 以上要做防伪压膜、变色油墨套印、安全线，工艺量本来就高。

**工作量（照抄基因编辑机 `MachineDnaManipulator`）**：一次任务 = 1 版纸，做完才产出。

| 纸张 | 工作量 | 基础天数 |
|---|---|---|
| 再生粗糙纸 | 15 | 2 天 |
| 防伪水印纸 | 30 | 3 天 |
| 特种防伪纸 | 45 | 5 天 |

**定价（成本加成）**：`unitValue = (材料 + 水) × 1.2`，再取 5 的整数。明细见 10.2。

### 4.2 调墨机（消耗 **300 mL 水** → 产出 **1 罐 600 mL 油墨**）

| 产出油墨 | 水纯度 | 金属锭纯度 | 梦帽菇 |
|---|---|---|---|
| 劣质油墨 | 任意 | 极低 / 低 ×1 | `dream_cap` ×1 |
| 普通油墨 | ≥ 70% | 一般 ×1 | `dream_cap` ×2 |
| 高级油墨 | ≥ 90% | 高 ×1 | `dream_cap` ×3 |
| 变色油墨 | ≥ 98% | 极高 / 完美 ×1 + `rare_ore` ×1 | `dream_cap` ×4 |

> **2026-12-06 配方统一**：四档墨只用「梦帽菇」（`dream_cap`）一种原料，档位越高只是用量更多；
> 变色墨额外吃 1 份稀有金属矿石（`rare_ore`），既是“会变色”的工艺理由，也让顶档墨有辨识度。
> 梦帽菇本身是原版 2 级违禁品，拿它调墨正合“地下印钞”的设定。

油墨是**自定义液体**（`Liquid` 标识 `ink_poor / ink_normal / ink_high / ink_color`，一档一色），装进原版水瓶外形的“油墨罐”使用；每罐固定 **600 mL**，机器按 mL 扣减。油墨罐同时记录等级（劣质/普通/高级/变色），等级由本次调墨的输入决定。

> 300 mL 水 + 金属粉 + 色素 → 600 mL 墨，体积翻倍是“兑入溶剂”的设定，不与原版水有任何耦合。
> **一罐 600 mL = 60 印位 = 2 版纸 = 2 批**，纸墨比固定 2:1，玩家不用凑整也能一直开工。

**工作量**：一次任务 = 1 罐（600 mL），做完才产出。

| 油墨 | 工作量 | 基础天数 |
|---|---|---|
| 劣质油墨 | 15 | 2 天 |
| 普通油墨 | 30 | 3 天 |
| 高级油墨 | 40 | 4 天 |
| 变色油墨 | 45 | 5 天 |

**定价（成本加成）**：`unitValue = (材料 + 水) × 1.2`，再取 5 的整数。明细见 10.3。

### 4.3 印钞机（刻版不消耗 + 纸 + 墨）

**统一按“印位”算消耗**：一版纸 **30 印位**、一罐墨 **600 mL（= 60 印位，每印位 10 mL）**，即 **2 版纸 = 1 罐墨**。

| 面额档 | 每张耗纸 | 每张耗墨 | 一版纸能印 | 一罐墨能印 |
|---|---|---|---|---|
| 50 / 100 | 1 印位（−1 耐久） | 10 mL | 30 张 | 60 张（2 版） |
| 500 / 1000 / 1500 | 3 印位（−3 耐久） | 30 mL | 10 张 | 20 张（2 版） |

> **一个生产批次 = 1 版纸 + 半罐墨**：小面额出 30 张，大面额出 10 张，都吃满 30 印位。
> 纸是节奏瓶颈（1 张纸管 1 批），墨是余量（1 罐管 2 批），所以墨机不会追着印钞机跑。
> **大面额每批只有 10 张**，这是控住终局收入的主要手段：同样一版纸，面额越高出得越少。

**品质矩阵（木桶效应：取纸与墨中较差的一方）**

| 纸 ＼ 墨 | 劣质 | 普通 | 高级 | 变色 |
|---|---|---|---|---|
| 再生粗糙纸 | 劣质 | 普通 | 普通（纸封顶） | 普通（纸封顶） |
| 防伪水印纸 | 劣质 | 普通 | 高级 | 高级（无压膜层，去不掉违禁品） |
| 特种防伪纸 | 劣质 | 普通 | 高级 | **顶级（移除【违禁品】标签）** |

机器窗口需要实时提示预计产出，例如“当前预计产出：高级假钞（受纸张限制）”。

**工作量（照抄 `MachineDnaManipulator`，品质越高越费工）**

| 品质 | 工作量 | 基础天数 |
|---|---|---|
| 劣质 | 20 | 2 天 |
| 普通 | 30 | 3 天 |
| 高级 | 40 | 4 天 |
| 顶级 | 50 | 5 天 |

```csharp
// 三台机器共用这一套"工作量"模型，完全沿用基因编辑机的原版进程字段
// BASE_PROCESSING_SPEED_TAG = 10、MACHINE_PERFORMANCE_RATIO_INT = 2
// 原版 ApplyBasicModuleEffect 会自动算出：speed = 10 + 10 * perf% / 2 / 100
// 即 性能 +100% → 速度 15，+200% → 20，+400% → 30
//
// 一次任务 = 一个批次。每天加一次速度，进度到 target 就产出这一批。
MachineProgressHelper.InitProgressTypeMachine(machine, BASE_PROCESSING_SPEED); // 10
MachineProgressHelper.StartProgressTypeMachine(machine, workOfThisBatch);     // 20/30/40/50

// 周期末（onCycleEndSlotItemFunc）：
if (MachineProgressHelper.GetMachineState(machine) == "STATE_READY")
{
    if (CanStart(machine) && MachineHelper.TryDrawCyclePower(machine, batterySlot))
        MachineProgressHelper.StartProgressTypeMachine(machine, workOfThisBatch);
}
else if (state == "STATE_WORKING" && MachineHelper.TryDrawCyclePower(machine, batterySlot))
{
    MachineProgressHelper.ContinueProgressTypeMachine(machine);   // 进度 += 当前速度
    if (MachineProgressHelper.IsProgressTypeMachineFinished(machine))
    {
        ProduceBatch(machine);                                     // 扣纸/扣墨 + 产出整批
        MachineProgressHelper.FinishProgressTypeMachine(machine);
    }
}
```

**性能 → 天数**（三台机器通用）

| 性能模块加成 | 每日工作量 | 劣质 | 普通 | 高级 | 顶级 |
|---|---|---|---|---|---|
| +0% | 10 | 2 天 | 3 天 | 4 天 | 5 天 |
| +100% | 15 | 2 天 | 2 天 | 3 天 | 4 天 |
| +200% | 20 | 1 天 | 2 天 | 2 天 | 3 天 |
| +400% | 30 | 1 天 | 1 天 | 2 天 | 2 天 |

> **这就是“越高品质越吃性能”的落地方式**：顶级钞在工作量 50 下，没有性能模块要 5 天一批；
> 堆到 +400% 性能后压到 2 天，日均产量 2.5 倍。玩家想让高级/顶级跑起来，必须持续投性能模块。

> 质量模块**不改成品品质**（品质由纸+墨的木桶决定，否则质量模块能把水印纸顶到顶级，破坏“只有特种纸能去违禁标签”的核心设计），
> 但会**降低工作量**（代表校准精度、减少返工）：`实际工作量 = 工作量 × (100 - 质量加成/2) / 100`，最多降 40%。
> 这样质量模块在四台机器上都有用，又不会抢走“特种纸才能出顶级”的设计。

**启动与产出校验**：任何一个条件不满足就不启动本批次（和原版机器“输出满了就停”一致）：

```
可开工 = 纸剩余印位 >= 本批印位  且  墨剩余 mL >= 本批 mL  且  输出区还能放下本批张数
```

注意大面额每张吃 **3 印位**、一次出 10 张（共 30 印位），输出区要能一次放下 10 张，否则不启动——宁可多等一天也不要卡在半批。

**输出格尺寸（本次补定义）**

| 机器 | 输出区 | 格数 | 说明 |
|---|---|---|---|
| 造纸机 | `GameGridInventory(3, 3)` | 9 格 | 一版纸 2×2，最多囤 2 张 |
| 调墨机 | `GameGridInventory(3, 3)` | 9 格 | 一罐墨 2×2，最多囤 2 罐 |
| 印钞机 | `GameGridInventory(10, 6)` | **60 格** | 散钞 2×1，**一行 5 张 × 6 行 = 正好 30 张 = 1 批** |
| 打包机 | `GameGridInventory(4, 4)` | 16 格 | 打包产物最大 3×3 |

> 印钞机 10×6 是特意对齐的：满批 30 张散钞（占 30 格）或 10 张大额（占 20 格）都放得下，自动打包打开后还会继续腾出空间。
> 原版 `MachinePrinter` 的输入区就是 `(9, 6)`，加宽一列在窗口里不会溢出。

### 4.4 印钞机电子升级与自动打包

用**电子元件**给印钞机装“自动打包”模块，共 3 级，逐级解锁更高形态的产出。升级只是改变**产出形态**，不改变每张的纸/墨成本，也不改变品质矩阵。

**升级方式：直接把电子元件拖到印钞机上**（和原版冰箱 / 水箱 / RAS 一样的手感）。

| 拖入的东西 | 升级点数 |
|---|---|
| `common_electronic` | +1 |
| `rare_electronic` | +3 |

| 等级 | 名称 | 效果 | 需要点数 | 额外耗电 |
|---|---|---|---|---|
| Lv0 | 出厂 | 只出单张散钞 | — | — |
| Lv1 | 自动装订 | 5 张 → 1 散叠，2 散叠 → 1 捆 | 4 | +2 |
| Lv2 | 自动装箱 | 5 捆 → 1 盒 | 10 | +4 |
| Lv3 | 自动装柜 | 4 盒 → 1 提箱 | 20 | +6 |

- 点数**每级重新累计**：升到 Lv1 后进度归零，再攒 10 点升 Lv2，再 20 点升 Lv3；
- 总共约 34 点 ≈ 34 个普通电子元件（或混着稀有电子元件更快），把电子元件变成一个持续消耗品；
- 拖入后立刻生效，无需打开窗口；满级后再拖电子元件不会有任何反应（不会白吃材料）。

规则：

1. **合并方向只向上、不向下**：散钞 → 散叠 → 捆 → 盒 → 提箱，每级处理完再进入下一级，循环到无法继续合并为止；
2. **只合并同面额、同品质**的物品，不同面额/品质各自攒；
3. **只合并本模组物品**（ID 前缀 `counterfeit_`），输出区里玩家放的其他物品绝不触碰；
4. **合并发生在每次印钞周期结束时**，范围仅限输出区；合成后占用格子只会变少，不存在“放不下”；
5. **自动打包开关**：机器窗口末尾有一个控制面板（`MachineryRadioButton` + 状态文本），玩家可随时关掉，关掉后恢复出散钞（不然升级后想散卖就没路了）；
6. 升级**永久生效**，等级与进度都存在机器自身的 tag 上，随机器存档；升级后机器 `unitValue` 同步增加（原版冰箱/RAS 的做法）；
7. 升级不消耗打包机，也不需要打包机在场——“自动打包”是印钞机内置能力；
8. 盒的 +5%、提箱的 +10% 价值加成与打包机产出的完全一致，同 ID 同价值，可以正常叠放/卖出。

> 表现上：基础劣质 2 天、普通 3 天、高级 4 天、顶级 5 天，一批 30 张散钞（大面额 10 张）。Lv1 起每 5 张合成散叠、2 散叠合成捆（一批 30 张 = 6 散叠 = 3 捆），Lv2 起 5 捆合成盒，Lv3 起 4 盒合成提箱。堆性能模块压缩天数后，攒捆/攒盒的速度等比加快。

### 4.5 打包机

| 输入 | 输出 | 价值 |
|---|---|---|
| 5 张同面额同品质假钞 | 1 散叠 | = 5 张之和 |
| 10 张同面额同品质假钞 | 1 捆 | = 10 张之和 |
| 50 张同面额同品质假钞 | 1 盒 | +5% |
| 200 张同面额同品质假钞 | 1 提箱 | +10% |

> **2026-12 调整**：所有包装档位都直接吃单张散钞，不再“散叠→捆→盒”逐级嵌套；
> 每种包装打开后看到的都是一张张可以单独取走的钞票。旧存档里的嵌套内容会在读档时自动展开。

打包机是**按钮即时制作**：不接电池、模块和每日周期，放入材料点按钮立刻出结果（见第 0 节决策）。

一次按钮只处理**一档**合成（优先最高档），不做连锁：放 200 张散钞选“提箱”点一次 → 1 个提箱；选“盒” → 4 个盒。这样每一步结果都看得见，也避免误操作一口气把散钞全压成提箱。

它和印钞机自动打包的关系：打包机是**前期手动版**（600 块，谁都能用），印钞机升级是**后期自动化版**（吃电子元件、逐级解锁）。两者产出同一个物品 ID、同一套价值规则，所以可以混着用、混着卖。

### 4.6 价格

**设备与刻版（博士处出售）**

| 项目 | 价格 |
|---|---|
| 造纸机 / 调墨机 | 450 / 450 |
| 假钞印钞机 / 打包机 | 850 / 600 |
| 刻版 50 / 100 / 500 / 1000 | 400 / 900 / 2200 / 4500 |
| 限定刻版（1500） | 博士不卖；小偷 2%~5% 概率带回来，收购价 1500 |

**印钞机升级**只收实物电子元件，不收现金（普通电子约 33 / 稀有电子约 350，折算总成本约 1100~2000）：

| 等级 | 需要点数（`common` = 1 点，`rare` = 3 点） |
|---|---|
| Lv1 自动装订 | 4 点 |
| Lv2 自动装箱 | 10 点 |
| Lv3 自动装柜 | 20 点 |

**假钞价值 = 面额 × 品质折扣**（v5：**售价永不超过面额**，完整表见 10.6）

> ⚠ 光把 `unitValue` 定成这个价还不够：柜台卖给"接受加成"的客户时，游戏会再叠一层零售加成，
> 报价就会超过面额。必须给假钞挂一个 0 值的 `retailMarkUp` 特性把加成压成 0，做法见第十三节。

```
售价 = round5( 面额 × 品质折扣[品质] )
品质折扣：劣 25% / 普 50% / 高 75% / 顶 100%
```

| 品质 | 折扣 | 作用 | 违禁品等级 |
|---|---|---|---|
| 劣质 | 25% | 前期回本 | LOW(1) |
| 普通 | 50% | 主力过渡 | MID(2) |
| 高级 | 75% | 稳定盈利 | HIGH(3) |
| 顶级 | 100% | **最赚，且无【违禁品】标签** | 无 |

> 顶级 = **正好面值**，不会超过。品质越高，能换回的面额比例越高，这就是「品质越好赚越多」。
> 限定版面额 **1500**（已定），同样封顶 100%，不会出现“一箱几十万”。

**出货渠道**：柜台散卖按游戏议价（价高但慢）；维克托批发按基础价值 80%~90% 秒收。

---

## 五、“灰手套”维克托与通缉值

1. **解锁**：王尔德人脉面板新增卡片“地下印钞中间人”（解锁费约 1200），走原生 `ModHelper.AddNetworkUpgrade`。
2. **来访**：解锁后进入客户池，每隔几天主动来收一次；也可通过电话叫来。
3. **通缉值（0~100）**：
   - 卖带【违禁品】的假钞、或大批量卖给维克托 → 上涨；顶级假钞卖散客不涨。
   - ≥50%：维克托警告“风声紧”，收购价打折。
   - ≥80%：他停接电话 2~3 天，商店安检事件概率上升。
   - 消灾：王尔德面板里加一个**可重复购买（带冷却）**的“买通巡逻队 / 销毁印账”项目，花钱降通缉值。

> 通缉值优先做成**模组自有数值**（存进模组存档数据），不硬改原版系统，风险最低。

---

## 六、技术方案与已验证 API

### 6.1 官方指南支持（可直接用）

```csharp
// 1. 注册物品（必须在 OnModItemDirectoryInit 里）
//    modId 取 manifest.xml 的 <ID>，统一从 Manifest 读取，不要到处硬编码
ModHook.OnModItemDirectoryInit += RegisterItems;
void RegisterItems(ModItemDirectory dir) {
    dir.Add("counterfeit_printer", () => {
        GameItem item = ItemDirectory.CreateEmptyItem("counterfeit_printer");
        item.name = "假钞印钞机";
        item.unitValue = 850;
        item.SetSpriteAndShapeFromMod(modId, "money_printer"); // (modId, 文件名不含扩展名)
        return item;
    });
}
```

- **贴图规则**：`Textures/Items/*.png` 必须**平铺**（不递归），键 = 文件名；模组 ID 取 `manifest.xml` 的 `<ID>`，**不是**文件夹名。查不到会退化成“unknown”占位图。
- **机器窗口**：`MachineHelper.CreateMachineryWindow(canMove, MachineHelper.PowerPanel(battery), MachineHelper.Panel("Input", grid, "input"), ...)` + `MachineHelper.SetupBatterySlot`；控件用 `MachineryButton` / `MachineryProgressBar` / `MachineryText.Status`。
- **博士货架**：`ModHook.OnPlaceInventorInventoryItemEarly/Late`，回调里用 `PlayerStore.Instance.AddDirectSellingItemToTable(itemId)`（已在程序集确认存在）。
- **王尔德人脉**：`ModHelper.AddNetworkUpgrade(modId, id, cost, subtitle, title, description, onUnlock, ...)`，可重复项带冷却。
- **掉落表（小偷带限定刻版）**：`ModHelper.RegisterLootTable` 或 `LootTables/*.json`，按 2%~5% 权重加进对应表。
- **本地化**：`Localization/en.csv`、`Localization/zh.csv`，UTF-8 无表头，`键,文本`，用 `ModHelper.GetLocalized("key")`。
- **存档数据**：`ModHelper.GetModData` / `ModData`（通缉值、机器进度等）。
- **声音**：`ModHelper.PlaySound2(modId, 键)`。

### 6.2 已反编译确认的 API（2026-12-06 核实，Phase 1 直接用）

| API | 用途 | 结论 |
|---|---|---|
| `WaterHelper.GetWaterPurity(item)` | 水纯度 | 返回 **0～10000**（98% = 9800） |
| `WaterHelper.GetTotalVolume` / `RemoveMl` | 水量读取 / 按 mL 扣水 | 可直接用 |
| `DurabilityHelper.InitItemWithDurability(item, 20)` / `ChangeDurability` | 整版纸印位 | 原版工具提示自动显示 `Durability: x/20` |
| `IngotPurityHelper.GetPurity(item)` | 金属锭纯度 | 6 档：`VERY_LOW / LOW / FAIR / HIGH / VERY_HIGH / PERFECT`，正好对上配方表 |
| `ContrabandHelper.InitContrabandItem(item, level)` / `RemoveContrabandStatus` | 违禁品标签 | 原版安检、议价、扣押全部识别；顶级假钞用后者去标签 |
| `onCycleEndSlotItemFunc` | 每日机器结算入口 | `PlayerStore` 每日调用，三台原版风格机器都在这里干活 |
| `MachineProgressHelper.*` | 进度型机器 | 照抄 `MachinePrinter` 的启动/继续/完成流程 |
| `PlayerStore.PhoneClientDict`（public `Dictionary<long, StorePhoneClient>`） | 电话联系人 | **可写**，电话簿/拨打/冷却都读它 |
| `PhoneClientList.DialogFuncs`（public static） | 电话对话 | **可写**，可加入自己的对话函数 |
| `Liquid.Liquids` / `Liquid.LiquidDict`（public static） | 自定义液体 | **可追加**，见 6.4 的注意事项 |

### 6.3 原版风格机器的最小实现模板

造纸机 / 调墨机 / 印钞机统一照抄 `MachinePrinter` + `MachineDnaManipulator`（后者提供工作量模型）：

1. 窗口：`PowerPanel` + 模块面板 + 输入槽 + 输出槽（**面板顺序 = 存档顺序**，一次定好，发布后只能在末尾追加）；
2. `MachineryHelper.InitMachinery` → `MachineHelper.SetupBatterySlot` → `MachineHelper.SetupModuleBay` → `MachineProgressHelper.InitProgressTypeMachine`；
3. `onCycleEndSlotItemFunc` 里：校验输入 → `MachineHelper.CanPower` → `PowerHelper.DrawPowerSource` → `Start/ContinueProgressTypeMachine` → 完成时扣材料、写输出；
4. 进度按“工作量”推进：`InitProgressTypeMachine(machine, 10)` + `StartProgressTypeMachine(machine, 本批工作量)`，每天 `ContinueProgressTypeMachine` 加一次速度，满即产出一批；性能模块通过 `MACHINE_PERFORMANCE_RATIO_INT = 2` 提速（照抄 `MachineDnaManipulator`）。

打包机不套这个模板：`MachineHelper.CreateMachineryWindow` + 一个 `MachineryButton`，点击时同步校验并产出。

### 6.4 自定义液体 `ink_*` 的落地方式（有坑，按此实现）

**结论：油墨是 4 种液体，不是 1 种**——`ink_poor / ink_normal / ink_high / ink_color`。
原因：原版瓶子靠 `Liquid.color` 上色（遮罩 × tint），一种液体只对应一种颜色；四档要一眼可分，只能一档一液体。
罐子等级固定写在物品 ID 上（`counterfeit_ink_poor …`），液体只负责颜色与毫升数。

注册时机：`ModEntry.OnEnable`（此时游戏 Liquid 静态表已初始化，且早于任何油墨罐物品被创建）。

```csharp
// 1. 每种油墨建一个 Liquid 并追加到两张静态表（实现在 Machines/InkHelper.InkLiquids）
//    注意：Liquid.SetIdentifier 是 private，直接给 identifier 赋值不会生成 part/currentPart，
//    必须手动把这两个字段设成 PART_INK_XXX / CURRENT_PART_INK_XXX（格式与 SetIdentifier 完全一致）。
//    颜色已按 Liquid.GetColorBase 的分组挑过：劣 dark / 普 blue / 高 red / 变色 blue（更亮）
```

必须遵守的规则（否则油墨罐会变成“脏水”或被喝掉）：

1. **不要**给油墨罐加 `LIQUID_CONTAINER_BASE_PRICE_TAG`：否则 `UpdateContainerGoodType` 会把物品类型改成 `WATER`，原版买水的客户会来买油墨；
2. **不要**调用 `ChemicalFeedbackHelper.InitChemicalIntentItem(..., HYDRATION)` / `WaterFeatureHelper.InitWaterFeature`：避免油墨被当成可饮用液体、避免工具提示显示“脏水纯度”；
3. 油墨罐自己只加：`LIQUID_CONTAINER_TAG` + `LIQUID_CONTAINER_CAPACITY`（600000 = 600 mL）+ `GRADUATED_CONTAINER_TAG`（原版体积条）+ 各液体 `CURRENT_PART_*` 标签；
4. 填装/扣墨**直接读写 4 条 `CURRENT_PART_INK_*` 标签**，不要走 `WaterHelper.AddLiquid / RemoveMl`（它们会刷新水质特性、把 `unitValue` 改成水价）。
   `ReadMl` = 4 条相加（混倒过也按总量算）；`WriteMl` = 先清空 4 条、再写本罐 ID 对应的那一条，避免两条标签同时有值；
5. **液面显示**复用原版透明瓶机制：油墨罐用 `Items/water_container3` 的 `normal` 瓶型，并挂 `getItemSpriteModifierForItemFunc`
   → 叠加 `normal_<red|blue|dark>_<档位>`（染 `GetLiquidContainerColor` 返回的罐内颜色）+ `normal_hl_<档位>` 两层遮罩。
   `SpriteHelper.UpdateWaterContainerSprite` 对未知物品 ID 会早退（只认原版那几个瓶子的 identifier），
   所以改完液量后自己调 `GameItemElement.HandleInnateModSprite()` 重绘，不要指望原版刷新；
6. **兜底开关**：万一自定义液体在某个系统（扫描器/存档）出问题，退回“油墨罐 + 自定义 `COUNTERFEIT_INK_ML` 标签”，机器侧只依赖两个读取函数，改动面很小。**不要为了液体去改原版存档结构。**

> 限定的 `1500` 面额、散叠 5 张的 `cash_stack` 都只影响数据表，不影响本节的实现方式。

### 6.5 印钞机升级（拖拽）与自动打包（实现要点）

**等级与进度存储**：不用模组存档数据，直接存机器自身的 tag（随物品存档，天然按机器独立）：

| tag | 含义 |
|---|---|
| `COUNTERFEIT_AUTOPACK_LEVEL_INT` | 0~3，升级等级 |
| `COUNTERFEIT_AUTOPACK_PROGRESS_INT` | 当前等级的升级点数（升满后归零） |
| `COUNTERFEIT_AUTOPACK_ENABLED_BOOL` | 自动打包开关 |

升级时：`machine.ModifyTag(LEVEL, s => s.Enable().SetInt(n + 1))`，刷新耗电（`machinery_drawn_power`）和 `unitValue += 材料价值`，进度归零。

**拖拽升级：给原版电子元件挂目标回调**

原版就是这样做的：`MaterialDirectory.Electronic()` 里给 `common_electronic` 设置了
`may/canThisTargetItemFunc` 与 `onThisTargetItemFunc`，被拖到冰箱/RAS 上就升级。我们照同一套机制，把这台印钞机挂进这条链。

> 指南要求“能用钩子就别用 Harmony”。这里已确认 `ModHook` 只有 `OnModItemDirectoryInit`（只能注册**新**物品），没有“物品被创建后”的钩子，所以只能用一个后置补丁。`MaterialDirectory` 属于 `Assembly-CSharp`，用 `typeof` + 字面方法名是允许的，但 `Electronic` 是私有方法，名字写错就会静默失效——补丁里必须 `try/catch` 并在日志里打一行“拖拽升级已挂载”，启动时看得见。

不要用 `ModItemDirectory.Add` 覆盖原版工厂（会触发 DirectoryMaster 的重复注册警告，且时序依赖目录注册顺序），**用 Harmony 后置补丁**，对存档里已存在的电子元件同样生效（存档加载时 `SaveManager.DecodeNodes` 会重新调用工厂重建物品）：

```csharp
[HarmonyPatch(typeof(MaterialDirectory), "Electronic")]
static class PatchCommonElectronic
{
    // 原版方法返回新物品后，把"可拖到印钞机上升级"挂上去
    static void Postfix(GameItem __result) => PrinterUpgrade.AttachDragHandlers(__result, points: 1);
}

[HarmonyPatch(typeof(MaterialDirectory), "RareElectronic")]
static class PatchRareElectronic
{
    static void Postfix(GameItem __result) => PrinterUpgrade.AttachDragHandlers(__result, points: 3);
}
```

`AttachDragHandlers` 里用 `Delegate.Combine` **追加**，不要覆盖原版已有的回调：

```csharp
static void AttachDragHandlers(GameItem electronics, int points)
{
    Func<GameItem, GameItem, bool> canTarget = (src, target) =>
        IsOurPrinter(target) && GetLevel(target) < MaxLevel;

    electronics.mayThisTargetItemFunc =
        (Func<GameItem, GameItem, bool>)Delegate.Combine(electronics.mayThisTargetItemFunc, canTarget);
    electronics.canThisTargetItemFunc =
        (Func<GameItem, GameItem, bool>)Delegate.Combine(electronics.canThisTargetItemFunc, canTarget);
    electronics.onThisTargetItemFunc =
        (Action<GameItem, GameItem>)Delegate.Combine(electronics.onThisTargetItemFunc,
            (src, target) => TryAddUpgradePoint(target, points, src));
}
```

`TryAddUpgradePoint`：进度 +points → 达到需求就升一级；无论是否升级成功都消耗这个电子元件（`StartingPerkContent.ConsumeUpgradeMaterial(src)`，它内部处理“修补匠”机率不消耗的福利）。

> 注意满级时 `canTarget` 返回 false，玩家拖上去的电子元件不会凭空消失。

**控制面板**（只有开关和状态文本，没有物品栏）：

```csharp
MachineryRadioButton autoPackToggle = new MachineryRadioButton("自动打包", on: true, OnAutoPackToggled);
MachineryText upgradeStatus = MachineryText.Status("upgrade_status", "");
window = MachineHelper.CreateMachineryWindow(true,
    MachineHelper.PowerPanel(battery),
    MachineHelper.Panel("模块", moduleGrid, "module"),
    MachineHelper.Panel("输入", inputGrid, "input"),
    MachineHelper.Panel("刻版", plateSlot, "plate"),
    MachineHelper.Panel("纸", paperSlot, "paper"),
    MachineHelper.Panel("墨", inkSlot, "ink"),
    MachineHelper.Panel("输出", outputGrid, "output"),
    MachineHelper.Panel("打包", MachineryStack.Vertical(autoPackToggle, upgradeStatus), "autopack"));
```

- 这个面板**不含任何物品栏**，`MachineryPanel.CollectStorage` 什么也收集不到，所以不会影响 `MachineHelper.GetBodyStorage` 的索引，加在末尾也不会打乱存档槽位；
- 状态文本显示 `Lv1 自动装订（6/10）` 这样的进度，玩家就知道该继续拖电子元件；
- 开关状态写回机器 tag，`onLoaded` 时恢复按钮状态。

**自动打包算法**（每次印钞周期产出后调用一次）：

```csharp
// 从低级形态往高级形态推，每轮扫一遍输出区；合不动就退出，避免无限循环
void TryAutoPack(GameGridInventory output)
{
    if (!IsAutoPackEnabled(machine)) return;
    int level = GetAutoPackLevel(machine);

    bool mergedAny = true;
    while (mergedAny)
    {
        mergedAny = false;
        // 按 (面额, 品质) 分组，只有同一组内才允许合并
        foreach (var group in GroupCounterfeitItems(output))   // 只扫 ID 前缀 counterfeit_
        {
            if (level >= 1 && TryMerge(group, "note",  "stack",  5)) mergedAny = true;  // 5 张 → 散叠
            if (level >= 1 && TryMerge(group, "stack", "bundle", 2)) mergedAny = true;  // 2 散叠 → 1 捆
            if (level >= 2 && TryMerge(group, "bundle","box",    5)) mergedAny = true;  // 5 捆 → 1 盒
            if (level >= 3 && TryMerge(group, "box",   "case",   4)) mergedAny = true;  // 4 盒 → 1 提箱
        }
    }
}
```

`TryMerge`：数够 N 个就逐个 `Destroy()`，再 `GraphUtils.TryAcceptAll(output, 新形态)`。因为合并后占用格子只减少，不会出现放不下。

**必须注意**：

1. 只在**本模组物品**里扫，且必须在输出区（`outputGrid.childItems`），不要去扫整台机器；
2. 关掉自动打包开关后 `TryAutoPack` 直接返回，玩家可以继续出散钞；
3. 三形态物品必须是**不同 ID**（价值不同），不能靠 count 叠；
4. “打包”控制面板不含物品栏，追加到末尾不会打乱已有存档的物品归属；
5. 拖拽回调用 `Delegate.Combine` 追加，绝不能整体覆盖原版电子元件已有的 `may/can/onThisTargetItemFunc`。

### 6.6 建议代码结构（Phase 1 时按实际 API 落地，不预先空建）

```
ModEntry.cs                 // IMod 入口，只做事件订阅与注销 + 在 Init 里 Define 配置
Content/ModItemIds.cs       // 所有 ID / 面额 / 品质 / 配方表集中处（禁止满代码魔法字符串）
Content/ModBalance.cs       // 全部可调数值的配置入口（见第十二节），业务代码只读这里
Content/ModItems.cs         // 物品注册（循环生成，禁止手写 100 个重复块）
Content/ModLocalization.cs  // 本地化键
UI/ConfigNumberField.cs     // 配置面板滑条旁的数字输入框（Harmony Prefix + 双向同步）
Machines/MachineWindowBase.cs // 三台原版风格机器的公共窗口/校验辅助（打包机不用）
Machines/PaperMaker.cs      // 造纸机窗口 + 配方
Machines/InkMixer.cs        // 调墨机窗口 + 配方（含水的纯度读取、油墨液体写入）
Machines/MoneyPrinter.cs    // 印钞机窗口 + 品质矩阵 + 打包控制面板
Machines/PrinterUpgrade.cs  // 拖拽升级（Harmony 补丁 + 电子元件回调链）、等级/进度/开关 tag、耗电
Machines/AutoPacker.cs      // 自动打包合成（散钞→散叠→捆→盒→提箱）
Machines/CashPacker.cs      // 打包机（Phase 2，按钮即时）
Systems/WantedLevel.cs      // 通缉值（Phase 3）
Npc/Victor.cs               // 维克托人脉/来访/电话（Phase 3）
Localization/en.csv, zh.csv
LootTables/*.json           // 小偷掉限定刻版（Phase 2）
```

**物品 ID 约定**（避免和原版 ID 撞车，统一前缀 `counterfeit_`）：

| 类别 | ID 形式 | 数量 |
|---|---|---|
| 机器 | `counterfeit_paper_maker` / `_ink_mixer` / `_printer` / `_packer` | 4 |
| 纸 | `counterfeit_paper_rough` / `_security` / `_polymer` | 3 |
| 刻版 | `counterfeit_plate_50` … `_plate_1000` / `_plate_limited` | 5 |
| 油墨 | `counterfeit_ink_{品质}` | 4 |
| 单张假钞 | `counterfeit_note_{面额}_{品质}` | 5×4=20 |
| 散叠 / 一捆 / 一盒 / 一提箱 | `counterfeit_stack_...`、`counterfeit_bundle_...`、`counterfeit_box_...`、`counterfeit_case_...` | 各 20 |

- 面额集合：`50 / 100 / 500 / 1000 / limited`（limited 面额 **1500**；**10 面额已移除**，见 10.6 末尾）。
- 品质后缀：`poor` / `normal` / `high` / `top`。同面额不同品质必须是**不同物品 ID**（价值不同，不能叠在一起）。
- 张数关系：散叠 = 5 张、一捆 = 10 张（= 2 散叠）、一盒 = 5 捆、一提箱 = 4 盒。
- Phase 1 只注册单张假钞；Phase 2 注册散叠/捆/盒/提箱（80 个），**同一步内**接上自动打包与打包机。

---

## 七、分阶段开发计划

### Phase 1 —— 核心印钞链（最小可玩）

> 每一步都能单独编译、进游戏验收，不允许“全写完再一起调”。

**第 0 步：改名 + 骨架**（已完成 2026-12-06）
- [x] `manifest.xml`：ID 改 `counterfeit_press`，名称改“地下印钞”；`csproj` 的 `ModInstallDir` 同步
- [x] 删除旧的 `Mods\MyFirstMod\` 安装目录（否则游戏会同时加载旧 ID 与新 ID 两份模组）
- [x] `ModEntry.cs` 只保留事件订阅/注销；新增 `Content/ModItemIds.cs` 集中所有常量与配方表
- [x] 新增 `Content/ModBalance.cs`，在 `Init` 里 `Define` 全部配置项（第十二节）；另补 `Localization/en.csv`、`zh.csv` 的配置面板文案
- [x] 验收：`dotnet build -c Release` 0 警告 0 错误，产物已装到 `Mods\counterfeit_press\`

**第 1 步：一次性注册 Phase 1 全部物品**（已完成 2026-12-06，待进游戏验收）
- [x] 4 台机器 + 3 种纸 + 5 个刻版 + 4 种油墨 + 20 种单张假钞（循环生成，见 `Content/ModItems.cs`）
- [x] 假钞统一挂 0 值 `retailMarkUp` 特性（第十三节），并在游戏里验证卖价不超过面额
- [x] 纸张用 `DurabilityHelper.InitItemWithDurability(item, 30)` 提供印位
- [x] **外壳与窗口分两步**：第 1 步只保证能生成、贴图与格数正确；窗口按“面板顺序一次定死”的原则，
      已在第 2/3/4 步各自一次性建好（原本打算中途插入面板会打乱存档槽位，实际没有发生）
- [x] **油墨罐改用原版水瓶外形**（`Items/water_container3` 的 `normal` 瓶），液体颜色/液面走原版透明容器的遮罩 + tint，
      不需要任何自制贴图；`ink_can_*.png` 这一批美术取消
- [x] **油墨拆成 4 种液体** `ink_poor / ink_normal / ink_high / ink_color`（劣 dark / 普 blue / 高 red / 变色 blue 亮色），
      一档一色，四档罐子在原版瓶子外观下即可区分；`InkHelper.ReadMl` 相加 4 条标签、`WriteMl` 清空后写本档标签
- [ ] ⏳ 待验收：F9 调试菜单逐个生成，F8 无 `Mod sprite ... not found`

**第 2 步：造纸机（原版风格，读水样板）** ✅ 代码完成
- [x] 电池 + 模块 + 每日进度；水槽只收 `LIQUID_CONTAINER_TAG`
- [x] 3 条配方：250 mL 水 + 材料 → 对应纸（30 印位）
- [x] 工作量：粗糙 15 / 水印 30 / 特种 45（`InitProgressTypeMachine(10)`，起步 `StartProgressTypeMachine(work)`）
- [ ] ⏳ 待验收：脏水出粗糙纸、98% 水出特种纸；水量/纯度不足时给出提示；粗糙纸 2 天出、特种纸 5 天出

**第 3 步：调墨机（原版风格 + 自定义液体写入）** ✅ 代码完成
- [x] 电池 + 模块 + 每日进度；水槽、金属锭槽、色素槽、输出槽
- [x] 4 条配方 → 300 mL 水 → 1 罐 600 mL 对应等级油墨（按 6.4 的规则写 `ink`）
- [x] 工作量：劣 15 / 普 30 / 高 40 / 变色 45
- [ ] ⏳ 待验收：纯度门槛逐档正确；油墨罐显示体积与等级；不能喝、不被当水卖

**第 4 步：印钞机（原版风格，核心玩法）** ✅ 代码完成
- [x] 电池 + 模块 + 每日进度；刻版槽、纸槽、墨槽、输出槽
- [x] 品质矩阵（木桶效应）+ 面额占印位 1/3 + 扣墨 10/30 mL
- [x] 工作量：劣 20 / 普 30 / 高 40 / 顶 50，性能模块提速（4.3 的 `InitProgressTypeMachine(10)` 模板）
- [x] 窗口实时提示“预计产出：高级假钞 ×30（3 天，受特种纸限制）”
- [x] **面板顺序一次定死**：实际为 `power / module / plate / paper / ink / output / status`
      （没有单独的 `input` 面板：刻版、纸、墨各自独立成列，顺序与计划一致，没有中途插入），
      `打包` 控制面板 Phase 2 追加到末尾
- [ ] ⏳ 待验收：纸用尽消失、墨扣到 0 不能印、20 种产出 ID 全部正确、插性能模块后天数下降、满批 30 张能一次放进输出区

**第 5 步：博士货架 + 本地化** ✅ 代码完成
- [x] `en.csv` / `zh.csv` 全部文案（物品名/描述/机器标签/油墨/提示）
- [x] 货架上架 4 台机器 + 4 个普通面额刻版（`OnPlaceInventorInventoryItemLate`→ 实际用 `Early` 先占位，
      `limited` 限定刻版按设计不上架，改由小偷掉落）
- [ ] ⏳ 待验收：中文环境无键名、无空字串

**第 6 步：一条龙验收 + 数值检查**（需要你实际操作）
- [ ] ⏳ 买机器 → 造三种纸 → 调四种墨 → 印 100 面额普通假钞 → 柜台卖出
- [ ] ⏳ 对照价格表核对回本曲线；通缉值/维克托暂不接入

**第 7 步：机器外形 / 便签 / 指南书 / 原料区扩容**（2026-12-06 补做）✅ 代码完成
- [x] 机器外形统一为矩形：印钞机 4×3，其余三台 3×3。贴图重新生成（把最上一格画满），
      并在 `MachineBuilder.CreateShell` 里用 `GridShapeBuilder(w,h).SetDataFill(1)` 显式覆盖形状，
      不再依赖“按贴图 alpha 采样”的结果
- [x] 每台机器窗口最右侧追加一块原版风格的便签面板（`icon_note` + 说明文字），
      介绍用法与模组改动；面板顺序仍是在末尾追加，不影响已有存档槽位
- [x] 新增 `Books/guide_counterfeiter.json`：7 页指南《地下印钞指南》，`item` 段自动生成可阅读的物品，
      并挂到博士货架（`ModItemIds.Guide`）
- [x] 原料区扩容：造纸机材料区 5×3→7×4、产出区 3×3→4×4；调墨机色素区 4×3→5×4、产出区 3×3→4×4
- [x] 打包机的 `onLoaded` 刷新改用统一的 `MachineStatusRefresh`（读档期间不做刷新）
- [ ] ⏳ 待验收：柜台里 4 台机器外形方正且不重叠、便签文字不被截断、指南书能买能读

### Phase 2 —— 打包、自动打包与来源

- [x] 注册散叠（5 张）、一捆、一盒、一提箱（80 个 ID）+ 价值/描述/标签（材料、奢侈品、违禁品）
- [x] 打包机：按钮即时制作；支持散钞与任意包装互转（如提箱转成捆），5 张 → 散叠、10 张 → 捆、50 张 → 盒、200 张 → 提箱
- [x] 印钞机拖拽升级（6.5）：Harmony 补丁拦截 `GameItem.MayTarget`/`CanTarget`/`Target`，电子元件普通 +1 / 稀有 +3，共 2 / 3 / 4 点
- [x] 印钞机状态栏「打包」控制面板：开关 + 捆 / 盒 / 提箱单选（不另开库存面板，兼容旧存档槽位）
- [x] 自动打包：Lv1 捆（按批次打捆）/ Lv2 盒（5 版纸直出）/ Lv3 提箱（20 版纸直出）
- [x] 小偷 NPC 掉落限定刻版（`StoreClientList.CreateThief` / `CreatePettyThief` 3% 掉落，限定版刻版有耐久）

### Phase 3 —— NPC 与风险

- [x] 王尔德人脉卡片 + 解锁（`skill_counterfeiter.png` / `victor_buy_cash.png`）
- [x] 灰手套·山姆高（8813）：双面名片（大小图对齐原版）、拨通后进电话簿、预约次日首位上门、只收假钞（平板显示违禁品）
- [x] 电话冷却与预约防重：冷却期拨打提示剩余天数并挂断
- [x] 通缉值交由原版违禁品机制处理（移除模组自造通缉拦截）

---

## 八、当前进度与待决策

### 已完成

- [x] 环境（.NET 8 / ilspycmd / 脚手架工程 / 编译安装链路）—— 已验证可编译
- [x] 美术第 1 批（4 台机器）—— 已定稿
- [x] 美术第 2 批（3 种纸 + 6 个刻版，改到 v4）—— 已定稿
- [x] 美术第 3 批（单张 / 一捆 / 一盒 / 一提箱，各 6 面额，改到 v3）—— 已定稿
- [x] 素材入库 `Textures\Items\`（45 张），生成脚本入库 `docs\art\gen\`
- [x] 修复脚手架安装路径 bug：`csproj` 原来用 `%(RecursiveDir)`，会把 `Textures\**` 装成 `Mods\MyFirstMod\Items\`（游戏扫不到）；已改为 `%(RelativeDir)`，现正确装到 `Mods\MyFirstMod\Textures\Items\`，已重新编译验证

- [x] 美术第 4 批：`victor_contact.png`（72×72）、`preview.png`（工坊封面）；额外产出 `skill_counterfeiter.png`、`victor_buy_cash.png`（Phase 3 人脉/职业图标）
- [x] **Phase 1 第 0 步**：改名 `counterfeit_press` + 安装目录切换 + `Content/ModItemIds.cs` + `Content/ModBalance.cs`（全部配置项）+ 配置面板本地化，已编译安装
- [x] **Phase 1 第 1 步**：`Content/ModItems.cs` 注册 4 机器 + 3 纸 + 5 刻版 + 4 油墨 + 20 单张假钞；纸张挂耐久度印位；假钞挂违禁等级与 0 值 `retailMarkUp` 固定价特性；物品名/描述进 `Localization/`
- [x] 修正 `manifest.xml` 的 `<GameVersions>`：本机游戏实际报告 **0.46D**，原写 `1.0.0` 会显示为不兼容
- [x] **配置面板增强**：`UI/ConfigNumberField.cs` 给滑条旁补数字输入框（手动 Harmony Prefix，失败降级为原版滑条）；`csproj` 新增 `UnityEngine.UI` / `Unity.TextMeshPro` / `UnityEngine.TextRenderingModule` 引用

### 代码完成（待进游戏验收）

- [x] Phase 1 第 2～6 步（三台机器共用引擎 `Machines/ProgressMachine.cs` + 造纸机 / 调墨机 / 印钞机 + 博士货架上架）
- [x] 油墨罐贴图：**不需要**——复用原版 `water_container3/normal` 瓶 + 液体遮罩 tint（见 6.4 第 5 条）
- [x] Phase 2 打包链数据：80 个打包物品 ID + 价值（盒 +5% / 提箱 +10%）+ 违禁标签 + 本地化
- [x] Phase 2 打包机：按钮即时制作、原位合成（原料与产物同一网格，永不溢出）

### 剩余未完成

- [ ] 最终实机验收（指南排版、限定版刻版耐久与小偷掉落、油墨耗量、打包机大转小多余变散钞）

### 待决策 → 已全部锁定（见第〇节）

原 5 条待决策已于 2026-12-06 全部确认。开发过程中如果遇到新的、会影响架构的歧义，再单独提出，不要默默改设计。

### 开发中需留意的已知风险

1. 自定义液体 `ink_*` 的注册规则（6.4）必须严格遵守，否则油墨会被当成水/可饮用物；
2. 机器面板顺序 = 存档顺序，三台机器一次定好槽位，发布后只能在末尾追加；
3. 原版风格机器需要电池，测试时记得用调试按钮给电池；
4. 打包机的“盒子/提箱”在 Phase 2 才注册，Phase 1 不要在数据表里提前引用这些 ID；
5. 自动打包只扫**输出区里的本模组物品**，绝不能扫整台机器，否则会吞掉玩家放进去的其他东西；
6. 升级等级存机器 tag，不存全局模组数据——同一玩家可能同时拥有多台印钞机，各升各的；
7. 拖拽升级依赖对 `MaterialDirectory.Electronic / RareElectronic` 的 Harmony 后置补丁，方法名是私有的：游戏更新后要第一时间回归验证，补丁失败时必须降级成“机器窗口内放材料升级”，不能让升级功能直接消失；
8. 电子元件的拖拽回调必须**追加**（`Delegate.Combine`），覆盖会破坏原版冰箱/RAS 的升级；
9. 配置面板的数字输入框依赖 `ModConfigWindow.BuildEntry` 这个私有方法名，游戏更新后可能失效：
   已做成手动挂载 + try/catch，失效时只丢输入框，并会打一行“配置数值输入框未启用”的警告。

---

## 八·五、外部经验库已落地条目（工坊《深空当铺模组开发经验库》）

> 来源：创意工坊 `4348910 / 3834708453`（`ModdingKnowledge.dll` 空壳模组 + `docs/01~11`），
> 作者把多个已发布模组的实战故障整理成「现象 → 原因 → 做法」清单。以下只记**本项目已经采纳**的条目。
> 引用约定沿用原作者编号（`坑 #N`），方便日后对照原文。

| 条目 | 结论 | 本项目落地方式 |
|---|---|---|
| 坑 #2 读档期间不要做重活 | `onLoaded` 发生在 `SaveManager.DecodeNodes` 里，此时创建/销毁物品会干扰物品树回填 | 机器状态刷新从 `machine.onLoaded` 改成 `ProgressMachine` 静态名单 + `ModHook.OnGameLoadedLate` 统一刷新；`ModEntry.OnDisable` 里注销 |
| 坑 #3 `LoadUpgrade` 需要升级 tag | 带 `STANDARD_MACHINE_TAG` 的机器读档会读 `MODULE_UPGRADE_STAGE_INT` | `MachineBuilder.InitProcessing` 显式写 0 |
| 坑 #24 模块区固定第二列 | `GetModuleInv/GetModules/LockModuleInv` 硬编码 `GetBodyStorage(machine, 1)` | 三台机器的面板顺序都是 电力 0 / 模块 1，未踩 |
| 坑 #25 成品区不能全放行 | 用完的物品会经 `EmporiumTryAdd` 从鼠标所在库存找位置，全放行会被吸进出货口 | `MachineBuilder.AllowOnlyProduct(grid, tag)`：纸机只收纸、墨机只收油墨罐、印钞机只收假钞 |
| 坑 #36 交互拖拽不要走溢出链 | 只有「产出」才走 `EmporiumTryAdd`，放不下就留在原处 | 产出统一走 `GridCapacity.SpawnUnchecked`（`TryAcceptAll` 只往自己网格放） |
| 坑 #51 批量放置 | 逐件 `Validate` 是 O(n²)，分帧+每帧 Validate 反而更慢 | 单批 ≤30 件，同步一次放完、只在结束时由原版各一次 `Validate`；不引入 Harmony 抑制（避免与工坊「Pa的优化」冲突） |
| 坑 #52 大件上架 | `TryAddDirectSellingItemToTable` 找不到位置会**直接销毁** | `InventorShelf.TryPlaceOnShelf` 先 `TryFindOneValidInventorySlot` 预检，放不下 `EmporiumTryAdd` 退回仓库，绝不丢件 |
| 坑 #16 模组目录不许留杂物 | 未列进 manifest 的可执行文件会被判 `payload-file`，整个模组不加载 | 安装目录已核查：只有 manifest / dll / preview / Textures / Localization |
| 坑 #7 装 DLL 前必须退出游戏 | Mono 内存映射会让 `Copy-Item` 失败 | 编译前确认游戏已关；失败时错误是 `user-mapped section open` |
| 坑 #43 消耗材料别直接 `Destroy()` | `EndDrag` 收尾还会对 `currentItem` 调 `Validate()` | Phase 2 拖拽升级实现时必须遵守：成功时 `mat.parentInventory.Expel(mat)`，不要 `Destroy` |
| 坑 #42 `MayTarget` 是 AND 聚合 | 目标侧注册「只收 X」会连带否掉原版工具 | Phase 2 升级交互一律注册在**电子元件那一侧**，机器不注册 target 委托 |
| 官方红线（docs/10） | 「信任层」动作（批准/启用/排序/开发者模式/取消订阅/写信任记录）模组一律不许代劳，静态扫描直接拒绝加载 | 本项目不涉及；以后不做「一键启用 / 一键信任」类功能 |

---

## 九、新会话续接指引

**开场可以直接发这段给新会话：**

> 读 `D:\gitProject\MyFirstMod\MOD_PLAN.md`，决策已全部锁定，直接从 Phase 1 第 1 步开始实现；每完成一步先编译并进游戏验收。

**动手前必读**

1. 本文档；
2. `D:\gitProject\probably-stolen-modding\ModdingGuide.zh-CN.md`（尤其“物品精灵图”“钩子点”“机器窗口”“人脉升级”“掉落表”几节）；
3. 已有代码：`ModEntry.cs`（生命周期骨架）、`Content/ModItemIds.cs`（ID / 面额 / 配方表）、`Content/ModBalance.cs`（全部配置项），以及 `Localization/en.csv`、`zh.csv`（目前只有配置面板文案）。

**容易踩的坑**

- 贴图必须**直接**放 `Textures/Items/`，子文件夹不会被扫描；
- `SetSpriteAndShapeFromMod` 的第一个参数是 `manifest.xml` 的 `<ID>`，写错会显示“unknown”；
- 在 `Init` / `OnEnable` 里 `SpawnItem` 会空引用（商店还没建好），要等 `OnGameLoadedInit`；
- 机器窗口的面板顺序就是存档顺序，发布后新面板只能加在末尾；
- 改完代码要 `dotnet build -c Release`，游戏读取的是安装目录里的 DLL（第 0 步改名为 `Mods\counterfeit_press\`），不是 `bin\`。

---

## 十、数值总表（v5 · 2026-12-06）

> 代码里统一落在 `Content/ModBalance.cs`（读取配置的入口），默认值集中在这一节。
> **所有数值都可在游戏内调整**：主菜单 → 模组 → 本模组的齿轮按钮（原生 `ModConfig`），见第十二节。

### 10.1 机器基础参数

| 机器 | ID | 售价 | 耗电 kJ/天 | 基础速度 | 一次任务 | 工作量 | 100kJ 电池续航 |
|---|---|---|---|---|---|---|---|
| 造纸机 | `counterfeit_paper_maker` | 450 | 4 | 10 | 1 版纸（30 印位） | 15 / 30 / 45 | 25 天 |
| 调墨机 | `counterfeit_ink_mixer` | 450 | 6 | 10 | 1 罐（600 mL = 60 印位） | 15 / 30 / 40 / 45 | 16 天 |
| 印钞机 | `counterfeit_printer` | 850 | 8（升级 +2/+4/+6） | 10 | 1 批（30 印位） | 20 / 30 / 40 / 50 | 12 天（满级 5 天） |
| 打包机 | `counterfeit_packer` | 600 | 0 | — | 1 次 | 即时 | 不接电 |

- **照抄基因编辑机**：`BASE_PROCESSING_SPEED = 10`、`MACHINE_PERFORMANCE_RATIO_INT = 2`；
- 每天推进 `速度` 点工作量，进度满才产出一批，所以**天数 = 工作量 ÷ 速度（向上取整）**；
- 性能模块提高速度，质量模块降低工作量（最多 40%），两者都不改成品品质；
- 三台机器节奏对齐：顶级 5 天/批，需 1 版特种纸（5 天）+ 半罐变色墨（2.5 天），纸机刚好卡住节拍、墨机有余量；
- 打包机是按钮即时制作，不接电池、模块与每日周期。

**输出格（本次补定义）**：造纸 / 调墨 各 `(3, 3)`，印钞 `(10, 6)`，打包 `(4, 4)`。10×6 正好摆下 30 张 2×1 散钞（5 张/行 × 6 行）。
**输入槽**：纸槽 / 墨槽 / 刻版槽都是单格 `GameSlotInventory`，各放 1 个。
**断电**：进度保留、状态停在 `STATE_WORKING`，换电池后继续跑，不会丢进度。
**运行中锁定**：开工后 `MachineHelper.LockModuleInv`，跑完才解锁，防止中途抽走模块改工作量。

### 10.2 造纸配方（每版 250 mL 水 + 材料，成本加成 ×1.2）

水的价格按原版 `WaterFeatureHelper.GetWaterPrice`：**40 元 / 1000 mL**，所以 250 mL = 10 元。

| 纸张 | ID | 水纯度 | 材料 | 材料+水 | ×1.2 | unitValue | 印位 |
|---|---|---|---|---|---|---|---|
| 再生粗糙纸 | `counterfeit_paper_rough` | 任意 | `kotton_fiber`×2 | 102 | 122.4 | **120** | 30 |
| 防伪水印纸 | `counterfeit_paper_security` | ≥ 70% | `kotton_fiber`×4 | 194 | 232.8 | **235** | 30 |
| 特种防伪纸 | `counterfeit_paper_polymer` | ≥ 98% | `kotton_fiber`×6 | 286 | 343.2 | **345** | 30 |

原版单价（已核实）：`kotton_fiber`（韧棉纤维）46 / `dream_cap`（梦帽菇）23 / `rare_ore`（稀有金属矿石）30。
韧棉纤维比原来的填料草（11）贵得多，所以三档纸的 unitValue 从 80/140/175 上调到 **120/235/345**，
否则“全用韧棉”会变成做一张亏一张。数量 2/4/6 全部是配置项（`recipe.paper_*_fiber`）。

**工作量与基础天数**

| 纸张 | 工作量 | 基础天数 | 提速效果（速度 = 10 + 10×性能%/2/100） |
|---|---|---|---|
| 再生粗糙纸 | 15 | 2 天 | +100%（速度 15）→ 1 天 |
| 防伪水印纸 | 30 | 3 天 | +100%（速度 15）→ 2 天；+200%（速度 20）→ 2 天 |
| 特种防伪纸 | 45 | 5 天 | +100%（速度 15）→ 3 天；+200%（速度 20）→ 3 天；+400%（速度 30）→ 2 天 |

### 10.3 调墨配方（300 mL 水 → 1 罐 600 mL 油墨，成本加成 ×1.2）

金属锭按原版 `IngotPurityHelper.ingotPurities` 的价值修正折算（锭基础 50）：
极低 37.5 / 低 42.5 / 一般 50 / 高 62.5 / 极高 75 / 完美 150。
300 mL 原版水按 `WaterFeatureHelper.GetWaterPrice`（40 元 / 1000 mL）= **12 元**。

| 油墨 | ID | 水纯度 | 金属锭 | 梦帽菇 | 材料+水 | ×1.2 | unitValue |
|---|---|---|---|---|---|---|---|
| 劣质油墨 | `counterfeit_ink_poor` | 任意 | 极低/低（37.5） | ×1（23） | 72.5 | 87 | **85** |
| 普通油墨 | `counterfeit_ink_normal` | ≥ 70% | 一般（50） | ×2（46） | 108 | 129.6 | **130** |
| 高级油墨 | `counterfeit_ink_high` | ≥ 90% | 高（62.5） | ×3（69） | 143.5 | 172.2 | **170** |
| 变色油墨 | `counterfeit_ink_color` | ≥ 98% | 极高（75）+ `rare_ore` 30 | ×4（92） | 209 | 250.8 | **250** |

> 用完美的锭调变色墨（成本 +75）毛利会薄一些，但仍有赚——这是“追求完美纯度”的代价，不是 bug。
> **一罐墨 = 2 批用量**，所以摊到每批的油墨成本 = 上表价 ÷ 2：劣 42.5 / 普 65 / 高 85 / 变色 125。
> 梦帽菇数量 1/2/3/4 是配置项（`recipe.ink_*_colorant`），稀有金属矿石数量是 `recipe.ink_color_ore`。

### 10.4 印钞耗材与品质矩阵

**一版纸 = 30 印位，一罐墨 = 60 印位（600 mL / 10 mL）**，即 **2 版纸 = 1 罐墨**，一个批次 = 1 版纸 + 半罐墨。

| 面额档 | 每张占印位 | 每张耗墨 | 一版纸能印 | 一罐墨能印 | 一批次产出 |
|---|---|---|---|---|---|
| 50 / 100 | 1（−1 耐久） | 10 mL | 30 张 | 60 张 | **30 张** |
| 500 / 1000 / 1500 | 3（−3 耐久） | 30 mL | 10 张 | 20 张 | **10 张** |

品质 = 纸与墨**取较差一方**（木桶效应），模组不改品质：

| 纸 ＼ 墨 | 劣质 | 普通 | 高级 | 变色 |
|---|---|---|---|---|
| 再生粗糙纸 | 劣质 | 普通 | 普通（纸封顶） | 普通（纸封顶） |
| 防伪水印纸 | 劣质 | 普通 | 高级 | 高级（仍有违禁品） |
| 特种防伪纸 | 劣质 | 普通 | 高级 | **顶级（去掉违禁品）** |

违禁品等级（`ContrabandHelper.InitContrabandItem`）：劣质 = **LOW(1)**、普通 = **MID(2)**、高级 = **HIGH(3)**、顶级 = **不加违禁标签**。

**印钞工作量与天数**

| 品质 | 工作量 | 基础天数 | +100% 性能 | +200% 性能 | +400% 性能 |
|---|---|---|---|---|---|
| 劣质 | 20 | 2 天 | 2 天 | 1 天 | 1 天 |
| 普通 | 30 | 3 天 | 2 天 | 2 天 | 1 天 |
| 高级 | 40 | 4 天 | 3 天 | 2 天 | 2 天 |
| 顶级 | 50 | 5 天 | 4 天 | 3 天 | 2 天 |

### 10.5 打包链与溢价

| 形态 | 内容 | 张数 | 价值 |
|---|---|---|---|
| 单张 | — | 1 | 面额价值 |
| 散叠 `stack` | 5 张 | 5 | 5 张之和 |
| 一捆 `bundle` | 2 散叠 | 10 | 10 张之和 |
| 一盒 `box` | 5 捆 | 50 | 张数之和 × **1.05** |
| 一提箱 `case` | 4 盒 | 200 | 张数之和 × **1.10** |

### 10.6 假钞售价（v5 · 售价封顶在面额）

**硬约束**：`售价 ≤ 面额`。所以「品质越好赚越多」只能靠**折扣率递增**实现：

```
售价 = round5( 面额 × 品质折扣[品质] )
品质折扣：劣 25% / 普 50% / 高 75% / 顶 100%
```

| 面额 | 劣质 25% | 普通 50% | 高级 75% | 顶级 100% |
|---|---|---|---|---|
| 50 | 15 | 25 | 40 | 50 |
| 100 | 25 | 50 | 75 | 100 |
| 500 | 125 | 250 | 375 | 500 |
| 1000 | 250 | 500 | 750 | 1000 |
| 1500 | 375 | 750 | 1125 | 1500 |

**批次成本**（1 版纸 + 半罐墨；油墨成本按 `unitValue ÷ 2` 摊，见 10.3）

| 品质 | 最低可行组合 | 纸 | 墨（摊 1/2） | 批次成本 | 小面额每张 | 大面额每张 |
|---|---|---|---|---|---|---|
| 劣质 | 粗糙纸 120 + 劣质墨 85 | 120 | 42.5 | **162.5** | 5.42 | 16.25 |
| 普通 | 粗糙纸 120 + 普通墨 130 | 120 | 65 | **185** | 6.17 | 18.50 |
| 高级 | 水印纸 235 + 高级墨 170 | 235 | 85 | **320** | 10.67 | 32.00 |
| 顶级 | 特种纸 345 + 变色墨 250 | 345 | 125 | **470** | 15.67 | 47.00 |

**批次利润与日均**（30 张小额 / 10 张大额；天数为 2/3/4/5）

| 路线 | 批次收入 | 批次成本 | **批次利润** | 天数 | 日毛利 |
|---|---|---|---|---|---|
| 50 · 劣质 | 450 | 162.5 | +288 | 2 | +144 |
| 50 · 普通 | 750 | 185 | +565 | 3 | +188 |
| 50 · 高级 | 1200 | 320 | +880 | 4 | **+220** |
| 50 · 顶级 | 1500 | 470 | +1030 | 5 | +206 |
| 100 · 劣质 | 750 | 162.5 | +588 | 2 | +294 |
| 100 · 普通 | 1500 | 185 | +1315 | 3 | +438 |
| 100 · 高级 | 2250 | 320 | +1930 | 4 | +482 |
| 100 · 顶级 | 3000 | 470 | +2530 | 5 | **+506** |
| 500 · 劣质 | 1250 | 162.5 | +1088 | 2 | +544 |
| 500 · 普通 | 2500 | 185 | +2315 | 3 | +772 |
| 500 · 高级 | 3750 | 320 | +3430 | 4 | +857 |
| 500 · 顶级 | 5000 | 470 | +4530 | 5 | **+906** |
| 1000 · 劣质 | 2500 | 162.5 | +2338 | 2 | +1169 |
| 1000 · 普通 | 5000 | 185 | +4815 | 3 | +1605 |
| 1000 · 高级 | 7500 | 320 | +7180 | 4 | +1795 |
| 1000 · 顶级 | 10000 | 470 | +9530 | 5 | **+1906** |
| 1500 · 顶级 | 15000 | 470 | +14530 | 5 | **+2906** |

> **曲线读法**：
> 1. **品质 ↑ = 每批产值 ×3.3**（50 面额 450 → 1500；1000 面额 2500 → 10000）；
> 2. **品质 ↑ 同时工作量 ×2.5**，所以同一面额下**日均缓慢上升**（100 面额 294 → 506），高品质不再"白赚"；
> 3. **面额仍是日收入主轴**：1500 顶级 2906 / 天，是 50 劣质 144 / 天的约 20 倍；
> 4. 想让高品质再快，就堆**性能模块**：+400% 性能时顶级从 5 天压到 2 天，**日收入 ×2.5**。
>
> 换句话说：**品质决定“一船货值多少钱”，性能决定“一年能跑几船”**。两条线都必须投，缺一条都上不去。

**每张的毛利率**（售价 ÷ 成本）

| 面额 | 劣质 | 普通 | 高级 | 顶级 |
|---|---|---|---|---|
| 50 | +177% | +305% | +275% | +219% |
| 100 | +362% | +711% | +603% | +538% |
| 500 | +669% | +1251% | +1072% | +964% |
| 1000 | +1438% | +2603% | +2244% | +2028% |
| 1500 | +2208% | +3954% | +3416% | +3092% |

> 大面额的毛利率看着夸张，是因为“一张纸”的物理成本被 15~30 张高面额分摊掉了——
> 这也正是印钞这门生意的本质：**贵的是刻版和机器，不是纸墨**。
> 真正限制产能的是**纸机速度、电量、违禁品风险和出货渠道**，不是材料费。

**顶级的额外收益（不在 unitValue 里，但真实存在）**
1. 无【违禁品】标签 → 不会触发安检、不会被扣押、可以合法出售；
2. 维克托批发按 85% 收，但顶级可以直接按议价卖给散客，实际到手高于 85%；
3. 装盒 +5% / 装柜 +10% 的溢价同样按价值算，顶级一柜 = 200 张 × 1000 = 20 万的账面，溢价 +10% 就是 +2 万。

> **10 面额仍然移除**：10 面额按 25% 折扣只有 2.5 元/张（取整到 5 就成了 50% 折扣），
> 30 张满批也才 75 元，低于一批最低成本 162.5。要让 10 面额不亏，折扣必须 ≥ 40%，
> 会直接打乱「劣 25% → 顶 100%」这条品质梯度，所以最小面额定在 **50**（`cash_note_10_*`、`plate_10.png` 贴图保留但不启用）。

> **与上一版（v5）的差异**：大面额从每张 2 印位改成 **3 印位**（一批 15 张 → 10 张），
> 工作量从 1/2/3/4 天改成 **2/3/4/5 天**。两项叠加后，终局日毛利从 5560 降到 **2906**（−48%），
> 但「顶级 = 正好面额」「20 组全部正毛利」这两个设计不变。
>
> **v7（2026-12-06）配方统一**：纸张只用韧棉纤维 2/4/6、油墨只用梦帽菇 1/2/3/4（变色墨另加稀有金属矿石 ×1）。
> 材料变贵后纸张定价 120/235/345、油墨 85/130/170/250，批次成本 162.5 / 185 / 320 / 470；
> 终局日毛利 **2906**（比 v6 的 2948 再低 1.4%），20 组仍全部正毛利。

### 10.7 印钞机升级（电子元件）

| 等级 | 名称 | 效果 | 需要点数 | 额外耗电 | 累计耗电 |
|---|---|---|---|---|---|
| Lv0 | 出厂 | 只出单张 | — | — | 8 |
| Lv1 | 自动装订 | 5 张→散叠，2 散叠→捆 | 4 | +2 | 10 |
| Lv2 | 自动装箱 | 5 捆→盒 | 10 | +4 | 14 |
| Lv3 | 自动装柜 | 4 盒→提箱 | 20 | +6 | 20 |

- `common_electronic` = 1 点，`rare_electronic` = 3 点；点数每级重新累计；
- 满 34 点 ≈ 34 个普通电子元件（或 11 个稀有），折算现金约 1100～3800。

### 10.8 设备与刻版价格（博士处）

| 项目 | 价格 |
|---|---|
| 造纸机 / 调墨机 | 450 / 450 |
| 印钞机 / 打包机 | 850 / 600 |
| 刻版 50 / 100 | 400 / 900 |
| 刻版 500 / 1000 | 2200 / 4500 |
| 限定刻版（1500） | 博士不卖：小偷掉落，收购价 **1500**（区间 1200～1800 取中） |

**上架规则（已定）：常驻 + 每样只卖一台。**

- 在 `OnPlaceInventorInventoryItemLate` 里先判断 `GeneralHelper.IsItemOwned(item)`：**已拥有就不上架**，所以买不到第二台；
- 玩家把机器卖掉 / 丢掉后，`IsItemOwned` 变回 false，货架**自动重新出现**——不需要额外存任何“已购买”数据，也没有存档结构改动；
- 刻版同理（刻版是耐用品，不会消耗），所以一种面额只会有一块。

### 10.9 维克托与风险（⚠ 试玩后微调）

| 项目 | 建议值 |
|---|---|
| 人脉解锁费 | 1200 |
| 批发收购折扣 | 85%（区间 80%～90% 取中） |
| 通缉值范围 | 0～100 |
| 卖违禁钞 | +2 / 张 |
| 批量批发 | +5 / 次 |
| 警告阈值 | 50（收购价再 −10%） |
| 停接阈值 | 80（停接 3 天，安检事件概率上升） |
| 消灾项目 | 800 元降 30 点，冷却 3 天 |
| 小偷掉落限定刻版 | 3%（区间 2%～5% 取中） |

---

## 十一、数值定稿状态（v6 · 2026-12-06）

### 已锁定，可以直接开工

| 项目 | 结论 |
|---|---|
| 机器推进方式 | **照抄基因编辑机的“工作量”模型**：基础速度 10、`MACHINE_PERFORMANCE_RATIO_INT = 2`，进度满才产出一批 |
| 工作量 | 纸 15/30/45、墨 15/30/40/45、印钞 20/30/40/50，即基础 2/3/4/5 天（纸张 2/3/5 天） |
| 性能的作用 | 性能模块提速（+100%→15，+200%→20，+400%→30）；质量模块降工作量，最多 40% |
| 纸 / 墨定价 | **材料 + 水，成本加成 ×1.2，取 5 的整数**（10.2 / 10.3） |
| 假钞定价 | **面额 × 品质折扣（25/50/75/100%）**，售价永不超过面额（10.6） |
| 产能 | **一版纸 30 印位**；小面额 1 印位/张 → 30 张，大面额 3 印位/张 → 10 张 |
| 墨耗 | **10 mL/印位**；一罐 600 mL = 60 印位 = 2 版纸 = 2 批（纸墨比 2:1） |
| 批次盈利 | 5 面额 × 4 品质 = 20 组全部正毛利，最低单批 +288（50 劣质），最高 +14530（1500 顶级） |
| 日收入 | 144 / 天（50 劣质）→ **2906 / 天（1500 顶级）**，性能模块可再 ×2.5 |
| 面额集合 | **50 / 100 / 500 / 1000 / 1500**（10 面额移除，贴图保留不启用） |
| 输出格 | 纸/墨 `(3,3)`、印钞 **`(10,6)` 摆得下 30 张小额 / 10 张大额**、打包 `(4,4)` |
| 耗电 | 造 4 / 调 6 / 印 8（升级 +2/+4/+6，满级 20） |
| 博士货架 | 常驻 + 每样只卖一台，卖掉后重新出现 |
| 数值可配置 | **全部进 `ModConfig`，游戏内可调**，见第十二节 |

### 只剩“试玩后再调”的软数值

1. 10.9 的通缉值涨幅、批发折扣、消灾价格；
2. 限定刻版的 3% 掉落率与 1500 收购价；
3. 品质折扣的 25/50/75/100% 四档（纯数值，改配置即可）；
4. 若觉得日收入太高，把 `price.discount_*` 整体下调或把 `work.*_top` 调高即可，不用改代码。

> 这些都已经是配置项，试玩时直接在游戏里拖滑块，不用改代码。

---

## 十二、数值配置（游戏内可调）

用**原生 `ModConfig`**，不写任何 UI：定义一次，游戏自己在「主菜单 → 模组 → 本模组的齿轮按钮」里画出配置面板，并保存到
`<persistentDataPath>/ModConfigs/counterfeit_press.json`（跨存档、跨创意工坊更新保留）。

```csharp
// Content/ModBalance.cs —— 全模组唯一的数值入口
static class ModBalance
{
    static ConfigEntry<int> speedBase, performanceRatio;
    static ConfigEntry<int> workPaperRough, workPaperSecurity, workPaperPolymer;
    static ConfigEntry<int> workInkPoor, workInkNormal, workInkHigh, workInkColor;
    static ConfigEntry<int> workPrintPoor, workPrintNormal, workPrintHigh, workPrintTop;
    // ... 其余条目

    // 必须在 Init 里调用：Define 返回时已带出已保存的值
    public static void Define(ModConfig config)
    {
        speedBase = config.Define("work.speed_base", 10, "工作量",
            () => ModHelper.GetLocalized("cfg_work_speed_base"),
            min: 1, max: 100,
            tooltip: () => ModHelper.GetLocalized("cfg_work_speed_base_tip"));

        workPrintTop = config.Define("work.print_top", 40, "工作量",
            () => ModHelper.GetLocalized("cfg_work_print_top"),
            min: 5, max: 400,
            tooltip: () => ModHelper.GetLocalized("cfg_work_print_top_tip"));

        // 价格类：物品的 unitValue 在创建时写死，改完必须重启 + 重进存档
        discountTop = config.Define("price.discount_top", 100, "价格",
            () => ModHelper.GetLocalized("cfg_price_discount_top"),
            min: 10, max: 100, requiresRestart: true);
    }

    // 业务代码只读这里，不出现魔法数字
    public static int WorkPrintTop => workPrintTop.Value;
}
```

### 配置项清单

**工作量（核心）**

| 键 | 默认 | 范围 | 说明 |
|---|---|---|---|
| `work.speed_base` | 10 | 1~100 | 机器基础速度（每天推进多少工作量） |
| `work.performance_ratio` | 2 | 1~10 | 性能加成除数，越大越弱（原版基因机就是 2） |
| `work.quality_work_reduction` | true | — | 质量模块是否降低工作量 |
| `work.quality_reduction_cap` | 40 | 0~90 | 质量模块最多降多少 % 工作量 |
| `work.paper_rough` | 15 | 5~400 | 粗糙纸工作量 |
| `work.paper_security` | 30 | 5~400 | 水印纸工作量 |
| `work.paper_polymer` | 45 | 5~400 | 特种纸工作量 |
| `work.ink_poor` | 15 | 5~400 | 劣质墨工作量 |
| `work.ink_normal` | 30 | 5~400 | 普通墨工作量 |
| `work.ink_high` | 40 | 5~400 | 高级墨工作量 |
| `work.ink_color` | 45 | 5~400 | 变色墨工作量 |
| `work.print_poor` | 20 | 5~400 | 劣质钞工作量 |
| `work.print_normal` | 30 | 5~400 | 普通钞工作量 |
| `work.print_high` | 40 | 5~400 | 高级钞工作量 |
| `work.print_top` | 50 | 5~400 | 顶级钞工作量 |

**耗材**

| 键 | 默认 | 范围 | 说明 |
|---|---|---|---|
| `input.paper_water_ml` | 250 | 50~2000 | 每版纸耗水 |
| `input.ink_water_ml` | 300 | 50~2000 | 每罐墨耗水 |
| `input.ink_can_ml` | 600 | 100~2000 | 油墨罐容量（= 60 印位） |
| `input.ink_per_slot_ml` | 10 | 1~100 | 每个印位耗墨 |
| `input.sheet_uses` | 30 | 5~100 | 一版纸的印位总数 |
| `input.units_small` | 1 | 1~5 | 小面额每张占印位 |
| `input.units_large` | 3 | 1~5 | 大面额每张占印位 |

**价格**（`requiresRestart: true`，因为 `unitValue` 在物品创建时写死）

| 键 | 默认 | 范围 | 说明 |
|---|---|---|---|
| `price.discount_poor` | 25 | 10~100 | 劣质折扣 %（面额的比例） |
| `price.discount_normal` | 50 | 10~100 | 普通折扣 % |
| `price.discount_high` | 75 | 10~100 | 高级折扣 % |
| `price.discount_top` | 100 | 10~100 | 顶级折扣 %（上限锁 100，永不超面额） |
| `price.box_bonus` | 5 | 0~100 | 装盒溢价 % |
| `price.case_bonus` | 10 | 0~100 | 装柜溢价 % |

**机器与升级**

| 键 | 默认 | 范围 | 说明 |
|---|---|---|---|
| `machine.power_paper` | 4 | 0~50 | 造纸机耗电 |
| `machine.power_ink` | 6 | 0~50 | 调墨机耗电 |
| `machine.power_printer` | 8 | 0~50 | 印钞机基础耗电 |
| `upgrade.points_1` / `_2` / `_3` | 4 / 10 / 20 | 1~100 | 三级升级所需点数 |
| `upgrade.power_1` / `_2` / `_3` | 2 / 4 / 6 | 0~50 | 三级额外耗电 |
| `upgrade.points_common` | 1 | 1~10 | 普通电子元件点数 |
| `upgrade.points_rare` | 3 | 1~10 | 稀有电子元件点数 |

**风险（Phase 3）**

| 键 | 默认 | 范围 | 说明 |
|---|---|---|---|
| `risk.victor_unlock_cost` | 1200 | 0~20000 | 维克托人脉解锁费 |
| `risk.victor_buy_rate` | 85 | 50~100 | 批发收购折扣 % |
| `risk.wanted_per_note` | 2 | 0~20 | 每张违禁钞的通缉值 |
| `risk.wanted_warn` | 50 | 0~100 | 警告阈值 |
| `risk.wanted_stop` | 80 | 0~100 | 停接阈值 |
| `risk.limited_drop_rate` | 3 | 0~100 | 小偷带限定刻版的概率 % |

### 实现要点

1. **只在 `Init` 里 `Define`**：`Define` 返回时已应用已保存的值，第一次读取就是对的；
2. **不写 `OnChanged` 也能生效**：业务代码每次都读 `.Value`，玩家点「应用」后下一周期立刻用新值，只有标了 `requiresRestart` 的价格类需要重启；
3. **不要在业务代码里存快照**：不要 `int work = ModBalance.WorkPrintTop;` 缓存到字段里，否则改配置要重进游戏；
4. **范围一律给 `min` / `max`**：`ModConfig` 会自动渲染成滑块并做越界截断，不需要自己校验；
5. **中文标签用本地化键**：`() => ModHelper.GetLocalized("cfg_...")`，跟随语言切换；
6. **配置文件损坏不影响游戏**：缺失键取默认值，非法值回退默认并打警告（原生行为）。

### 12.1 滑条旁的数字输入框（`UI/ConfigNumberField.cs`）

原版配置面板的数值项只有一个滑条，看不出当前值。我们给**带范围的数值项**补一个数字输入框：

- 对 `ModConfigWindow.BuildEntry`（私有静态）挂 **Prefix**：数值项自己画一行（标签 + 滑条 + 输入框），
  其它项（开关 / 下拉 / 文本）原样交给原版；
- 滑条元素 ID 仍是 `entry.Key`，输入框是 `entry.Key + "__num"`，所以原版 `Apply` / `ResetWidgets`
  的读取逻辑不用改，输入框只是滑条的第二种输入方式；
- 双向同步用 `ConfigNumberSync`（挂在输入框上的 MonoBehaviour）：每帧轮询滑条值刷新文字
  （`SetValueWithoutNotify` 不触发 `onValueChanged`，光挂事件会漏掉拖动与「应用」「恢复默认」），
  玩家正在输入时（`isFocused`）不覆盖；回车/失焦提交时夹到 `[min,max]` 并写回滑条；
- **不用 `[HarmonyPatch]` 特性，改为 `OnEnable` 里手动 `harmony.Patch` + try/catch**：
  加载器在 `PatchAll` 抛异常时会把整个模组判为加载失败，手动挂载可保证
  “游戏更新改了方法名”只损失输入框，配置面板与其它功能照常工作（失败会打一行警告）；
- 行宽不变：滑条 224 → 156，挤出的宽度给 60 宽的输入框，窗口不会横向溢出；
- 注意 `ModConfigWindow` 是所有模组共用的配置窗口，所以这条补丁对**其它模组**的配置面板同样生效
  （纯 UI 增强，不改读写逻辑）；若别的模组也补丁了同一个方法，以最后挂载的为准；
- 因此 `csproj` 新增三个游戏自带程序集的引用（`UnityEngine.UI`、`Unity.TextMeshPro`、
  `UnityEngine.TextRenderingModule`），均为 `Private=false`，不打包。

---

## 十三、售价封顶保护（必须实现，否则会被议价顶破面额）

`GameItem.GetCurrentValue` 在**柜台卖给客户**时会叠加 `PlayerStore.Instance.retailMarkup`（零售加成），
条件见 `IsApplyMarkUp()`：物品在后台库存 + 客户接受加成。也就是说：**`unitValue = 面额` 的顶级假钞，实际卖出可能是 面额 × 1.2**，直接违反「售价 ≤ 面额」。

原版有一个现成的开关：

```csharp
// GetCurrentValue 里：
if (((IsApplyMarkUp() && useRetailMarkup) || forceMarkup) && FindItemFeatureByID("retailMarkUp") == null)
    marketMult += PlayerStore.Instance.retailMarkup;
```

只要物品**自带一个 `retailMarkUp` 特性**，上面这行就不会加通用加成。原版 `ItemFeatureList.RetailMarkUp()`
会把这个特性自身的值设成 `PlayerStore.Instance.retailMarkup`，我们把它的 `preExposeValueModifier` 设成 **0**，
就等于「固定价，不参与零售加成」：

```csharp
// 给每一张假钞 / 散叠 / 捆 / 盒 / 箱 都挂上（创建物品时一次性加）
ItemFeature fixedPrice = new ItemFeature(ItemFeature.FeatureType.TemporarySelling);
fixedPrice.identifier = "retailMarkUp";          // 名字必须完全一致，才走原版的跳过分支
fixedPrice.category   = "retailMarkUp";
fixedPrice.valueStage = ItemFeature.ValueStage.Market;
fixedPrice.SetValueModifier(0);                  // 已曝光后：0%
fixedPrice.SetPreExposedValueMod(0);             // 未曝光时：0%（GetCurrentValueMod 两条分支都覆盖）
fixedPrice.isPublicHidden = true;                // 不在 tooltip 里显示成"零售加成"
fixedPrice.SetPublicDisplay("");
item.AddItemFeature(fixedPrice);                 // GameItem.AddItemFeature(ItemFeature) 已存在
```

> 依据：`ItemFeature.GetCurrentValueMod()` 在未曝光时读 `preExposeValueModifier`、曝光后读 `valueModifier`，
> 两个都设 0 才能保证任何阶段都是 +0%；`GameItem.GetCurrentValue` 又因为能 `FindItemFeatureByID("retailMarkUp")`
> 而跳过通用加成，合起来就是「固定价」。

> ⚠ 这是从 `GameItem.cs:1793` 反推出来的做法，**Phase 1 第 1 步就要先在游戏里验证一次**：
> 拿一张 1000 面额顶级假钞卖给"接受加成"的客户，看报价是不是正好 1000。
> 如果原版把 0 值特性过滤掉了，退路是：把 `unitValue` 按 `100 / (100 + 最大加成)` 折算，
> 宁可少赚也要保证「不超过面额」这条硬规则。
>
> 另外把议价折扣（`finalFactor`）留在游戏原来那套逻辑里——它只会**往下降价**，不会超出面额，不用管。

---

## 十四、数值缺口清单（本次排查结果）

### 14.1 已补齐（原来没写，现在定了）

| 项目 | 结论 |
|---|---|
| 一版纸印位 | 30（`DurabilityHelper.InitItemWithDurability(item, 30)`），用完自动消失 |
| 一罐墨容量 | 600 mL（= 60 印位），用完罐子销毁，不产生空罐物品 |
| 每印位耗墨 | 10 mL（小面额 10 mL、大面额 30 mL） |
| 输出格 | 纸 `(3,3)` / 墨 `(3,3)` / 印钞 `(10,6)` / 打包 `(4,4)` |
| 输入槽 | 纸槽、墨槽、刻版槽各 1 格（`GameSlotInventory`） |
| 断电 | 进度保留，换电池继续；不会清零、不会半批产出 |
| 运行中改模块 | 开工即 `LockModuleInv`，跑完解锁 |
| 打包机节奏 | 不耗电、不耗时；一次按钮只处理一档，不连锁 |
| 刻版耐久 | 永不消耗（耐用品，同一面额全局一块） |
| 机器升级后的 `unitValue` | 每级 +300（Lv3 = 1750），与冰箱/RAS 一致 |
| 售价封顶 | 挂 0 值 `retailMarkUp` 特性，见第十三节 |
| 100kJ 电池续航 | 纸 25 天 / 墨 16 天 / 印 12 天（印钞满级 5 天） |

### 14.2 还没有定义、需要你拍板的（Phase 3 之前必须定）

| 项目 | 现状 | 建议 |
|---|---|---|
| 通缉值每日衰减 | 只写了"上涨" | **每天 −1**，否则只会一路到 100 停摆 |
| 维克托来访频率 | 只写"每隔几天" | **每 3~5 天一次**，电话叫来额外 +2 天冷却 |
| 违禁品标签对安检的实际影响 | 未量化 | Phase 3 试玩后再定，先只做标签 |
| 限定刻版是否可重复获得 | 只写"小偷 3% 带回来" | **可重复**，否则卖一次就绝版；但已拥有时不再掉落 |
| 打包后溢价卖给谁 | 未定 | 溢价只体现在 `unitValue`，走原版议价，不需要新渠道 |
| 假钞会不会被原版当普通"钱"花掉 | 未验证 | **Phase 1 必须验证**：假钞不能进原版钱包/付款逻辑 |
| 油墨会不会被原版当水喝/烧掉 | 已排除 | `Liquid` 用 4 个独立标识 `ink_poor/normal/high/color`，不复用 `water`，也没有 `metabolismRatePerDay` |
| 机器被拆/卖时的残留状态 | 未处理 | 只允许在 `STATE_READY` 时搬走，否则禁用取下 |
| 油墨罐贴图 | **已解决（无美术需求）** | 复用原版 `Items/water_container3` 的 `normal` 瓶型，液体颜色与液面靠原版遮罩 + tint 绘制；四个等级共用同一瓶型，等级靠物品名/描述区分 |

### 14.3 平衡自检（按当前数值）

**回本周期**（不含电池、材料波动）

| 阶段 | 一次性投入 | 日毛利 | 回本 |
|---|---|---|---|
| 入门：50 面额劣质 | 机器 1750 + 刻版 400 ≈ **2150** | 144 | ≈ **15 天** |
| 中期：100 面额普通 | +升级 4 点（≈130） | 438 | ≈ 2~3 天（此时刻版已回本） |
| 后期：1000 面额高级 | +刻版 2200 + 升级 34 点（≈1100~3800） | 1795 | ≈ 1~2 天 |
| 终局：1500 面额顶级 | +限定刻版（掉落，收购 1500） | 2906 | < 1 天（回收刻版成本） |

> 入门回本 15 天，是因为韧棉纤维（46）比原来的填料草（11）贵得多：前期本来就不该暴利。
> 想更快可以先卖 100 面额（294/天），或者直接上 500 面额（544/天）。

**三条曲线是否互相压制**

| 关系 | 检查 | 结论 |
|---|---|---|
| 品质 vs 面额 | 顶级 50 = 206/天，劣质 1000 = 1169/天 | **面额 > 品质**，符合"先做大面额再提质量"的直觉 ✅ |
| 品质内部 | 同面额 144→188→220→206 / 294→438→482→506 / 1169→1605→1795→1906 | 日均逐级上升（50 面额顶级略低于高级），**批次产值 ×3.3** ✅ |
| 纸 / 墨 / 印 | 顶级 5 天/批：需 1 版特种纸（5 天）+ 半罐变色墨（2.5 天） | **1 纸机 + 1 墨机刚好喂饱 1 印钞机**，纸是节拍器 ✅ |
| 性能投入 | +400% 性能 → 顶级 5 天压到 2 天 | 日收入 ×2.5，模块有明确回报 ✅ |
| 打包溢价 | 盒 +5%、箱 +10% | 只影响大额，不会让散卖失去意义 ✅ |

**现在的量级**：终局 1500 顶级 **2906 / 天**，一提箱（200 张 = 30 万账面）需要 20 批 = 100 天。
对比原版高价物品（工具 5000、部分材料 2500），这个数字落在"后期产业该有的量级"，不再是天文数字。

> 如果还想再压一档，最省事的是两个配置旋钮：
> 1. `price.discount_top` 从 100 调到 80（终局 −20%）；
> 2. `input.units_large` 从 3 调到 4（一批 10 张 → 7 张，再降 30%）。
>
> **不再需要动工作量**——2/3/4/5 天这个节奏很舒服，再拉长只会让玩家干等。
