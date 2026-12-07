using System;
using System.Collections.Generic;
using MyFirstMod.Content;
using MyFirstMod.UI;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 打包机（MOD_PLAN 4.5）：**按钮即时制作**，不接电池、不接模块、没有每日周期。
    ///
    /// 一次点击只把玩家选中档位的材料全部合成一档，不做连锁：
    /// 选“散叠”放 30 张散钞点一次 → 6 个散叠；选“捆”再点一次 → 3 个捆。
    /// 这样玩家想先压成散叠就压成散叠，不会被“从高档往低档自动找”抢跑。
    ///
    /// 原料与产物共用同一个打包格（原位合成）：产物一定比原料占的格子少，
    /// 因此不存在“输出区放不下”的问题，也不需要第二个仓库面板。
    /// </summary>
    internal static class CashPacker
    {
        // 打包格 12×20 = 240 格：散钞 2×1 能铺满 120 张，一箱 100 张一次倒进去也绰绰有余。
        private const int PackGridWidth = 12;
        private const int PackGridHeight = 20;

        /// <summary>当前选中打包档位（0=散叠 … 3=提箱），存机器 tag 以便读档恢复。</summary>
        public const string TargetFormTag = "COUNTERFEIT_PACK_TARGET_INT";

        public static GameItem Create(string modId, MachineInfo info)
        {
            GameGridInventory packGrid = new GameGridInventory(PackGridWidth, PackGridHeight);
            GameSlotInventory noteSlot = new GameSlotInventory();
            // 状态文本用固定宽度版本：缩窄到 80 像素，避免把打包机状态栏撑得过宽
            FixedWidthMachineryText statusText = new FixedWidthMachineryText(80);
            CashPackerEngine engine = new CashPackerEngine(modId, packGrid, statusText);

            MachineryButton packButton = new MachineryButton(
                MachineBuilder.Loc(modId, "button_pack"), engine.PackOnce, 72);
            packButton.SetFillWidth(false);
            packButton.SetDescription(MachineBuilder.Loc(modId, "button_pack_desc"));

            // 打包目标单选：只做玩家选中的那一档，不再“从高档往低档自动找”。
            // 这样玩家想把散钞先压成散叠时，按一次不会顺手被压成捆/盒。
            MachineryRadioList targetList = new MachineryRadioList(
                new[]
                {
                    MachineBuilder.Loc(modId, "pack_target_bundle"),
                    MachineBuilder.Loc(modId, "pack_target_box"),
                    MachineBuilder.Loc(modId, "pack_target_case")
                });
            MachineryStack controls = MachineryStack.Vertical(packButton, targetList);
            controls.align = MachineryStack.Align.Center;
            MachineryStack statusColumn = MachineryStack.Vertical(controls, statusText);
            statusColumn.align = MachineryStack.Align.Center;

            // 面板顺序 = 存档顺序：打包格 0（按钮/单选/状态文本没有库存，不影响索引）。
            PixelWindow window = MachineHelper.CreateMachineryWindow(true,
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_pack"), packGrid, "material"),
                MachineHelper.Panel(MachineBuilder.Loc(modId, "mech_label_status"),
                    statusColumn, "status"),
                MachineBuilder.NotePanel(noteSlot));

            GameItem machine = MachineBuilder.CreateShell(modId, info, window);
            // 物品描述里补上“每一档要几张散钞”，数量取自 ModItemIds 的打包链定义
            MachineBuilder.AppendRecipeSummary(machine, RecipeText.Packer(modId));
            // 打包格只收本模组的假钞与打包物，避免玩家把杂物塞进来当第二背包
            packGrid.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(item) && item.IsTag(ModItemTags.Cash);

            // 选择存进机器 tag：读档后恢复上次选中的档位，不用每次开窗重选
            int savedTarget = Math.Clamp(machine.GetTagReadonly(TargetFormTag).GetInt(),
                0, ModItemIds.PackForms.Length - 1);
            targetList.Select(savedTarget);
            engine.SetTarget(ModItemIds.PackForms[savedTarget]);
            targetList.group.onChanged = index =>
            {
                machine.ModifyTag(TargetFormTag, state => state.Enable().SetInt(index));
                engine.SetTarget(ModItemIds.PackForms[index]);
            };

            MachineBuilder.SetupNoteSlot(machine, noteSlot, modId, "mech_note_packer_name",
                () => MachineBuilder.Loc(modId, "mech_note_packer") + "\n" + RecipeText.Packer(modId));

            // 读档后把单选按钮同步回存档里的档位：
            // 工厂创建机器时存档 tag 还没回填（DecodeNodes 在工厂之后才写 tag），
            // 所以不能只在 Create 里读一次，必须在运行期每秒对齐一次。
            machine.onOneSecondItemFunc += (item, _, __) =>
            {
                int current = Math.Clamp(machine.GetTagReadonly(CashPacker.TargetFormTag).GetInt(),
                    0, ModItemIds.PackForms.Length - 1);
                if (current != targetList.selected)
                {
                    targetList.Select(current);
                    engine.SetTarget(ModItemIds.PackForms[current]);
                }
            };

            // 读档后补刷一次状态：不能在 onLoaded 里刷（会干扰 SaveManager.DecodeNodes 重建物品树），
            // 统一推迟到 OnGameLoadedLate（与三台进度型机器共用同一个登记处）
            MachineStatusRefresh.Register(engine.Refresh, () => machine != null);
            // 往打包格里放钞票/拿走钞票时立即重算“能打几个”，不用等下一次点击
            packGrid.onSlotAddItemEndFunc += (_, __, ___) => engine.Refresh();
            packGrid.onSlotRemoveItemEndFunc += (_, __, ___) => engine.Refresh();
            packGrid.onSlotChangeAmountItemFunc += (_, __, ___) => engine.Refresh();
            engine.Refresh();
            return machine;
        }
    }

    /// <summary>打包机的合成逻辑：一次点击 = 只处理玩家选中档位的全部可用材料。</summary>
    internal sealed class CashPackerEngine
    {
        /// <summary>一组“同面额同品质”的合成任务。输入物品必须是具体实例，不能只存 ID。</summary>
        private sealed class PackJob
        {
            public string OutputId;
            public readonly List<GameItem> Notes = new List<GameItem>();
            public int OutputCount;
        }

        private readonly string modId;
        private readonly GameGridInventory packGrid;
        private readonly FixedWidthMachineryText statusText;

        // 复用同一个列表：避免每次点击都新建一堆对象（点击频率低，但保持零垃圾的习惯）
        private readonly List<PackJob> jobs = new List<PackJob>();

        /// <summary>打包格里所有“包装壳”（散叠/捆/盒/提箱）；掏空后由收尾逻辑销毁。</summary>
        private readonly List<GameItem> sourceShells = new List<GameItem>();

        /// <summary>
        /// 正在执行合成。执行期间往网格里放产物会触发 onSlotAddItemEndFunc → Refresh，
        /// 而 Refresh 会重规划并清空 <see cref="jobs"/> —— 正在遍历它的循环就会抛
        /// “Collection was modified”。所以执行期间直接跳过刷新，结束后统一刷一次。
        /// </summary>
        private bool executing;

        /// <summary>玩家选中的目标档位（捆 / 盒 / 提箱）。</summary>
        private CashForm targetForm = CashForm.Bundle;

        private int plannedTotal;

        /// <summary>本次规划在打包格里识别到的散钞总张数（含各层包装内部的）。</summary>
        private int plannedNoteCount;

        /// <summary>当前档位合成 1 个需要几张散钞。</summary>
        private int plannedNotesPerOutput = 1;

        /// <summary>
        /// 诊断用：第一个“装得比应有张数少”的包装壳（老版本静默丢张会造出这种短装壳）。
        /// 状态栏会点名它，玩家就知道不是打包机坏了，而是某个捆/盒本身就不满。
        /// </summary>
        private GameItem shortShell;
        private int shortShellNotes;
        private int shortShellExpected;

        /// <summary>
        /// 被跳过、不参与本次打包的“已达目标档位或更高”的包装件数。
        /// 状态栏用它解释“为什么格子里明明有货却说没材料”（例如目标是盒，玩家只放了盒）。
        /// </summary>
        private int higherTierShells;

        public CashPackerEngine(string modId, GameGridInventory packGrid, FixedWidthMachineryText statusText)
        {
            this.modId = modId;
            this.packGrid = packGrid;
            this.statusText = statusText;
        }

        /// <summary>切换打包目标档位，并立即刷新状态预览。</summary>
        public void SetTarget(CashForm form)
        {
            targetForm = form;
            Refresh();
        }

        /// <summary>按钮回调：执行选中档位的一次合成（材料不够时什么都不做）。</summary>
        public void PackOnce()
        {
            if (executing)
            {
                // 上一次还没收尾（理论上不会发生），直接忽略连点
                return;
            }
            try
            {
                if (PlanTargetTier())
                {
                    ExecuteJobs();
                }
            }
            catch (Exception exception)
            {
                // 打包是玩家主动操作，出错时只记录，不能让界面卡死
                ModEntry.Instance?.Log?.Error("打包机合成异常: " + exception);
            }
            finally
            {
                executing = false;
            }
            Refresh();
        }

        /// <summary>
        /// 刷新状态文本（打开窗口、读档、切换档位、每次点击后调用）。
        ///
        /// 状态里一定会写出“一共识别到几张散钞”，这样玩家把包装丢进来看不出可合成时，
        /// 能立刻分辨是“张数不够”还是“面额/品质凑不到一组”，而不是只能干瞪眼。
        /// </summary>
        public void Refresh()
        {
            if (statusText == null || executing)
            {
                return;
            }
            try
            {
                if (!PlanTargetTier())
                {
                    RefreshInsufficientStatus();
                    return;
                }
                string outputName = GeneralHelper.GetDisplayNameFromID(jobs[0].OutputId);
                if (jobs.Count > 1)
                {
                    // 打包格里有多组不同面额/品质时，别让玩家以为只合出第一组
                    statusText.SetText(ModHelper.GetLocalized(modId, "status_pack_preview_more",
                        outputName, plannedTotal, jobs.Count, plannedNoteCount));
                    return;
                }
                statusText.SetText(ModHelper.GetLocalized(modId, "status_pack_preview",
                    outputName, plannedTotal, plannedNoteCount));
            }
            catch (Exception exception)
            {
                ModEntry.Instance?.Log?.Warning("刷新打包机状态失败: " + exception.Message);
            }
        }

        /// <summary>材料不够时的状态：区分“张数不够”和“凑不成一组”，并把差额说清楚。</summary>
        private void RefreshInsufficientStatus()
        {
            string formName = RecipeText.PackFormName(modId, targetForm);
            string message;
            if (plannedNoteCount <= 0)
            {
                // 格子里只有“已经达到或高于目标档位”的包装：告诉玩家原因，
                // 否则看起来就像打包机不认这些盒子
                message = higherTierShells > 0
                    ? ModHelper.GetLocalized(modId, "status_pack_already_target", formName)
                    : ModHelper.GetLocalized(modId, "status_pack_nothing");
            }
            else if (plannedNoteCount < plannedNotesPerOutput)
            {
                if (shortShell != null)
                {
                    // 点名那个装不满的壳：玩家才知道不是打包机坏了，而是某个捆/盒少放了几张
                    message = ModHelper.GetLocalized(modId, "status_pack_short_shell",
                        shortShellNotes, shortShellExpected, plannedNoteCount, plannedNotesPerOutput,
                        formName);
                }
                else
                {
                    // 还差几张就能打一档：例如 5 捆里其实只有 45 张时会提示“还差 5 张”
                    message = ModHelper.GetLocalized(modId, "status_pack_short",
                        plannedNotesPerOutput - plannedNoteCount, plannedNoteCount, plannedNotesPerOutput,
                        formName);
                }
            }
            else
            {
                // 张数够但分属不同面额/品质：每种都要单独凑够
                message = ModHelper.GetLocalized(modId, "status_pack_split",
                    plannedNoteCount, plannedNotesPerOutput, formName);
            }

            // 格子里还有被跳过的“已达目标档位或更高”的包装时补一句提示：
            // 玩家看到一堆盒却被告知“还差几张”时，才知道这些盒本来就不该被拆开
            if (higherTierShells > 0 && plannedNoteCount > 0)
            {
                message += "\n" + ModHelper.GetLocalized(modId, "status_pack_ignore_higher", formName);
            }
            statusText.SetText(message);
        }

        /// <summary>
        /// 只规划玩家选中的那一档。
        ///
        /// 关键点：**包装里装着的散钞也算数**。玩家丢 5 个“捆”（每个里面 10 张）进来选“盒”，
        /// 应该能直接压成 1 个盒 —— 所以这里会把每个包装内部的散钞逐层收集出来，
        /// 按“散钞自己的 ID”分组（面额 + 品质），而不是只看网格里露在外面的单张。
        ///
        /// 判定只读库存、不改库存，所以状态文本可以安全地反复调用。
        /// </summary>
        private bool PlanTargetTier()
        {
            jobs.Clear();
            sourceShells.Clear();
            plannedTotal = 0;
            plannedNoteCount = 0;
            shortShell = null;
            shortShellNotes = 0;
            shortShellExpected = 0;
            higherTierShells = 0;

            // 每一种包装都直接吃散钞（散叠 5 / 捆 10 / 盒 50 / 提箱 200）
            int notesPerOutput = ModItemIds.InputsPerPack(targetForm);
            plannedNotesPerOutput = notesPerOutput;
            Dictionary<string, PackJob> jobsByNoteId = new Dictionary<string, PackJob>(StringComparer.Ordinal);

            foreach (GameItem item in packGrid.childItems)
            {
                if (item == null || !item.IsTag(ModItemTags.Cash))
                {
                    continue;
                }
                if (ModItemIds.TryParseNoteId(item.identifier, out DenominationInfo denomination,
                        out CashQuality quality))
                {
                    AddNote(item, denomination, quality, notesPerOutput, jobsByNoteId);
                }
                else if (ModItemIds.TryParsePackId(item.identifier, out CashForm shellForm, out DenominationInfo _,
                             out CashQuality _))
                {
                    // 已经是目标档位的包装不需要再重打；其余低档或高档（如提箱转成捆）都按散钞总数重排
                    if (shellForm == targetForm)
                    {
                        higherTierShells++;
                        continue;
                    }

                    // 低一档的包装（比如目标盒时的捆/散叠）：记下壳子（掏空后销毁），
                    // 并把里面的散钞也算进总量
                    sourceShells.Add(item);
                    int before = plannedNoteCount;
                    CollectNotesInside(item, notesPerOutput, jobsByNoteId);
                    // 诊断：壳里实际张数少于它的标称张数，说明这个壳本身是短装的
                    // （旧版本的“内容区静默放不下”会造出这种壳），状态栏直接点名。
                    int inside = plannedNoteCount - before;
                    int nominal = ModItemIds.NotesInside(shellForm);
                    if (inside < nominal && (shortShell == null || nominal - inside > shortShellExpected - shortShellNotes))
                    {
                        shortShell = item;
                        shortShellNotes = inside;
                        shortShellExpected = nominal;
                    }
                }
            }

            foreach (PackJob job in jobs)
            {
                job.OutputCount = job.Notes.Count / notesPerOutput;
                if (job.OutputCount <= 0)
                {
                    continue;
                }
                // 不够合成一份的零头留在打包格里，不吞玩家的东西
                int usedInputs = job.OutputCount * notesPerOutput;
                if (usedInputs < job.Notes.Count)
                {
                    job.Notes.RemoveRange(usedInputs, job.Notes.Count - usedInputs);
                }
                plannedTotal += job.OutputCount;
            }
            jobs.RemoveAll(job => job.OutputCount <= 0);
            return jobs.Count > 0;
        }

        /// <summary>把一张散钞归进它所属的任务（按散钞 ID 分组 = 按面额 + 品质分组）。</summary>
        private void AddNote(GameItem note, DenominationInfo denomination, CashQuality quality,
            int notesPerOutput, Dictionary<string, PackJob> jobsByNoteId)
        {
            if (note == null || string.IsNullOrEmpty(note.identifier))
            {
                return;
            }
            // 统计“实际识别到的张数”：状态栏用它解释为什么能打/不能打
            plannedNoteCount++;
            if (!jobsByNoteId.TryGetValue(note.identifier, out PackJob job))
            {
                job = new PackJob
                {
                    OutputId = ModItemIds.PackId(targetForm, denomination, quality)
                };
                jobsByNoteId.Add(note.identifier, job);
                jobs.Add(job);
            }
            job.Notes.Add(note);
        }

        /// <summary>
        /// 递归收集一个包装里的所有散钞（兼容老存档的嵌套结构：盒里装捆、捆里装散叠）。
        /// 每一层都按“散钞自己的 ID”归组，所以新旧结构混用也能算对。
        /// </summary>
        private void CollectNotesInside(GameItem shell, int notesPerOutput,
            Dictionary<string, PackJob> jobsByNoteId)
        {
            GameInventory inner = PackContentsHelper.GetInnerInventory(shell);
            if (inner == null)
            {
                return;
            }
            foreach (GameItem child in inner.childItems)
            {
                if (child == null)
                {
                    continue;
                }
                if (ModItemIds.TryParseNoteId(child.identifier, out DenominationInfo denomination,
                        out CashQuality quality))
                {
                    AddNote(child, denomination, quality, notesPerOutput, jobsByNoteId);
                }
                else if (ModItemIds.IsPackId(child.identifier))
                {
                    CollectNotesInside(child, notesPerOutput, jobsByNoteId);
                }
            }
        }

        /// <summary>
        /// 执行合成：把每份产物要用的散钞**原样搬进**新包装
        /// （散钞可能在包装内部，MoveInto 会把它从原壳子里取出来）。
        /// 每消耗一份散钞腾出的格子一定比产物占的格子多，所以原位合成不会放不下。
        ///
        /// 顺序很关键：先把产物全部填好，再销毁被掏空的源壳子，最后才把产物摆进网格。
        /// 之前是“造一个摆一个”，5 捆恰好吃满一盒时，5 个空壳子还压在格子里，
        /// 3×2 的盒子可能刚好找不到连续空位，玩家看到的就是“凑够了却合不出来”。
        /// </summary>
        private void ExecuteJobs()
        {
            executing = true;
            // 搬运期间会短暂把源壳子掏空，这段时间禁止“空壳自动销毁”，
            // 否则收尾的 CleanupEmptyShells 会拿到已经销毁的对象。
            PackContentsHelper.BeginBulkEdit();
            // 产物先在“未落地”状态下填好，等源壳子清干净再统一摆位
            List<GameItem> outputs = new List<GameItem>();
            try
            {
                // 快照一份：执行过程中槽位事件/收尾都可能改动 jobs 列表
                PackJob[] planned = jobs.ToArray();
                int notesPerOutput = ModItemIds.InputsPerPack(targetForm);
                foreach (PackJob job in planned)
                {
                    int noteIndex = 0;
                    for (int produced = 0; produced < job.OutputCount; produced++)
                    {
                        GameItem output = DirectoryMaster.Item(job.OutputId);
                        if (output == null)
                        {
                            break;
                        }
                        for (int slot = 0; slot < notesPerOutput && noteIndex < job.Notes.Count; slot++, noteIndex++)
                        {
                            PackContentsHelper.MoveInto(job.Notes[noteIndex], output);
                        }
                        // 自检：理论上内容格刚好等于张数，一定装得下。
                        // 万一没装满就记一条日志，而不是让玩家拿到一个“少几张”的盒/提箱
                        // （短装的东西再喂回打包机时会莫名其妙凑不够数）
                        int movedInside = PackContentsHelper.GetInnerInventory(output)?.childItems.Count ?? 0;
                        if (movedInside < notesPerOutput)
                        {
                            ModEntry.Instance?.Log?.Warning(
                                $"打包机产物 {job.OutputId} 只装入 {movedInside}/{notesPerOutput} 张散钞");
                        }
                        // 标记已初始化：防止读档时被“老存档补内容”逻辑再填一遍
                        PackContentsHelper.MarkInitialized(output);
                        outputs.Add(output);
                    }
                }
                // 大转小或散钞凑不齐一整包时，把源壳子里剩下的散钞也取出来放回打包格，
                // 避免留下“只剩几张的残缺箱子”，多余钞票直接变成一张张散钞。
                List<GameItem> leftoverNotes = new List<GameItem>();
                foreach (GameItem shell in sourceShells)
                {
                    CollectDirectLooseNotes(shell, leftoverNotes);
                }
                // 源壳子已经空了的先销毁，给产物与多余散钞腾出连续空位
                CleanupEmptyShells();
                // 再把剩下的东西整理到顶部：物品是 2×1 / 2×2 / 3×2 的碎片，
                // 散落在格子里时很容易“还剩 20 格但找不到 3×2 的连续空位”，
                // 产物就会掉进兜底逻辑、玩家看到的是“凑够了却合不出来”
                CompactGrid();
                foreach (GameItem output in outputs)
                {
                    GraphUtils.TryAcceptAll(packGrid, output);
                    if (output.parentInventory == null)
                    {
                        // 兜底：整理后仍然放不下时退回玩家库存，不让产物漂浮消失
                        GraphUtils.EmporiumTryAdd(output);
                    }
                }
                foreach (GameItem leftover in leftoverNotes)
                {
                    GraphUtils.TryAcceptAll(packGrid, leftover);
                    if (leftover.parentInventory == null)
                    {
                        GraphUtils.EmporiumTryAdd(leftover);
                    }
                }
            }
            finally
            {
                PackContentsHelper.EndBulkEdit();
            }
            CompactGrid();
        }

        /// <summary>
        /// 把拆剩在源包装壳里的散钞（或嵌套子壳里的散钞）逐一摘出来放进列表，
        /// 这样源壳子彻底变空被销毁后，多余的钞票会作为一张张散钞留在打包格里。
        /// </summary>
        private static void CollectDirectLooseNotes(GameItem shell, List<GameItem> target)
        {
            GameInventory inner = PackContentsHelper.GetInnerInventory(shell);
            if (inner == null)
            {
                return;
            }
            // 先复制一份列表：Expel 会修改 inner.childItems
            foreach (GameItem child in new List<GameItem>(inner.childItems))
            {
                if (child == null)
                {
                    continue;
                }
                if (ModItemIds.TryParseNoteId(child.identifier, out _, out _))
                {
                    inner.Expel(child);
                    target.Add(child);
                }
                else if (ModItemIds.IsPackId(child.identifier))
                {
                    CollectDirectLooseNotes(child, target);
                }
            }
        }

        /// <summary>
        /// 打包完把格子重新排一遍。
        ///
        /// 原位合成会把产物塞进原料腾出来的零碎空隙里，几十个散叠/捆散落在各处很难数。
        /// 这里把物品全部取出来，按“形态（小→大）→ 品质（高→低）→ 面额（大→小）”排好后
        /// 从头逐行摆回去，玩家一眼就能看出自己攒了多少。
        ///
        /// 为什么取出再摆是安全的：物品只是被 Expel 摘下来（不销毁），
        /// 摆不回去时兜底丢回玩家库存（<see cref="GraphUtils.EmporiumTryAdd"/>），不会凭空消失。
        /// </summary>
        private void CompactGrid()
        {
            if (packGrid.childItems.Count <= 1)
            {
                return;
            }
            List<GameItem> items = new List<GameItem>(packGrid.childItems);
            items.Sort(CompareForLayout);
            foreach (GameItem item in items)
            {
                packGrid.Expel(item);
            }
            foreach (GameItem item in items)
            {
                GraphUtils.TryAcceptAll(packGrid, item);
                if (item.parentInventory == null)
                {
                    GraphUtils.EmporiumTryAdd(item);
                }
            }
        }

        /// <summary>整理排序：先按形态从小到大，再按品质从高到低，最后按面额从大到小。</summary>
        private static int CompareForLayout(GameItem left, GameItem right)
        {
            int leftForm = DescribeSortKey(left, out int leftQuality, out int leftFace);
            int rightForm = DescribeSortKey(right, out int rightQuality, out int rightFace);
            if (leftForm != rightForm)
            {
                return leftForm.CompareTo(rightForm);
            }
            if (leftQuality != rightQuality)
            {
                return rightQuality.CompareTo(leftQuality);
            }
            if (leftFace != rightFace)
            {
                return rightFace.CompareTo(leftFace);
            }
            return string.CompareOrdinal(left.identifier, right.identifier);
        }

        /// <summary>取排序用的三个维度：形态序号 / 品质 / 面额。</summary>
        private static int DescribeSortKey(GameItem item, out int quality, out int faceValue)
        {
            quality = 0;
            faceValue = 0;
            if (item == null)
            {
                return 0;
            }
            if (ModItemIds.TryParseNoteId(item.identifier, out DenominationInfo denomination,
                    out CashQuality noteQuality))
            {
                quality = (int)noteQuality;
                faceValue = denomination.FaceValue;
                return 0;
            }
            if (ModItemIds.TryParsePackId(item.identifier, out CashForm form, out DenominationInfo packDenomination,
                    out CashQuality packQuality))
            {
                quality = (int)packQuality;
                faceValue = packDenomination.FaceValue;
                return (int)form;
            }
            // 不属于打包机的物品（正常进不来）：排在最后，保持原样
            return int.MaxValue;
        }

        /// <summary>
        /// 收尾：把被掏空的包装壳销毁（玩家不想在打包格里留一堆空盒子）。
        /// 只销毁“内容区真的空了”的壳，剩下的壳保留它没被用掉的散钞。
        /// </summary>
        private void CleanupEmptyShells()
        {
            foreach (GameItem shell in sourceShells)
            {
                if (shell == null)
                {
                    continue;
                }
                GameInventory inner = PackContentsHelper.GetInnerInventory(shell);
                if (inner == null || inner.childItems.Count > 0)
                {
                    // 还装着没被用掉的散钞：重算一下价值就留着
                    PackContentsHelper.RefreshValue(shell);
                    continue;
                }
                shell.Destroy();
            }
            sourceShells.Clear();
        }
    }
}
