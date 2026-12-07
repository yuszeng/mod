using System;
using System.Collections.Generic;
using MyFirstMod.Content;
using MyFirstMod.UI;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 造纸机：250 mL 原版水 + 韧棉纤维 → 一版纸（30 印位）。
    /// 窗口面板顺序（发布后只能在末尾追加）：电源 / 模块 / 水 / 材料 / 输出 / 状态 / 便签。
    /// </summary>
    internal static class PaperMaker
    {
        // 材料区 10×6 = 60 格：几堆韧棉纤维可以长期囤着，
        // 不用每做一批就重新塞料（和产出区保持同样大小，窗口也不会一边宽一边窄）
        private const int MaterialGridWidth = 10;
        private const int MaterialGridHeight = 6;

        // 输出区 10×6：一版纸 2×2（32×32 贴图），可以同时囤一批成品
        private const int OutputGridWidth = 10;
        private const int OutputGridHeight = 6;

        /// <summary>一版纸占的格数（32×32 贴图 ÷ 16 像素/格 = 2×2）。</summary>
        internal const int PaperCells = 4;

        public static GameItem Create(string modId, MachineInfo info)
        {
            GameSlotInventory batterySlot = new GameSlotInventory();
            GameGridInventory moduleGrid = new GameGridInventory(
                MachineHelper.DEFAULT_MODULE_BAY_CONFIG, MachineHelper.DEFAULT_MODULE_BAY_WIDTH);
            GameSlotInventory waterSlot = new GameSlotInventory();
            GameGridInventory materialGrid = new GameGridInventory(MaterialGridWidth, MaterialGridHeight);
            GameGridInventory outputGrid = new GameGridInventory(OutputGridWidth, OutputGridHeight);
            GameSlotInventory noteSlot = new GameSlotInventory();
            // 状态文本用固定宽度版本：长句自动折行，不会把窗口越撑越宽
            FixedWidthMachineryText statusText =
                new FixedWidthMachineryText(FixedWidthMachineryText.StandardWidth);

            // 产物档位单选：由玩家指定要造哪一档纸，机器不再“自动挑最高档”。
            // 放在状态面板里（而不是新开面板），这样面板数量与顺序不变，老存档照常读。
            MachineryRadioList targetList = new MachineryRadioList(new[]
            {
                MachineBuilder.Loc(modId, "paper_target_rough"),
                MachineBuilder.Loc(modId, "paper_target_security"),
                MachineBuilder.Loc(modId, "paper_target_polymer")
            });

            // 面板顺序 = 存档顺序：电力 0 / 模块 1 / 水 2 / 材料 3 / 输出 4 / 状态 5 / 便签 6
            PixelWindow window = MachineHelper.CreateMachineryWindow(true,
                MachineHelper.PowerPanel(batterySlot),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_module"), moduleGrid, "module"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_water"), waterSlot, "water"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_material"), materialGrid, "material"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_output"), outputGrid, "output"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_status"),
                    MachineryStack.Vertical(targetList, statusText), "status"),
                MachineBuilder.NotePanel(noteSlot));

            GameItem machine = MachineBuilder.CreateShell(modId, info, window);
            // 物品描述里补上“配方要哪些材料、各要几份”，数量取自 config
            MachineBuilder.AppendRecipeSummary(machine, RecipeText.Paper(modId));
            MachineBuilder.InitProcessing(machine, batterySlot, moduleGrid, ModBalance.PowerPaper);
            MachineBuilder.SetupWaterSlot(waterSlot);
            // 材料区只收中等大小的韧棉纤维（大号/小号不收），并排除容器与增压器
            ContainerHelper.AllowOnlyOwnedItemsExcludeContainers(materialGrid);
            Func<GameItem, GameInventory, bool> prevMatRule = materialGrid.mayInventoryAddItemFunc;
            materialGrid.mayInventoryAddItemFunc = (item, inv) =>
                item != null
                && item.identifier == VanillaItemIds.KottonFiber
                && IngredientUtil.IsMediumPlantProduct(item)
                && (prevMatRule == null || prevMatRule(item, inv));
            // 但增压器要排除：否则拖增压器到机器上会被材料区吞掉，走不到“对机器使用”
            MachineBuilder.RefuseTurboBoosters(materialGrid);
            // 输出区只放行本模组的纸：原版物品的“落地找位置”会从鼠标所在库存开始找，
            // 全放行时用完的模块/工具会被吸进出货口（原版机器一律不放行任何物品）
            MachineBuilder.AllowOnlyProduct(outputGrid, ModItemTags.Paper);
            MachineBuilder.SetupNoteSlot(machine, noteSlot, modId, "mech_note_paper_name",
                () => MachineBuilder.Loc(modId, "mech_note_paper") + "\n" + RecipeText.Paper(modId));

            PaperMakerEngine engine = new PaperMakerEngine(
                modId, machine, batterySlot, moduleGrid, statusText, waterSlot, materialGrid, outputGrid);
            // 选中档位存进机器 tag：读档后恢复上次选的纸，不用每次开窗重选
            MachineBuilder.BindTargetSelector(machine, targetList, PaperMakerEngine.TargetGradeTag,
                index => engine.SetTarget((PaperGrade)index));
            machine.onCycleEndSlotItemFunc = (item, parentInventory, slot) => engine.RunCycle();
            // 机器刚造出来/刚摆上柜台时先算一次状态，避免窗口打开是一片空白
            engine.RefreshStatus();
            return machine;
        }
    }

    /// <summary>造纸机的每日结算逻辑。</summary>
    internal sealed class PaperMakerEngine : ProgressMachine
    {
        private readonly GameSlotInventory waterSlot;
        private readonly GameGridInventory materialGrid;
        private readonly GameGridInventory outputGrid;

        /// <summary>本批选中的配方。只在“判定 → 开工”这一次调用之间使用，不跨天保存。</summary>
        private PaperRecipe plannedRecipe;

        /// <summary>本次判定读到的水质（0~10000）。状态栏会写出来，让玩家确认“水确实被识别了”。</summary>
        private int plannedWaterPurity;

        /// <summary>玩家选中的纸张档位（单选按钮写进机器 tag，读档后恢复）。</summary>
        private PaperGrade selectedGrade = PaperGrade.Rough;

        /// <summary>选中档位存在机器 tag 上：引擎实例读档后会重建，内存字段活不过存档。</summary>
        public const string TargetGradeTag = "COUNTERFEIT_PAPER_TARGET_GRADE_INT";

        public PaperMakerEngine(string modId, GameItem machine, GameSlotInventory batterySlot,
            GameGridInventory moduleGrid, FixedWidthMachineryText statusText, GameSlotInventory waterSlot,
            GameGridInventory materialGrid, GameGridInventory outputGrid)
            : base(modId, machine, batterySlot, moduleGrid, statusText)
        {
            this.waterSlot = waterSlot;
            this.materialGrid = materialGrid;
            this.outputGrid = outputGrid;
            // 放料/取料的瞬间就重算状态，不再等到下一夜结算
            BindStatusRefresh(batterySlot, moduleGrid, waterSlot, materialGrid, outputGrid);
        }

        /// <summary>切换要造的纸张档位，并立即刷新状态预览。</summary>
        public void SetTarget(PaperGrade grade)
        {
            selectedGrade = grade;
            RefreshStatus();
        }

        /// <summary>按档位取配方（配方表可能被配置影响，所以不缓存下标）。</summary>
        private static PaperRecipe RecipeOf(PaperGrade grade)
        {
            foreach (PaperRecipe recipe in ModItemIds.PaperRecipes)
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
            plannedWaterPurity = 0;
            missingInputs.Clear();
            outputBlocked = false;

            // 只判定玩家选中的那一档：机器不再“自动挑最高档”，
            // 所以状态栏也只需要说明“这一档还缺什么”，不用再提示更高档
            PaperRecipe recipe = RecipeOf(selectedGrade);
            if (recipe == null)
            {
                return false;
            }

            int waterNeed = ModBalance.PaperWaterMl;

            GameItem waterContainer = waterSlot.childItem;
            int waterMl = waterContainer == null ? 0 : WaterHelper.GetTotalVolume(waterContainer) / 1000;
            if (waterMl < waterNeed)
            {
                MarkMissingText(Loc("status_need_ml", Loc("mech_label_water"), waterNeed, waterMl));
            }

            int waterPurity = waterContainer == null ? 0 : WaterHelper.GetWaterPurity(waterContainer);
            plannedWaterPurity = waterPurity;

            // 水质不够就写明“要求多少、现在多少”：玩家才知道该换水，而不是继续加纤维
            if (waterContainer != null && waterPurity < recipe.MinWaterPurity)
            {
                MarkMissingText(Loc("status_need_purity", recipe.MinWaterPurity / 100, waterPurity / 100));
            }

            // 材料按这一档的要求逐条比对（例如“韧棉纤维 ×6（现有 2）”）
            if (recipe.Materials != null && recipe.Materials.Length > 0)
            {
                Dictionary<string, int> materials = IngredientUtil.CountAvailable(materialGrid.childItems);
                foreach (IngredientNeed need in recipe.Materials)
                {
                    int have = IngredientUtil.CountForNeed(materials, need);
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

            int guaranteedCount = 1 + PerformanceYieldPercent() / 100;
            if (!GridCapacity.CanFit(outputGrid, recipe.PaperId, guaranteedCount, PaperMaker.PaperCells))
            {
                // 输出区塞不下就不开工：宁可停一天，也不让产出溢出到柜台其它地方
                outputBlocked = true;
                return false;
            }
            plannedRecipe = recipe;
            work = ApplyQualityModuleReduction(ModBalance.WorkPaper(recipe.Grade));
            return true;
        }

        protected override void BeginBatch()
        {
            PaperRecipe recipe = plannedRecipe;
            if (recipe == null)
            {
                return;
            }
            // 水和材料在开工时一次性扣掉：它们已经"变成"这批纸，留着也没有意义
            WaterHelper.RemoveMl(waterSlot.childItem, ModBalance.PaperWaterMl);
            IngredientUtil.Consume(materialGrid.childItems, recipe.Materials);
            int yieldCount = RollYieldCount(1, PerformanceYieldPercent());
            StoreBatchSnapshot(recipe.PaperId, yieldCount, 0);
        }

        protected override bool FinishBatch()
        {
            string paperId = BatchItemId;
            if (string.IsNullOrEmpty(paperId))
            {
                return true;
            }
            int targetCount = Math.Max(1, BatchCount);
            // 逐版尽量放进输出区（增产多出来的那版若刚好没空位，至少保证基础产出先交货）
            int spawned = 0;
            for (int index = 0; index < targetCount; index++)
            {
                if (!GridCapacity.TrySpawn(outputGrid, paperId, 1, PaperMaker.PaperCells))
                {
                    break;
                }
                spawned++;
            }
            return spawned > 0;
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
            string paperName = GeneralHelper.GetDisplayNameFromID(plannedRecipe.PaperId);
            int yieldPct = PerformanceYieldPercent();
            int baseCount = 1 + yieldPct / 100;
            string line = Loc("status_preview_batch", paperName, baseCount, EstimateDays(work));
            if (yieldPct > 0)
            {
                line += "\n" + Loc("status_perf_yield", yieldPct);
            }
            // 第二行：当前水质（只是信息，不再提示“下一档”——档位由玩家的单选决定）
            return line + "\n" + Loc("status_water_purity", plannedWaterPurity / 100);
        }
    }
}
