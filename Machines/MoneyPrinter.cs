using System;
using MyFirstMod.Content;
using MyFirstMod.UI;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 印钞机：刻版（不消耗）+ 纸区里的一版纸 + 装墨的液体容器 → 一批散钞。
    /// 一批吃满一版纸：小面额 30 张（每张 1 印位 / 10 mL 墨），大面额 10 张（每张 3 印位 / 30 mL 墨）。
    /// 品质 = 纸与墨取较差一方（木桶效应），模组不改成品品质。
    ///
    /// 窗口面板顺序（发布后只能在末尾追加）：电源 / 模块 / 刻版 / 纸 / 墨 / 输出 / 状态 / 便签。
    /// 注意：MOD_PLAN 里原先记的“输入”面板在印钞机上没有对应槽位（刻版/纸/墨已经覆盖全部输入），
    /// 故这里不建空面板，避免玩家看到一个永远用不到的格子。
    /// </summary>
    internal static class MoneyPrinter
    {
        // 输出区 12×14 = 168 格（与纸张区同大，散钞/捆/盒/提箱都能多囤几批）
        private const int OutputGridWidth = 12;
        private const int OutputGridHeight = 14;

        // 纸张区 12×14 = 168 格（一版纸 2×2，最多囤 42 版，刚好够提箱 40 版整版直出）
        private const int PaperGridWidth = 14;
        private const int PaperGridHeight = 16;
        // 每版纸占 2×2 格，纸区物理上限 = (14/2) × (16/2) = 56 版
        internal const int MaxPaperSheets = (PaperGridWidth / 2) * (PaperGridHeight / 2);

        /// <summary>一张散钞占的格数（32×16 贴图 ÷ 16 像素/格 = 2×1）。</summary>
        internal const int NoteCells = 2;

        public static GameItem Create(string modId, MachineInfo info)
        {
            GameSlotInventory batterySlot = new GameSlotInventory();
            GameGridInventory moduleGrid = new GameGridInventory(
                MachineHelper.DEFAULT_MODULE_BAY_CONFIG, MachineHelper.DEFAULT_MODULE_BAY_WIDTH);
            GameSlotInventory plateSlot = new GameSlotInventory();
            GameGridInventory paperGrid = new GameGridInventory(PaperGridWidth, PaperGridHeight);
            // 油墨槽改为“放液体容器”：玩家拿装墨的瓶子/桶来接，不再限定本模组的油墨罐
            GameSlotInventory inkSlot = new GameSlotInventory();
            GameGridInventory outputGrid = new GameGridInventory(OutputGridWidth, OutputGridHeight);
            GameSlotInventory noteSlot = new GameSlotInventory();
            // 状态文本用固定宽度版本：长句自动折行，不会把窗口越撑越宽
            // 状态栏比产出格窄一截，避免单选和长句把这一列撑宽。
            FixedWidthMachineryText statusText = new FixedWidthMachineryText(80);
            // 开关和档位都放在状态面板里，不另开一栏，存档槽位顺序不变。
            MachineryRadioButton autoPackToggle = new MachineryRadioButton(
                MachineBuilder.Loc(modId, "mech_label_autopack"), true, null);
            MachineryRadioList packForms = new MachineryRadioList(new[]
            {
                MachineBuilder.Loc(modId, "pack_target_bundle"),
                MachineBuilder.Loc(modId, "pack_target_box"),
                MachineBuilder.Loc(modId, "pack_target_case")
            });

            // 面板顺序 = 存档顺序：电力 0 / 模块 1 / 刻版 2 / 纸 3 / 墨 4 / 输出 5 / 状态 6 / 便签 7
            PixelWindow window = MachineHelper.CreateMachineryWindow(true,
                MachineHelper.PowerPanel(batterySlot),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_module"), moduleGrid, "module"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_plate"), plateSlot, "plate"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_paper"), paperGrid, "paper"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_ink"), inkSlot, "ink"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_output"), outputGrid, "output"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_status"),
                    StatusColumn(statusText, autoPackToggle, packForms), "status"),
                MachineBuilder.NotePanel(noteSlot));

            GameItem machine = MachineBuilder.CreateShell(modId, info, window);
            // 物品描述里补上“配方要哪些材料、各要几份/几印位”，数值取自 config
            MachineBuilder.AppendRecipeSummary(machine, RecipeText.Printer(modId));
            MachineBuilder.InitProcessing(machine, batterySlot, moduleGrid, ModBalance.PowerPrinter);

            // 刻版只收本模组刻版；纸区只收本模组纸张
            plateSlot.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(item) && item.IsTag(ModItemTags.Plate);
            paperGrid.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(item) && item.IsTag(ModItemTags.Paper);
            // 墨槽：任何玩家拥有的液体容器都能放，但必须真的装有本模组油墨（等级从液体标签读）
            inkSlot.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(item)
                && item.IsTag("LIQUID_CONTAINER_TAG")
                && InkHelper.ReadGradeLevel(item) >= 0;
            inkSlot.SetBackgroundFadeSprite("Items/water_container4", "xl");

            // 输出区只放行假钞：否则别处“找地方落脚”的物品（用完的模块、工具）会被吸进出货口
            MachineBuilder.AllowOnlyProduct(outputGrid, ModItemTags.Cash);
            MachineBuilder.SetupNoteSlot(machine, noteSlot, modId, "mech_note_printer_name",
                () => MachineBuilder.Loc(modId, "mech_note_printer") + "\n" + RecipeText.Printer(modId));

            MoneyPrinterEngine engine = new MoneyPrinterEngine(
                modId, machine, batterySlot, moduleGrid, statusText,
                plateSlot, paperGrid, inkSlot, outputGrid, autoPackToggle, packForms);
            machine.onCycleEndSlotItemFunc = (item, parentInventory, slot) => engine.RunCycle();
            // 机器刚造出来/刚摆上柜台时先算一次状态，避免窗口打开是一片空白
            engine.RefreshStatus();
            return machine;
        }

        /// <summary>状态文字居中，下面的“打包”和“捆/盒/提箱”作为一个左对齐组整体居中，四个方框就能对齐。</summary>
        private static MachineryStack StatusColumn(FixedWidthMachineryText statusText,
            MachineryRadioButton autoPackToggle, MachineryRadioList packForms)
        {
            MachineryStack controls = MachineryStack.Vertical(autoPackToggle, packForms);
            controls.align = MachineryStack.Align.Start;
            MachineryStack column = MachineryStack.Vertical(statusText, controls);
            column.align = MachineryStack.Align.Center;
            return column;
        }
    }

    /// <summary>印钞机的每日结算逻辑。</summary>
    internal sealed class MoneyPrinterEngine : ProgressMachine
    {
        private readonly GameSlotInventory plateSlot;
        private readonly GameGridInventory paperGrid;
        private readonly GameSlotInventory inkSlot;
        private readonly GameGridInventory outputGrid;
        private readonly MachineryRadioButton autoPackToggle;
        private readonly MachineryRadioList packForms;

        // 本批计划（仅用于“判定 → 开工”这一次调用；产出靠机器 tag 上的批次快照）
        private string plannedNoteId;
        private int plannedCount;
        private int plannedUnits;
        private int plannedInkMl;
        private int plannedSheets;

        /// <summary>
        /// 加工期间给“正在用的那一版纸”打的标记。
        /// 引擎实例在读档后会重建，只有物品 tag 能跨档记住是哪一版被锁住、该扣哪个的印位。
        /// </summary>
        private const string WorkingSheetTag = "COUNTERFEIT_PRINT_SHEET_TAG";

        /// <summary>盒 / 提箱整版纸配方：按 1 版 5 张小面额基准，盒 50 张 = 10 版，提箱 100 张 = 20 版。</summary>
        private const int SheetsPerBox = 10;
        private const int SheetsPerCase = 20;

        public MoneyPrinterEngine(string modId, GameItem machine, GameSlotInventory batterySlot,
            GameGridInventory moduleGrid, FixedWidthMachineryText statusText, GameSlotInventory plateSlot,
            GameGridInventory paperGrid, GameSlotInventory inkSlot, GameGridInventory outputGrid,
            MachineryRadioButton autoPackToggle, MachineryRadioList packForms)
            : base(modId, machine, batterySlot, moduleGrid, statusText)
        {
            this.plateSlot = plateSlot;
            this.paperGrid = paperGrid;
            this.inkSlot = inkSlot;
            this.outputGrid = outputGrid;
            this.autoPackToggle = autoPackToggle;
            this.packForms = packForms;
            autoPackToggle.onChanged = OnAutoPackToggled;
            packForms.group.onChanged = OnPackFormChanged;
            // 插刻版 / 放纸 / 放墨瓶的瞬间就重算状态
            BindStatusRefresh(batterySlot, moduleGrid, plateSlot, paperGrid, inkSlot, outputGrid);
            PrinterUpgrade.Upgraded += OnPrinterUpgraded;
        }

        private void OnPrinterUpgraded(GameItem machine)
        {
            if (machine == Machine)
            {
                RefreshStatus();
            }
        }

        protected override bool TryPlanBatch(out int work)
        {
            work = 0;
            plannedNoteId = null;
            plannedCount = 0;
            plannedUnits = 0;
            plannedInkMl = 0;
            plannedSheets = 0;
            // 每次判定都从“什么都不缺”开始，再按实际检查结果补缺项
            missingInputs.Clear();
            outputBlocked = false;
            packBlock = null;

            // 刻版决定面额；限定版刻版有耐久，用尽后不能继续开工
            GameItem plateItem = plateSlot.childItem;
            DenominationInfo denomination = ModItemIds.FindDenominationByPlate(plateItem?.identifier);
            if (denomination == null ||
                (DurabilityHelper.GetMaxDurability(plateItem) > 0 && DurabilityHelper.GetRealDurability(plateItem) <= 0))
            {
                MarkMissing("mech_label_plate");
                return false;
            }

            int unitsPerNote = ModBalance.NoteUnits(denomination);
            int sheetsPerBatch = ModBalance.SheetsForBatch(denomination);
            int inkPerNote = ModBalance.InkMlPerNote(denomination);

            // 先按当前选中的目标形态（散钞 / 捆 / 盒 / 提箱）算总版纸需求，缺纸时直接报当前档位需要几版
            GameItem sheet = FindUsablePaper();
            PaperRecipe paper = ModItemIds.FindPaperRecipe(sheet?.identifier);
            if (paper == null)
            {
                MarkMissing("mech_label_paper");
                return false;
            }
            CashForm packForm = SelectedPackForm();
            int notesPerBatch = Math.Max(1, ModBalance.SheetUses / unitsPerNote);
            bool isAutoPack = packForm == CashForm.Bundle || packForm == CashForm.Box || packForm == CashForm.Case;
            int packBatches = isAutoPack
                ? Math.Max(1, (ModItemIds.NotesInside(packForm) + notesPerBatch - 1) / notesPerBatch)
                : 1;
            int needSheets = packBatches * sheetsPerBatch;
            if (needSheets > MoneyPrinter.MaxPaperSheets)
            {
                string formName = PackFormLabel(packForm);
                packBlock = Loc("status_pack_over_grid", formName, needSheets, MoneyPrinter.MaxPaperSheets);
                return false;
            }
            int fullSheets = CountFullSheets();
            if (fullSheets < needSheets)
            {
                string formName = PackFormLabel(packForm);
                packBlock = Loc("status_pack_need", needSheets - fullSheets, formName, fullSheets, needSheets);
                return false;
            }

            // 墨决定品质的另一半，并按面额与张数扣减。
            GameItem inkContainer = inkSlot.childItem;
            int inkLevel = InkHelper.ReadGradeLevel(inkContainer);
            if (inkLevel < 0)
            {
                MarkMissing("mech_label_ink");
                return false;
            }
            InkGrade inkGrade = (InkGrade)inkLevel;
            int availableInkMl = InkHelper.ReadMl(inkContainer);

            int count;
            int inkNotes;
            if (isAutoPack)
            {
                plannedCount = 1;
                plannedUnits = packBatches * ModBalance.SheetUses;
                plannedSheets = needSheets;
                int notesInPack = ModItemIds.NotesInside(packForm);
                inkNotes = notesInPack;
                int needInkMl = ModBalance.InkMlForNotes(denomination, notesInPack);
                if (availableInkMl < needInkMl)
                {
                    MarkMissingText(Loc("status_ink_short", needInkMl, availableInkMl));
                    return false;
                }
                count = plannedCount;
            }
            else
            {
                // 墨够几张印几张（最多不超过单批基础张数）；一张都不够就停
                int affordable = inkPerNote <= 0 ? notesPerBatch : availableInkMl / inkPerNote;
                count = Math.Min(notesPerBatch, affordable);
                if (count <= 0)
                {
                    MarkMissingText(Loc("status_ink_short", inkPerNote, availableInkMl));
                    return false;
                }
                plannedCount = count;
                plannedUnits = count * unitsPerNote;
                plannedSheets = sheetsPerBatch;
                inkNotes = count;
            }

            CashQuality quality = ModItemIds.ResolveQuality(paper.Grade, inkGrade);
            plannedNoteId = ModItemIds.NoteId(denomination, quality);

            if (!CanFitOutputs(BuildOutputsByUpgrade(plannedNoteId, count)))
            {
                // 输出区放不下整批就不开工：原版机器“输出满了就停”的同一原则
                outputBlocked = true;
                return false;
            }

            // 品质越高越吃工：劣 20 / 普 30 / 高 40 / 顶 50
            work = ApplyQualityModuleReduction(ModBalance.WorkPrint(quality));
            plannedInkMl = ModBalance.InkMlForNotes(denomination, inkNotes);
            return true;
        }

        protected override void BeginBatch()
        {
            // 先用局部变量接住计划结果并写快照：扣纸/扣墨触发槽位变化时避免字段被改写
            string noteId = plannedNoteId;
            int count = plannedCount;
            int units = plannedUnits;
            int inkMl = plannedInkMl;
            int sheetsToConsume = Math.Max(1, plannedSheets);
            if (string.IsNullOrEmpty(noteId) || count <= 0)
            {
                return;
            }
            // 印钞机不受性能增产影响，仅由性能模块加速工作量推进
            StoreBatchSnapshot(noteId, count, units, inkMl);
            SetBatchExtraCount(0);

            // 开工时直接消耗纸、墨与限定版刻版耐久（和调墨机/造纸机一致），不等到出货才销毁
            GameItem inkContainer = inkSlot.childItem;
            if (inkContainer != null && inkMl > 0)
            {
                InkHelper.TryConsume(inkContainer, inkMl);
            }

            // 多格纸张在 childItems 中会出现多次，必须按实例去重，避免同一张纸被重复计数
            int consumed = 0;
            var seenSheets = new System.Collections.Generic.HashSet<GameItem>();
            foreach (GameItem sheet in new System.Collections.Generic.List<GameItem>(paperGrid.childItems))
            {
                if (consumed >= sheetsToConsume)
                {
                    break;
                }
                if (!IsSheet(sheet) || !seenSheets.Add(sheet))
                {
                    continue;
                }
                sheet.Destroy();
                consumed++;
            }

            GameItem plateItem = plateSlot.childItem;
            if (plateItem != null && DurabilityHelper.GetMaxDurability(plateItem) > 0)
            {
                DurabilityHelper.ChangeDurability(plateItem, -1);
                if (DurabilityHelper.GetRealDurability(plateItem) <= 0)
                {
                    plateItem.Destroy();
                    plateItem = null;
                }
            }

            // 锁住仍在使用的刻版和油墨容器，避免加工期间被抽走
            LockInput(plateItem);
            LockInput(inkSlot.childItem);
            ModEntry.Instance?.Log?.Log($"[印钞机] 开工扣料: {noteId} ×{count}, 印位={units}, 墨={inkMl}mL, 纸={sheetsToConsume}版");
        }

        protected override bool FinishBatch()
        {
            string noteId = BatchItemId;
            int count = BatchCount;
            if (string.IsNullOrEmpty(noteId) || count <= 0)
            {
                // 快照异常（理论上不会发生）：解锁输入后按“已交付”结束，避免机器永久锁死
                UnlockInputs();
                return true;
            }

            // 根据印钞机自动打包等级拆分产出形态（Lv1 捆 / Lv2 盒 / Lv3 提箱）
            var outputs = BuildOutputsByUpgrade(noteId, count);

            // 必须先确认输出区放得下整批：放不下时留到下一夜重试
            if (!CanFitOutputs(outputs))
            {
                return false;
            }

            // 兼容升级前已在加工中的老批次（纸上带有 WorkingSheetTag，交付时才扣料）；
            // 新批次在 BeginBatch 时已经扣完纸/墨/刻版，这里直接解锁出货即可。
            var workingSheets = new System.Collections.Generic.List<GameItem>();
            var seenSheets = new System.Collections.Generic.HashSet<GameItem>();
            foreach (GameItem item in paperGrid.childItems)
            {
                if (item != null && item.IsTag(WorkingSheetTag) && seenSheets.Add(item))
                {
                    workingSheets.Add(item);
                }
            }
            GameItem plateItem = plateSlot.childItem;
            GameItem inkContainer = inkSlot.childItem;

            // 先解锁再收尾：必须在 UnlockInputs 清掉 WorkingSheetTag 之前把 workingSheets 记下来
            UnlockInputs();

            if (workingSheets.Count > 0)
            {
                if (plateItem != null && DurabilityHelper.GetMaxDurability(plateItem) > 0)
                {
                    DurabilityHelper.ChangeDurability(plateItem, -1);
                    if (DurabilityHelper.GetRealDurability(plateItem) <= 0)
                    {
                        plateItem.Destroy();
                    }
                }

                int recipeSheets = RecipeSheetCount();
                if (recipeSheets > 1)
                {
                    int consumed = 0;
                    foreach (GameItem recipeSheet in workingSheets)
                    {
                        if (consumed >= recipeSheets)
                        {
                            break;
                        }
                        recipeSheet.Destroy();
                        consumed++;
                    }
                }
                else
                {
                    DurabilityHelper.ChangeDurability(workingSheets[0], -BatchUnits);
                    if (DurabilityHelper.GetRealDurability(workingSheets[0]) <= 0)
                    {
                        workingSheets[0].Destroy();
                    }
                }

                if (inkContainer != null)
                {
                    int consumeMl = BatchInkMl;
                    if (consumeMl <= 0 && ModItemIds.TryParseNoteId(noteId, out DenominationInfo spentDenom, out _))
                    {
                        int unitsPerNote = Math.Max(1, ModBalance.NoteUnits(spentDenom));
                        int notes = Math.Max(1, BatchUnits / unitsPerNote);
                        consumeMl = ModBalance.InkMlForNotes(spentDenom, notes);
                    }
                    if (consumeMl > 0)
                    {
                        InkHelper.TryConsume(inkContainer, consumeMl);
                    }
                }
            }

            // 扣耗材之前已用 CanFit 预检过输出区，这里只负责真正放进去
            foreach (var entry in outputs)
            {
                GridCapacity.SpawnUnchecked(outputGrid, entry.itemId, entry.count);
            }
            // 盒/提箱模式下性能增产的额外散钞（放不下的话尽量放进剩余格子）
            int extraNotes = BatchExtraCount;
            if (extraNotes > 0)
            {
                GridCapacity.TrySpawn(outputGrid, noteId, extraNotes, MoneyPrinter.NoteCells);
            }
            return true;
        }

        /// <summary>
        /// 开关打开时，按状态栏选中的档位把这一批散钞打成捆 / 盒 / 提箱。
        /// 不够一整包的零头仍出散钞。等级不够的档位在界面上是藏起来的。
        /// </summary>
        private System.Collections.Generic.List<(string itemId, int count, int cells)> BuildOutputsByUpgrade(
            string noteId, int noteCount)
        {
            var result = new System.Collections.Generic.List<(string, int, int)>();
            CashForm form = SelectedPackForm();
            if (form == CashForm.Note ||
                !ModItemIds.TryParseNoteId(noteId, out DenominationInfo denomination, out CashQuality quality))
            {
                result.Add((noteId, noteCount, MoneyPrinter.NoteCells));
                return result;
            }

            // 自动打包（捆、盒、提箱）：这一单的产出就是 1 个对应包装，张数已在开工时按整批扣过。
            if (form == CashForm.Bundle || form == CashForm.Box || form == CashForm.Case)
            {
                ModItemIds.PackGridSize(form, out int packWidth, out int packHeight);
                result.Add((ModItemIds.PackId(form, denomination, quality), 1, packWidth * packHeight));
                return result;
            }

            int perPack = ModItemIds.NotesInside(form);
            int packs = noteCount / perPack;
            int loose = noteCount % perPack;
            if (packs > 0)
            {
                ModItemIds.PackGridSize(form, out int width, out int height);
                result.Add((ModItemIds.PackId(form, denomination, quality), packs, width * height));
            }
            if (loose > 0 || packs == 0)
            {
                result.Add((noteId, packs == 0 ? noteCount : loose, MoneyPrinter.NoteCells));
            }
            return result;
        }

        private string packBlock;

        private int RecipeSheetCount()
        {
            CashForm form = SelectedPackForm();
            if (form == CashForm.Case)
            {
                return SheetsPerCase;
            }
            if (form == CashForm.Box)
            {
                return SheetsPerBox;
            }
            return 1;
        }

        /// <summary>
        /// 一版纸就是纸区里的一件纸，不要求耐久满。
        /// 用过一点的纸之前会被 >= 满耐久 漏掉，两版纸只数出一版。
        /// 多格物品在 childItems 里可能出现多次，按实例去重。
        /// </summary>
        private static bool IsSheet(GameItem sheet)
        {
            return sheet != null && sheet.IsTag(ModItemTags.Paper);
        }

        private int CountFullSheets()
        {
            var seen = new System.Collections.Generic.HashSet<GameItem>();
            int count = 0;
            foreach (GameItem sheet in paperGrid.childItems)
            {
                if (!IsSheet(sheet) || !seen.Add(sheet))
                {
                    continue;
                }
                count++;
            }
            return count;
        }

        /// <summary>Lv1 只能捆，Lv2 到盒，Lv3 到提箱。开关关掉就只出散钞。</summary>
        private CashForm SelectedPackForm()
        {
            if (!PrinterUpgrade.IsAutoPackEnabled(Machine) || PrinterUpgrade.GetLevel(Machine) < 1)
            {
                return CashForm.Note;
            }
            CashForm[] forms = { CashForm.Bundle, CashForm.Box, CashForm.Case };
            int maxIndex = Math.Min(forms.Length - 1, PrinterUpgrade.GetLevel(Machine) - 1);
            int index = Math.Clamp(Machine.GetTagReadonly(PrinterUpgrade.TagAutoPackForm).GetInt(), 0, maxIndex);
            return forms[index];
        }

        private bool CanFitOutputs(System.Collections.Generic.List<(string itemId, int count, int cells)> outputs)
        {
            if (outputs.Count == 1)
            {
                return GridCapacity.CanFit(outputGrid, outputs[0].itemId, outputs[0].count, outputs[0].cells);
            }
            int totalCells = 0;
            foreach (var entry in outputs)
            {
                totalCells += entry.count * entry.cells;
            }
            return GridCapacity.CanFit(outputGrid, outputs[0].itemId, 1, totalCells);
        }

        protected override string BuildStatusLine()
        {
            string baseLine;
            if (IsWorking)
            {
                packBlock = null;
                baseLine = WorkingOrReadyLine(string.Empty);
            }
            else if (!TryPlanBatch(out int work) || string.IsNullOrEmpty(plannedNoteId))
            {
                // 必须先跑 TryPlanBatch 清掉旧 packBlock 并重算；盒/提箱整版纸不够时优先显示 packBlock
                baseLine = !string.IsNullOrEmpty(packBlock) ? packBlock : WaitingLine();
            }
            else if (BatterySlot.childItem == null)
            {
                // 料齐了但没电池：夜间结算会直接跳过，明确提示免得以为机器坏了
                baseLine = Loc("status_waiting_battery");
            }
            else
            {
                string displayId = plannedNoteId;
                CashForm form = SelectedPackForm();
                if ((form == CashForm.Box || form == CashForm.Case) &&
                    ModItemIds.TryParseNoteId(plannedNoteId, out DenominationInfo denom, out CashQuality quality))
                {
                    displayId = ModItemIds.PackId(form, denom, quality);
                }
                string noteName = GeneralHelper.GetDisplayNameFromID(displayId);
                baseLine = Loc("status_preview_batch", noteName, plannedCount, EstimateDays(work));
            }
            SyncAutoPackControls();
            return baseLine + "\n" + PrinterUpgrade.GetStatusLine(Machine);
        }

        private void OnAutoPackToggled(bool on)
        {
            Machine.ModifyTag(PrinterUpgrade.TagAutoPackEnabled, state => state.Enable().SetInt(on ? 1 : 0));
            ModEntry.Instance?.Log?.Log($"[印钞机] 切换自动打包开关: {on}");
            RefreshStatus();
        }

        private void OnPackFormChanged(int index)
        {
            int maxIndex = Math.Max(0, PrinterUpgrade.GetLevel(Machine) - 1);
            int clamped = Math.Clamp(index, 0, maxIndex);
            Machine.ModifyTag(PrinterUpgrade.TagAutoPackForm, state => state.Enable().SetInt(clamped));
            ModEntry.Instance?.Log?.Log($"[印钞机] 切换打包档位: index={index}, clamped={clamped}");
            if (clamped != index)
            {
                packForms.Select(clamped);
            }
            RefreshStatus();
        }

        private string PackFormLabel(CashForm form)
        {
            switch (form)
            {
                case CashForm.Case: return Loc("pack_target_case");
                case CashForm.Box: return Loc("pack_target_box");
                case CashForm.Bundle: return Loc("pack_target_bundle");
                default: return Loc("pack_target_note");
            }
        }

        /// <summary>没升到 Lv1 之前不显示；关闭自动打包时把下方档位列表一并隐藏并禁用，避免误以为仍开着。</summary>
        private void SyncAutoPackControls()
        {
            if (autoPackToggle == null || packForms == null)
            {
                return;
            }
            int level = PrinterUpgrade.GetLevel(Machine);
            bool unlocked = level >= 1;
            bool autoPackOn = PrinterUpgrade.IsAutoPackEnabled(Machine);
            autoPackToggle.SetHidden(!unlocked);
            int maxIndex = Math.Max(0, level - 1);
            for (int i = 0; i < 3; i++)
            {
                MachineryRadioButton button = packForms.Get(i);
                if (button != null)
                {
                    bool show = unlocked && autoPackOn && i <= maxIndex;
                    button.SetHidden(!show);
                    button.SetDisabled(!show);
                }
            }
            if (!unlocked)
            {
                return;
            }
            autoPackToggle.SetOn(autoPackOn, false);
            if (!autoPackOn)
            {
                return;
            }
            int saved = Math.Clamp(Machine.GetTagReadonly(PrinterUpgrade.TagAutoPackForm).GetInt(), 0, maxIndex);
            if (packForms.selected != saved)
            {
                packForms.Select(saved);
            }
        }

        private void UnlockInputs()
        {
            UnlockInput(plateSlot.childItem);
            UnlockInput(inkSlot.childItem);
            // 纸区逐版解锁：加工中可能补了新纸，不能只解锁“当前印位最多”的那一版
            foreach (GameItem sheet in paperGrid.childItems)
            {
                UnlockInput(sheet);
                sheet.DisableTag(WorkingSheetTag);
            }
        }

        /// <summary>找开工时打上标记的那一版纸（读档后引擎重建，靠 tag 恢复）。</summary>
        private GameItem FindWorkingSheet()
        {
            foreach (GameItem item in paperGrid.childItems)
            {
                if (item.IsTag(WorkingSheetTag))
                {
                    return item;
                }
            }
            return null;
        }

        /// <summary>从纸区里挑第一张可用的纸（去掉耐久后每版纸按整版计，不再留残纸）。</summary>
        private GameItem FindUsablePaper()
        {
            foreach (GameItem item in paperGrid.childItems)
            {
                if (ModItemIds.FindPaperRecipe(item.identifier) != null)
                {
                    return item;
                }
            }
            return null;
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
    }
}
