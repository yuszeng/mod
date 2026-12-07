using System;
using MyFirstMod.Content;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 机器工厂的分发点：把“物品 ID”映射到具体的机器实现，
    /// 同时集中提供三台机器共用的外壳（贴图/名字/售价/标签）与槽位规则，
    /// 避免每个机器类重复写同样的初始化代码。
    /// </summary>
    internal static class MachineBuilder
    {        /// <summary>通用模块（性能/质量）的模块类型标签，见原版 ContainerHelper 的过滤规则。</summary>
        private const string UniversalModuleType = "MODULE_TYPE_UNIVERSAL";

        /// <summary>创建机器的统一入口（由 ModItems 的工厂函数调用）。</summary>
        public static GameItem Create(string modId, MachineInfo info)
        {
            switch (info.Id)
            {
                case ModItemIds.PaperMaker:
                    return PaperMaker.Create(modId, info);
                case ModItemIds.InkMixer:
                    return InkMixer.Create(modId, info);
                case ModItemIds.Printer:
                    return MoneyPrinter.Create(modId, info);
                case ModItemIds.Packer:
                    return CashPacker.Create(modId, info);
                default:
                    // 以后新增的机器：只给外壳，保证调试生成不报错
                    return CreateShell(modId, info, null);
            }
        }

        /// <summary>机器外壳：名字、描述、贴图、形状、售价、类型与“这是一台容器机器”的标签。</summary>
        public static GameItem CreateShell(string modId, MachineInfo info, PixelWindow window)
        {
            GameItem machine = ItemDirectory.CreateEmptyItem()
                .SetName(Loc(modId, "item_machine_" + info.SpriteKey + "_name"))
                .SetSpriteAndShapeFromMod(modId, info.SpriteKey)
                // 形状显式写成矩形：SetSpriteAndShapeFromMod 是“按贴图 alpha 采样”算形状的，
                // 贴图里哪怕有一格是透明的，机器在柜台里就会缺一角、摆放也站不稳。
                // 这里再兜一层，保证外形恒等于 MachineInfo 声明的格数。
                .SetShape(new GridShapeBuilder(info.CellsWide, info.CellsHigh).SetDataFill(1).Build());

            machine.shortDescription = Loc(modId, "item_machine_" + info.SpriteKey + "_desc");
            machine.unitValue = info.Price;
            machine.SetGameItemType(TypeHelper.MACHINE);
            if (window != null)
            {
                machine.SetContentWindow(window);
            }

            // CONTAINER_TAG：机器是有内容窗口的容器（原版机器都有）
            // manufacture：让柜台/仓库把它归类成生产设备
            machine.EnableTag("CONTAINER_TAG");
            machine.EnableTag("manufacture");
            machine.EnableTag(ModItemTags.Machine);
            return machine;
        }

        /// <summary>
        /// 在机器描述后面追加“配方摘要”（具体要哪些材料、各要几份）。
        /// 摘要由 <see cref="RecipeText"/> 按当前配置生成，改配置后说明会跟着变，
        /// 玩家不用翻代码或猜。
        /// </summary>
        public static void AppendRecipeSummary(GameItem machine, string summary)
        {
            if (machine == null || string.IsNullOrEmpty(summary))
            {
                return;
            }
            machine.shortDescription = (machine.shortDescription ?? string.Empty) + "\n\n" + summary;
        }

        /// <summary>
        /// 三台“每日推进”机器的共同初始化。顺序有意义：
        /// 电池槽必须是第一个存储槽（MachineHelper.GetBatterySlot 固定取 index 0），
        /// 模块区必须是第二个（GetModuleInv 固定取 index 1）。
        /// </summary>
        public static void InitProcessing(GameItem machine, GameSlotInventory batterySlot,
            GameGridInventory moduleGrid, int powerDraw)
        {
            MachineryHelper.InitMachinery(machine, powerDraw);
            MachineHelper.SetupBatterySlot(batterySlot, machine);
            MachineHelper.SetupModuleBay(moduleGrid, machine, null, new[] { UniversalModuleType });

            // 基础速度 = 配置值；性能模块按原版公式提速：speed = base + base × 性能% / ratio / 100
            MachineProgressHelper.InitProgressTypeMachine(machine, ModBalance.SpeedBase);
            machine.ModifyTag(MachineHelper.MACHINE_PERFORMANCE_RATIO_INT,
                state => state.Enable().SetInt(ModBalance.PerformanceRatio));
            // 质量加成 ÷ 2 才是实际减免百分比（对应 MOD_PLAN 4.3 的“质量加成/2”）
            machine.ModifyTag(MachineHelper.MACHIME_QUALITY_RATIO_INT, state => state.Enable().SetInt(2));

            // 标准化机器标签：原版模块区扩容工具、部分提示信息会读它
            machine.EnableTag(MachineHelper.STANDARD_MACHINE_TAG);
            // 增压器目标判定读的就是这个标签（见原版 MachineTurboBoosterAdv.IsTurboBoostEligible）。
            // 蒸发器、冰箱这些原版机器都显式打了它；我们的机器也补上，
            // 否则增压器拖过来时可能因为判定差异整台机器都不可选。
            machine.EnableTag("TURBO_BOOST_ELIGIBLE_TAG");
            // 读档时原版会对带 STANDARD_MACHINE_TAG 的机器调用 MachineHelper.LoadUpgrade，
            // 它会读 MODULE_UPGRADE_STAGE_INT 决定要不要重建模块区形状。
            // 显式写 0 = “没有做过扩容”，避免读档走到未初始化的分支。
            machine.ModifyTag(MachineHelper.MODULE_UPGRADE_STAGE_INT, state => state.Enable().SetInt(0));
        }

        /// <summary>
        /// 输出区放行规则：只接受本模组自己的产物标签。
        ///
        /// 为什么不能全放行：很多“用完找地方落脚”的物品会走 <c>GraphUtils.EmporiumTryAdd</c>，
        /// 那条链从鼠标当前所在库存开始找位置，出货口全放行就会被吸进去；
        /// 原版机器的成品区一律不接收任何物品。
        /// </summary>
        public static void AllowOnlyProduct(GameGridInventory outputGrid, string productTag)
        {
            outputGrid.mayInventoryAddItemFunc = (item, _) => item != null && item.IsTag(productTag);
        }

        /// <summary>
        /// 把增压器（涡轮增压 / 高压电池等）从“什么都能放”的格子里排除掉。
        ///
        /// 为什么必须排除：拖一个增压器到机器图标上时，原版会**先尝试塞进机器的格子**，
        /// 只要任何一个格子接受它，就不会走到“对机器使用工具”的分支 ——
        /// 玩家看到的就是“增压器拖上去没反应/直接被吸进机器”。
        /// 造纸机的材料区、调墨机的色素区都是“任意已拥有的非容器物品”，
        /// 必须像原版印钞机 <c>MachinePrinter.RefuseTurboBoosters</c> 那样显式拒绝。
        /// </summary>
        public static void RefuseTurboBoosters(GameInventory inventory)
        {
            if (inventory == null)
            {
                return;
            }
            Func<GameItem, GameInventory, bool> previousRule = inventory.mayInventoryAddItemFunc;
            inventory.mayInventoryAddItemFunc = (item, inv) =>
                !MachineTurboBoosterAdv.IsTurboBooster(item) && (previousRule == null || previousRule(item, inv));
        }

        /// <summary>
        /// 水槽规则：只收玩家已拥有的液体容器，并且把油墨罐排除在外
        /// （油墨罐也带 LIQUID_CONTAINER_TAG，不排除的话会被当成“水”倒进机器）。
        /// </summary>
        public static void SetupWaterSlot(GameSlotInventory waterSlot)
        {
            waterSlot.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(item)
                && item.IsTag("LIQUID_CONTAINER_TAG")
                && !item.IsTag(ModItemTags.InkCan)
                // 装过油墨的通用容器不能再当“纯水”用：否则墨会被当成水倒进配方
                && InkHelper.ReadMl(item) == 0;
            waterSlot.SetBackgroundFadeSprite("Items/water_container4", "xl");
        }

        /// <summary>本地化短名，减少各机器类里重复的 ModHelper.GetLocalized。</summary>
        public static string Loc(string modId, string key, params object[] args)
        {
            return ModHelper.GetLocalized(modId, key, args);
        }

        /// <summary>
        /// 给“产物档位单选”接上存档：选择写进机器 tag，读档后每秒同步一次。
        ///
        /// 为什么要每秒同步一次：工厂创建机器时存档 tag 还没回填（SaveManager.DecodeNodes
        /// 在工厂之后才写 tag），只在 Create 里读一次会永远拿到默认档位。
        /// 这里每秒只做一次整数比较，开销可以忽略。
        /// </summary>
        /// <param name="applySelection">选中项变化的回调，参数是单选项下标。</param>
        public static void BindTargetSelector(GameItem machine, MachineryRadioList targetList, string targetTag,
            Action<int> applySelection)
        {
            if (machine == null || targetList == null)
            {
                return;
            }
            int optionCount = Math.Max(1, targetList.group.buttons.Count);
            int saved = Math.Clamp(machine.GetTagReadonly(targetTag).GetInt(), 0, optionCount - 1);
            targetList.Select(saved);
            applySelection?.Invoke(saved);

            targetList.group.onChanged = index =>
            {
                machine.ModifyTag(targetTag, state => state.Enable().SetInt(index));
                applySelection?.Invoke(index);
            };

            machine.onOneSecondItemFunc += (item, _, __) =>
            {
                int current = Math.Clamp(machine.GetTagReadonly(targetTag).GetInt(), 0, optionCount - 1);
                if (current == targetList.selected)
                {
                    return;
                }
                targetList.Select(current);
                applySelection?.Invoke(current);
            };
        }

        /// <summary>
        /// 机器最右侧的“便签纸”面板：和原版机器同款——一个便签槽，里面插着一张 postit。
        ///
        /// 之前这里是“一块固定文字”，和原版观感不一致（原版是能拿出/放入的便签物品）。
        /// 改成真正的槽位后，玩家可以像原版熔炉那样双击查看说明，也能把便签拿出来收好。
        /// </summary>
        public static MachineryPanel NotePanel(GameSlotInventory noteSlot)
        {
            return MachineHelper.NotePanel(noteSlot);
        }

        /// <summary>
        /// 便签槽初始化 + 自动补一张说明便签。
        ///
        /// 为什么不在工厂里直接塞便签：DirectoryMaster.Item 创建完物品会把“新建物品自带的子物品”
        /// 全部销毁（原版防止存档树错乱的保护），工厂里塞的便签会被立刻清掉。
        /// 所以改成机器落地后每秒检查一次槽位，空着才补——玩家把便签拿走也不会被强行塞回去。
        /// </summary>
        public static void SetupNoteSlot(GameItem machine, GameSlotInventory noteSlot, string modId,
            string noteNameKey, string noteBodyKey)
        {
            SetupNoteSlot(machine, noteSlot, modId, noteNameKey, () => Loc(modId, noteBodyKey));
        }

        /// <summary>
        /// 便签正文改用“现算”的委托版本：配方摘要依赖配置，必须在真正造便签时才求值，
        /// 不能像纯本地化那样在注册阶段就定稿。
        /// </summary>
        public static void SetupNoteSlot(GameItem machine, GameSlotInventory noteSlot, string modId,
            string noteNameKey, Func<string> noteBodyProvider)
        {
            // 只收 postit，并把空槽的背景换成便签淡色底图（原版 MachineHelper.SetupManualSlot）
            MachineHelper.SetupManualSlot(noteSlot);
            // 指南书本身也是文档，允许插进便签槽（模具文档里承诺过这个用法）。
            // 注意这里是覆盖而不是追加：多播委托只取最后一个返回值，追加一个“只认指南”的规则
            // 会把原版的 postit 规则整个盖成 false。
            noteSlot.mayInventoryAddItemFunc = (item, _) =>
                item != null && (item.identifier == "postit" || item.IsTag("GUIDE_PAPER_TAG"));

            // 便签正文只算一次：配方来自配置，运行期不会变，没必要每秒重新拼字符串
            bool bodySynced = false;
            machine.onOneSecondItemFunc += (item, _, __) =>
            {
                if (bodySynced)
                {
                    return;
                }
                string body = BuildNoteBody(noteBodyProvider);
                GameItem existing = noteSlot.childItem;
                if (existing == null)
                {
                    GameItem note = CreateNoteItem(modId, noteNameKey, body);
                    GraphUtils.TryAcceptAllOrDestroy(noteSlot, note, "machine note");
                    bodySynced = true;
                    return;
                }

                // 老存档里的便签是旧版本造的（只有“用法”，没有各类材质的配方清单）。
                // 玩家的机器早就摆下去了，不原地更新的话永远看不到新补的配方说明。
                // 只改“我们自己的说明便签”：名字对得上才算，玩家自己塞的便签不动。
                bodySynced = true;
                if (existing.identifier == "postit" && existing.name == Loc(modId, noteNameKey)
                    && existing.IsTag("MACHINE_MANUAL_TAG") && existing.flavorText != body)
                {
                    existing.flavorText = body;
                }
            };
        }

        /// <summary>把本地化里的字面量 \n 还原成真换行，统一在一处做，避免两处写法不一致。</summary>
        private static string BuildNoteBody(Func<string> noteBodyProvider)
        {
            return (noteBodyProvider?.Invoke() ?? string.Empty).Replace("\\n", "\n");
        }

        /// <summary>造一张说明便签：内容取自模组本地化，带文档类型与原版手册标签。</summary>
        private static GameItem CreateNoteItem(string modId, string noteNameKey, string body)
        {
            GameItem note = DirectoryMaster.Item("postit");
            note.name = Loc(modId, noteNameKey);
            // 正文已经由 BuildNoteBody 还原过换行，这里直接用
            note.flavorText = body ?? string.Empty;
            note.SetGameItemType("DOCUMENT");
            note.EnableTag("IMPORTANT_TAG");
            note.EnableTag("MACHINE_MANUAL_TAG");
            note.unitValue = 0;
            return note;
        }
    }
}
