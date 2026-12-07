using System;
using System.Collections.Generic;
using MyFirstMod.Content;
using MyFirstMod.UI;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 调墨机：300 mL 原版水 + 1 块金属锭 + 1 份色素 → 1000 mL 油墨灌进产出槽里的液体容器。
    /// 窗口面板顺序（发布后只能在末尾追加）：电源 / 模块 / 水 / 金属锭 / 色素 / 输出 / 状态 / 便签。
    /// </summary>
    internal static class InkMixer
    {
        // 色素区 10×6 = 60 格：变色墨要两种色素，矿石本身可能是 2×2，
        // 放大后可以一次囤很多批原料（和金属锭区同宽，窗口更整齐）
        private const int PigmentGridWidth = 10;
        private const int PigmentGridHeight = 6;

        // 金属锭区 10×6：和色素区同尺寸，不同纯度的锭可以分格囤着，
        // 机器会自动挑纯度最高的那一块开工（配方按纯度分档）
        private const int IngotGridWidth = 10;
        private const int IngotGridHeight = 6;

        public static GameItem Create(string modId, MachineInfo info)
        {
            GameSlotInventory batterySlot = new GameSlotInventory();
            GameGridInventory moduleGrid = new GameGridInventory(
                MachineHelper.DEFAULT_MODULE_BAY_CONFIG, MachineHelper.DEFAULT_MODULE_BAY_WIDTH);
            GameSlotInventory waterSlot = new GameSlotInventory();
            GameGridInventory ingotGrid = new GameGridInventory(IngotGridWidth, IngotGridHeight);
            GameGridInventory pigmentGrid = new GameGridInventory(PigmentGridWidth, PigmentGridHeight);
            // 产出不再是油墨罐网格，而是“玩家自己放一个液体容器进来接墨”
            GameSlotInventory outputSlot = new GameSlotInventory();
            GameSlotInventory noteSlot = new GameSlotInventory();
            // 状态文本用固定宽度版本：长句自动折行，不会把窗口越撑越宽
            FixedWidthMachineryText statusText =
                new FixedWidthMachineryText(FixedWidthMachineryText.StandardWidth);

            // 产物档位单选：由玩家指定要调哪一档墨，机器不再“自动挑最高档”。
            // 放进状态面板里，面板数量与顺序不变，老存档照常读。
            MachineryRadioList targetList = new MachineryRadioList(new[]
            {
                MachineBuilder.Loc(modId, "ink_target_poor"),
                MachineBuilder.Loc(modId, "ink_target_normal"),
                MachineBuilder.Loc(modId, "ink_target_high"),
                MachineBuilder.Loc(modId, "ink_target_color")
            });

            // 面板顺序 = 存档顺序：电力 0 / 模块 1 / 水 2 / 金属锭 3 / 色素 4 / 输出 5 / 状态 6 / 便签 7
            PixelWindow window = MachineHelper.CreateMachineryWindow(true,
                MachineHelper.PowerPanel(batterySlot),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_module"), moduleGrid, "module"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_water"), waterSlot, "water"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_ingot"), ingotGrid, "ingot"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_pigment"), pigmentGrid, "pigment"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_ink_output"), outputSlot, "output"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_status"),
                    MachineryStack.Vertical(targetList, statusText), "status"),
                MachineBuilder.NotePanel(noteSlot));

            GameItem machine = MachineBuilder.CreateShell(modId, info, window);
            // 物品描述里补上“配方要哪些材料、各要几份”，数量取自 config
            MachineBuilder.AppendRecipeSummary(machine, RecipeText.Ink(modId));
            MachineBuilder.InitProcessing(machine, batterySlot, moduleGrid, ModBalance.PowerInk);
            MachineBuilder.SetupWaterSlot(waterSlot);

            // 金属锭区只收纯度锭：配方按 INGOT_PURITY_TAG 的 PurityLevel 分档
            ingotGrid.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(item) && item.IsTag(IngotPurityHelper.INGOT_PURITY_TAG);
            ContainerHelper.AllowOnlyOwnedItemsExcludeContainers(pigmentGrid);
            // 梦帽菇只收中等大小（大号/小号/食用菇一概拒收）
            Func<GameItem, GameInventory, bool> prevPigmentRule = pigmentGrid.mayInventoryAddItemFunc;
            pigmentGrid.mayInventoryAddItemFunc = (item, inv) =>
                item != null
                && item.identifier == VanillaItemIds.DreamCap
                && IngredientUtil.IsMediumPlantProduct(item)
                && (prevPigmentRule == null || prevPigmentRule(item, inv));
            // 增压器不能被色素区收走，否则拖到机器上会直接进格子而不是“使用”
            MachineBuilder.RefuseTurboBoosters(pigmentGrid);
            // 产出槽：任何玩家拥有的液体容器都能接墨（水瓶、水桶、空油墨罐都行），
            // 空的或装过别的东西都无所谓，反正只往里加墨、不动其它液体标签
            outputSlot.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(item) && item.IsTag("LIQUID_CONTAINER_TAG");
            outputSlot.SetBackgroundFadeSprite("Items/water_container4", "xl");
            MachineBuilder.SetupNoteSlot(machine, noteSlot, modId, "mech_note_ink_name",
                () => MachineBuilder.Loc(modId, "mech_note_ink") + "\n" + RecipeText.Ink(modId));

            InkMixerEngine engine = new InkMixerEngine(
                modId, machine, batterySlot, moduleGrid, statusText,
                waterSlot, ingotGrid, pigmentGrid, outputSlot);
            // 选中档位存进机器 tag：读档后恢复上次选的墨，不用每次开窗重选
            MachineBuilder.BindTargetSelector(machine, targetList, InkMixerEngine.TargetGradeTag,
                index => engine.SetTarget((InkGrade)index));
            machine.onCycleEndSlotItemFunc = (item, parentInventory, slot) => engine.RunCycle();
            // 机器刚造出来/刚摆上柜台时先算一次状态，避免窗口打开是一片空白
            engine.RefreshStatus();
            return machine;
        }
    }

    /// <summary>调墨机的每日结算逻辑。</summary>
    internal sealed class InkMixerEngine : ProgressMachine
    {
        private readonly GameSlotInventory waterSlot;
        private readonly GameGridInventory ingotGrid;
        private readonly GameGridInventory pigmentGrid;
        private readonly GameSlotInventory outputSlot;

        /// <summary>本批选中的配方（只在判定与开工之间使用，不跨天保存）。</summary>
        private InkRecipe plannedRecipe;

        /// <summary>本批要消耗的那一块金属锭（判定时挑“刚好达标”的，开工时只吃它一个单位）。</summary>
        private GameItem plannedIngot;

        /// <summary>本次判定读到的水质（0~10000），状态栏显示，方便玩家判断要不要换更纯的水。</summary>
        private int plannedWaterPurity;

        /// <summary>玩家选中的油墨档位（单选按钮写进机器 tag，读档后恢复）。</summary>
        private InkGrade selectedGrade = InkGrade.Poor;

        /// <summary>选中档位存在机器 tag 上：引擎实例读档后会重建，内存字段活不过存档。</summary>
        public const string TargetGradeTag = "COUNTERFEIT_INK_TARGET_GRADE_INT";

        public InkMixerEngine(string modId, GameItem machine, GameSlotInventory batterySlot,
            GameGridInventory moduleGrid, FixedWidthMachineryText statusText, GameSlotInventory waterSlot,
            GameGridInventory ingotGrid, GameGridInventory pigmentGrid, GameSlotInventory outputSlot)
            : base(modId, machine, batterySlot, moduleGrid, statusText)
        {
            this.waterSlot = waterSlot;
            this.ingotGrid = ingotGrid;
            this.pigmentGrid = pigmentGrid;
            this.outputSlot = outputSlot;
            // 放料/取料/换接墨容器的瞬间就重算状态
            BindStatusRefresh(batterySlot, moduleGrid, waterSlot, ingotGrid, pigmentGrid, outputSlot);
        }

        /// <summary>切换要调的油墨档位，并立即刷新状态预览。</summary>
        public void SetTarget(InkGrade grade)
        {
            selectedGrade = grade;
            RefreshStatus();
        }

        /// <summary>按档位取配方（配方表可能被配置影响，所以不缓存下标）。</summary>
        private static InkRecipe RecipeOf(InkGrade grade)
        {
            foreach (InkRecipe recipe in ModItemIds.InkRecipes)
            {
                if (recipe.Grade == grade)
                {
                    return recipe;
                }
            }
            return null;
        }

        protected override bool TryPlanBatch(out int work)
        {
            work = 0;
            plannedRecipe = null;
            plannedIngot = null;
            plannedWaterPurity = 0;
            missingInputs.Clear();
            outputBlocked = false;

            // 只判定玩家选中的那一档墨：机器不再“自动挑最高档”，
            // 状态栏因此只需要列出这一档还缺什么
            InkRecipe recipe = RecipeOf(selectedGrade);
            if (recipe == null)
            {
                return false;
            }

            // 一批的水、锭、色素和接墨空位在开工前一次看齐；开工后整批锁住，中途不再投料
            int waterNeed = ModBalance.InkWaterMl;
            int inkNeed = InkYieldMl();

            GameItem waterContainer = waterSlot.childItem;
            int waterMl = waterContainer == null ? 0 : WaterHelper.GetTotalVolume(waterContainer) / 1000;
            if (waterMl < waterNeed)
            {
                MarkMissingText(Loc("status_need_ml", Loc("mech_label_water"), waterNeed, waterMl));
            }

            int waterPurity = waterContainer == null ? 0 : WaterHelper.GetWaterPurity(waterContainer);
            plannedWaterPurity = waterPurity;

            // 金属锭区可能囤着不同纯度的锭：挑“够这一档门槛里纯度最低的”那块，
            // 别让调劣质墨把完美锭吃掉（完美锭 150，劣质墨只值 85）
            GameItem ingot = FindBestIngot(recipe.MinIngotPurityLevel, out int ingotPurityLevel);
            int ingotCount = CountQualifiedIngots(recipe.MinIngotPurityLevel);
            if (ingotCount < 1)
            {
                if (ingot != null && ingotPurityLevel < recipe.MinIngotPurityLevel)
                {
                    // 纯度不够时写明“要多少、现在多少”：玩家才知道该换锭，而不是继续加色素
                    MarkMissingText(Loc("status_need_ingot",
                        RecipeText.PurityName(ModId, recipe.MinIngotPurityLevel),
                        RecipeText.PurityName(ModId, ingotPurityLevel)));
                }
                else
                {
                    MarkMissingText(Loc("status_need_count", Loc("mech_label_ingot"), 1, ingotCount));
                }
            }

            if (waterContainer != null && waterPurity < recipe.MinWaterPurity)
            {
                MarkMissingText(Loc("status_need_purity", recipe.MinWaterPurity / 100, waterPurity / 100));
            }

            // 不写死“必须大于 600”。这一批实际要灌多少，容器空位够不够，够才开工。
            GameItem outputContainer = outputSlot.childItem;
            int freeMl = outputContainer == null
                ? 0
                : WaterHelper.GetFreeCapacity(outputContainer) / 1000;
            if (outputContainer == null)
            {
                MarkMissingText(Loc("status_ink_need_container"));
            }
            else if (freeMl < inkNeed)
            {
                MarkMissingText(Loc("status_ink_container_small", inkNeed, freeMl));
            }

            // 色素按这一档的要求逐条比对（例如“梦帽菇 ×1（现有 0）”）
            if (recipe.Materials != null && recipe.Materials.Length > 0)
            {
                Dictionary<string, int> pigments = IngredientUtil.CountAvailable(pigmentGrid.childItems);
                foreach (IngredientNeed need in recipe.Materials)
                {
                    int have = IngredientUtil.CountForNeed(pigments, need);
                    int required = need.Count;
                    if (have < required)
                    {
                        MarkMissingText(Loc("status_need_count",
                            IngredientUtil.DescribeNeed(new IngredientNeed(1, need.ItemIds),
                                id => RecipeText.ItemName(ModId, id)),
                            required, have));
                    }
                }
            }

            if (missingInputs.Count > 0)
            {
                return false;
            }

            plannedRecipe = recipe;
            plannedIngot = ingot;
            work = ApplyQualityModuleReduction(ModBalance.WorkInk(recipe.Grade));
            return true;
        }

        protected override void BeginBatch()
        {
            // 先用局部变量接住计划结果：扣水/扣锭时槽位事件可能触发状态重算，避免字段被中途清空
            InkRecipe recipe = plannedRecipe;
            GameItem ingot = plannedIngot;
            if (recipe == null)
            {
                return;
            }

            // 先扣料、再锁剩下的容器。顺序不能反：
            // 锁上之后 Destroy 会被格子拒绝，扣到一半抛异常的话进度根本不会开始，
            // 玩家看到的就是“锭没了、机器回到空闲、还要再投一块”。
            WaterHelper.RemoveMl(waterSlot.childItem, ModBalance.InkWaterMl);
            IngredientUtil.ConsumeSingle(ingot);
            IngredientUtil.Consume(pigmentGrid.childItems, recipe.Materials);

            // 快照里存“哪一档墨”和本批实际产出毫升（含性能增产）：交付时直接按这个毫升数灌进容器
            StoreBatchSnapshot(recipe.InkId, 1, 0, InkYieldMl());

            LockInput(waterSlot.childItem);
            LockInput(outputSlot.childItem);
            foreach (GameItem item in ingotGrid.childItems)
            {
                LockInput(item);
            }
            foreach (GameItem pigment in pigmentGrid.childItems)
            {
                LockInput(pigment);
            }
        }

        protected override bool FinishBatch()
        {
            InkRecipe inkRecipe = ModItemIds.FindInkRecipe(BatchItemId);
            if (inkRecipe == null)
            {
                // 快照异常（理论上不会发生）：解锁后按“已交付”结束，避免机器永久锁死
                UnlockInputs();
                return true;
            }

            GameItem outputContainer = outputSlot.childItem;
            // 空位不够就整批留到下一夜，输入继续锁着，避免玩家以为要再投一份原料
            int batchMl = BatchInkMl > 0 ? BatchInkMl : ModBalance.InkCanCapacityMl;
            int freeMl = outputContainer == null ? 0 : WaterHelper.GetFreeCapacity(outputContainer) / 1000;
            if (freeMl < batchMl)
            {
                return false;
            }
            if (!InkHelper.TryAddInk(outputContainer, inkRecipe.Grade, batchMl))
            {
                return false;
            }
            UnlockInputs();
            return true;
        }

        protected override string BuildStatusLine()
        {
            if (IsWorking)
            {
                return WorkingOrReadyLine(string.Empty);
            }
            if (!PrepareStatusPlan(out int work) || plannedRecipe == null)
            {
                return WaitingLine();
            }
            if (BatterySlot.childItem == null)
            {
                return Loc("status_waiting_battery");
            }
            string inkName = GeneralHelper.GetDisplayNameFromID(plannedRecipe.InkId);
            int yieldPct = PerformanceYieldPercent();
            int yieldMl = InkYieldMl();
            string line = Loc("status_preview_ink", inkName, yieldMl, EstimateDays(work));
            if (yieldPct > 0)
            {
                line += "\n" + Loc("status_perf_yield", yieldPct);
            }
            // 把水质也写出来，方便玩家判断要不要换水
            return line + "\n" + Loc("status_water_purity", plannedWaterPurity / 100);
        }

        /// <summary>含性能模块增产后的单批油墨产出（不增加水/锭/梦帽菇消耗）。</summary>
        private int InkYieldMl()
        {
            int pct = PerformanceYieldPercent();
            return ModBalance.InkCanCapacityMl * (100 + pct) / 100;
        }

        /// <summary>解锁开工时锁住的所有输入物品（容器可能已被销毁，逐个判空）。</summary>
        private void UnlockInputs()
        {
            UnlockInput(waterSlot.childItem);
            UnlockInput(outputSlot.childItem);
            foreach (GameItem ingot in ingotGrid.childItems)
            {
                UnlockInput(ingot);
            }
            foreach (GameItem pigment in pigmentGrid.childItems)
            {
                UnlockInput(pigment);
            }
        }

        private static void LockInput(GameItem item)
        {
            if (item != null)
            {
                GeneralHelper.LockItem(item);
            }
        }

        private static void UnlockInput(GameItem item)
        {
            if (item != null)
            {
                GeneralHelper.UnlockItem(item);
            }
        }

        /// <summary>数一数纯度达标的锭有几个单位（可堆叠的按 unitCount 累加）。</summary>
        private int CountQualifiedIngots(int minPurityLevel)
        {
            int total = 0;
            foreach (GameItem ingot in ingotGrid.childItems)
            {
                if (GetIngotPurityLevel(ingot) < minPurityLevel)
                {
                    continue;
                }
                total += ingot.unitCount > 0 ? ingot.unitCount : 1;
            }
            return total;
        }

        /// <summary>
        /// 在金属锭区里挑“够用就好”的那一块：纯度达到门槛的锭里，取纯度最低的。
        /// 这样调劣质墨不会把完美锭（150）烧成只值 85 的墨。
        /// 没有一块达标时退回最高纯度那块，只为了状态栏能报出“现在多少”。
        /// 纯度相同时取先放进去的（遍历顺序即格子顺序），机器会稳定消耗同一堆，不会来回跳。
        /// </summary>
        private GameItem FindBestIngot(int minPurityLevel, out int purityLevel)
        {
            purityLevel = 0;
            GameItem chosen = null;
            GameItem highest = null;
            int highestLevel = 0;
            foreach (GameItem ingot in ingotGrid.childItems)
            {
                int level = GetIngotPurityLevel(ingot);
                if (level <= 0)
                {
                    continue;
                }

                // 达标候选里只要“更低”的：相等时保留先遍历到的那个，消耗顺序更稳定
                if (level >= minPurityLevel && (chosen == null || level < purityLevel))
                {
                    chosen = ingot;
                    purityLevel = level;
                }

                if (level > highestLevel)
                {
                    highest = ingot;
                    highestLevel = level;
                }
            }

            if (chosen != null)
            {
                return chosen;
            }

            purityLevel = highestLevel;
            return highest;
        }

        /// <summary>
        /// 取金属锭的纯度等级（5 极低 ~ 10 完美）。没有纯度标签的物品（不该进这个槽）按 0 处理。
        /// </summary>
        private static int GetIngotPurityLevel(GameItem ingot)
        {
            if (ingot == null || !ingot.IsTag(IngotPurityHelper.INGOT_PURITY_TAG))
            {
                return 0;
            }
            string purity = IngotPurityHelper.GetPurity(ingot);
            return IngotPurityHelper.ingotPurities.TryGetValue(purity, out IngotPurityHelper.IngotPurity info)
                ? info.PurityLevel
                : 0;
        }
    }
}
