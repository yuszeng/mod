using System;
using System.Collections.Generic;

namespace MyFirstMod.Content
{
    /// <summary>
    /// 打包物品（散叠 / 捆 / 盒 / 提箱）的容器行为。
    ///
    /// 为什么要做成容器：玩家希望像“一包营养果”那样双击打开、看到里面的东西。
    /// **每一级内部都直接装单张散钞**（散叠 5 张、捆 10 张、盒 50 张、提箱 200 张），
    /// 不再出现“捆里是三叠、盒里是五捆”的嵌套结构 —— 玩家打开任何一档，
    /// 看到的都是一张张可以单独拿走的钞票。
    ///
    /// 价值规则：打包物的 unitValue 不再写死，而是由“内部实际含有的散钞面值”重算，
    /// 再乘上盒/提箱溢价。玩家把里面的钱拿走之后，壳子的价值会同步掉到包装价，
    /// 避免“掏空提箱再按满箱卖”的复制漏洞。
    /// </summary>
    internal static class PackContentsHelper
    {
        /// <summary>内容已初始化过。空壳被玩家故意掏空后，读档不会自动补钱。</summary>
        public const string InitializedTag = "COUNTERFEIT_PACK_INITIALIZED_TAG";

        /// <summary>
        /// “空壳自动销毁”的抑制层数。
        ///
        /// 批量搬空/重建内容（旧存档展开、读档补内容、打包机合成搬钞）时，壳子会短暂出现
        /// “内部是空的”的中间状态，这时绝不能把它删掉，否则会把正在重建的包装一起拆了。
        /// 用计数器而不是 bool，是因为这些流程可能嵌套（打包机收尾里又会触发旧档展开）。
        /// </summary>
        private static int emptyDestroySuppression;

        /// <summary>进入“批量搬运”区间：这段时间里掏空壳子不会触发自动销毁。</summary>
        public static void BeginBulkEdit()
        {
            emptyDestroySuppression++;
        }

        /// <summary>离开“批量搬运”区间（与 <see cref="BeginBulkEdit"/> 成对调用）。</summary>
        public static void EndBulkEdit()
        {
            if (emptyDestroySuppression > 0)
            {
                emptyDestroySuppression--;
            }
        }

        /// <summary>空包装本身的回收价（纸张/绳带/铁皮的成本）。</summary>
        public const int PackagingValue = 5;

        /// <summary>一行放几张散钞：单张贴图 32×16 = 2×1 格，10 格宽正好放 5 张。</summary>
        private const int NotesPerRow = 5;

        /// <summary>提箱内容区一屏显示几行（其余靠滚轮翻）。</summary>
        private const int CaseVisibleRows = 6;

        /// <summary>给一个打包物品挂上内容窗口、过滤规则与价值刷新回调。</summary>
        public static void Init(GameItem pack, CashForm form, DenominationInfo denomination, CashQuality quality)
        {
            if (pack == null)
            {
                return;
            }

            (PixelWindow window, GameInventory innerInventory) = CreateInnerWindow(form);
            pack.SetContentWindow(window);

            // 这里刻意不用 ContainerHelper.InitContainerItem：
            // 它会加上 IMPORTANT_TAG，而原版不允许出售带该标签的物品——打包物必须能卖给商店。
            // 自己挂 CONTAINER_TAG 即可获得“双击打开内部格子”的全部行为。
            pack.EnableTag("CONTAINER_TAG");
            string inputId = ModItemIds.PackInputId(form, denomination, quality);
            // 只收本面额本品质的单张散钞，其他东西（包括下一级包装）一概进不来
            innerInventory.mayInventoryAddItemFunc = (item, _) =>
                item != null && GeneralHelper.IsItemOwned(item) && item.identifier == inputId;

            // unitValue 已经由 RefreshValue 把内容价值算进去了；
            // 加这个标签让原版估值时不要再把内部物品的价格重复加一遍
            pack.EnableTag("IGNORE_CHILD_VALUE");

            // 内容变化后立即重算价值：拿走几张，壳子的售价就跟着降。
            // 注意要向上刷新：提箱里的一个散叠被掏空时，提箱自己的 unitValue 也必须跟着降，
            // 否则会出现“掏空内层、整箱仍按满箱卖”的漏洞。
            innerInventory.onSlotAddItemEndFunc += (item, _, __) => RefreshPackAndAncestors(pack);
            innerInventory.onSlotRemoveItemEndFunc += (item, _, __) => RefreshPackAndAncestors(pack);

            // 空壳自动销毁：内容被拿光的散叠 / 捆 / 盒 / 提箱不该继续占格子。
            // 为什么放在每秒回调里而不是移除回调里：Expel 触发完移除回调后还会继续读
            // parent 链（FindParentType + ValidateShapeState），当场销毁父物品会踩到已销毁对象；
            // 推迟到下一次每秒 tick，既安全，玩家也感觉不到延迟。
            pack.onOneSecondItemFunc += (item, _, __) => DestroyIfEmpty(item);

            // 读档时补一次：老存档里的打包物没有内容窗口/内容节点，这里把它们补成满的；
            // 已经初始化过的空壳不会重复补钱。
            // 注意：不能在 onLoaded 里直接补——那会往 SaveManager 正在重建的物品树里塞新物品，
            // 所以先登记，等 OnGameLoadedLate 再统一处理（与机器状态刷新同一套做法）。
            pack.onLoaded += QueueFillAfterLoad;
        }

        /// <summary>
        /// 内容空了就销毁壳子（每秒由原版物品计时器回调一次）。
        ///
        /// 只处理“已经初始化过”的包装：刚造出来、还等着补内容的空壳不能删。
        /// 批量搬运（打包机合成、旧档展开）期间由 <see cref="BeginBulkEdit"/> 拦掉。
        /// </summary>
        private static void DestroyIfEmpty(GameItem pack)
        {
            if (pack == null || emptyDestroySuppression > 0 || !pack.IsTag(InitializedTag))
            {
                return;
            }
            GameInventory innerInventory = GetInnerInventory(pack);
            if (innerInventory == null || innerInventory.childItems.Count > 0)
            {
                return;
            }
            // 正被鼠标拿着（已从格子摘下）时不动手：玩家可能正把它拖去别处
            if (pack.parentInventory == null)
            {
                return;
            }
            pack.Destroy();
        }

        // ---- 读档后补内容（推迟到 OnGameLoadedLate）----

        private static readonly List<GameItem> pendingFills = new List<GameItem>();
        private static bool fillHooked;

        private static void QueueFillAfterLoad(GameItem pack)
        {
            if (pack == null)
            {
                return;
            }
            if (!fillHooked)
            {
                fillHooked = true;
                ModHook.OnGameLoadedLate += FlushPendingFills;
            }
            if (!pendingFills.Contains(pack))
            {
                pendingFills.Add(pack);
            }
        }

        private static void FlushPendingFills()
        {
            foreach (GameItem pack in pendingFills)
            {
                try
                {
                    EnsureFilled(pack);
                }
                catch (Exception exception)
                {
                    ModEntry.Instance?.Log?.Warning("读档后补打包内容失败: " + exception.Message);
                }
            }
            pendingFills.Clear();
        }

        /// <summary>模组卸载时注销静态事件并清空待处理名单。</summary>
        internal static void Shutdown()
        {
            if (!fillHooked)
            {
                return;
            }
            fillHooked = false;
            ModHook.OnGameLoadedLate -= FlushPendingFills;
            pendingFills.Clear();
        }

        /// <summary>
        /// 确保打包物内部是满的。只在“还没有初始化过”时填充，
        /// 因此新造的打包物、老存档迁移都会走这里，而玩家故意掏空的壳子不会在重进游戏后复活。
        /// </summary>
        public static void EnsureFilled(GameItem pack)
        {
            if (pack == null || !ModItemIds.TryParsePackId(pack.identifier, out CashForm form,
                    out DenominationInfo denomination, out CashQuality quality))
            {
                return;
            }

            GameInventory innerInventory = GetInnerInventory(pack);
            if (innerInventory == null)
            {
                return;
            }

            // 读档前就已经初始化过：说明这个壳子本来有内容，空了只可能是被玩家掏空了
            bool wasInitialized = pack.IsTag(InitializedTag);

            // 补内容/展开旧结构期间会短暂把内部清空，这段区间里禁止自动销毁
            BeginBulkEdit();
            try
            {
                // 老存档迁移：把“捆里装散叠”的旧嵌套结构展开成一张张散钞。
                // 必须放在补全之前 —— 旧容器里有东西时会被当成“已有内容”而跳过补全。
                FlattenLegacyContents(pack, innerInventory);

                if (!wasInitialized)
                {
                    // 有内容（例如刚读档恢复出来的老打包物）就不补，避免重复塞钱
                    if (innerInventory.childItems.Count == 0)
                    {
                        FillContents(innerInventory, form, denomination, quality);
                    }
                    pack.EnableTag(InitializedTag);
                }
            }
            finally
            {
                EndBulkEdit();
            }

            // 读档时顺手清理空的包装壳：老存档里被掏空过的盒/提箱不该一直躺在仓库里
            if (wasInitialized && innerInventory.childItems.Count == 0)
            {
                pack.Destroy();
                return;
            }

            RefreshValue(pack);
        }

        /// <summary>
        /// 从发生变化的打包物开始，沿“父包装”链向上重算价值。
        /// 提箱 → 盒 → 散叠最多几层（老存档），这里留 8 层余量防止异常数据造成死循环。
        /// </summary>
        private static void RefreshPackAndAncestors(GameItem pack)
        {
            GameItem current = pack;
            for (int depth = 0; depth < 8 && current != null; depth++)
            {
                RefreshValue(current);
                // parentInventory 是“装着 current 的内部库存”，它的宿主物品就是上一级包装
                current = current.parentInventory?.GetParentItem();
            }
        }

        /// <summary>按内部实际含有的散钞面值重算 unitValue。</summary>
        public static void RefreshValue(GameItem pack)
        {
            if (pack == null || !ModItemIds.TryParsePackId(pack.identifier, out CashForm form,
                    out DenominationInfo _, out CashQuality _))
            {
                return;
            }
            GameInventory innerInventory = GetInnerInventory(pack);
            if (innerInventory == null)
            {
                return;
            }

            int noteValue = 0;
            foreach (GameItem child in innerInventory.childItems)
            {
                noteValue += SumNoteValue(child);
            }

            // 盒/提箱溢价只作用在“散钞面值”上，不嵌套复利。
            int bonusPercent = ModItemIds.PackBonusPercent(form);
            int packedValue = ModItemIds.RoundTo5(noteValue * (100 + bonusPercent) / 100.0);
            pack.unitValue = PackagingValue + packedValue;
        }

        /// <summary>取打包物内部的内容库存；没有内容窗口时返回 null。</summary>
        public static GameInventory GetInnerInventory(GameItem pack)
        {
            return pack?.contentWindow?.child as GameInventory;
        }

        /// <summary>
        /// 把一件物品搬进打包物的内容区。
        /// 打包机合成时把对应的几张散钞原样搬进新包装，
        /// 因此掏空/半满的壳不会在升级时被“重新填满”复制出钱。
        /// </summary>
        public static void MoveInto(GameItem source, GameItem target)
        {
            GameInventory targetInventory = GetInnerInventory(target);
            if (source == null || targetInventory == null)
            {
                return;
            }
            // TryAcceptAll 会把物品从原来的位置移到包装内部（Expel + UncheckedAccept），
            // 不需要额外 Destroy，也不会留下“漂浮”的旧引用
            GraphUtils.TryAcceptAll(targetInventory, source);
        }

        /// <summary>标记“内容已初始化”，读档时就不会再被 <see cref="EnsureFilled"/> 补满。</summary>
        public static void MarkInitialized(GameItem pack)
        {
            if (pack == null)
            {
                return;
            }
            pack.EnableTag(InitializedTag);
            RefreshValue(pack);
        }

        private static void FillContents(GameInventory innerInventory, CashForm form,
            DenominationInfo denomination, CashQuality quality)
        {
            int amount = ModItemIds.InputsPerPack(form);
            string inputId = ModItemIds.PackInputId(form, denomination, quality);
            for (int index = 0; index < amount; index++)
            {
                GameItem child = DirectoryMaster.Item(inputId);
                if (child == null)
                {
                    break;
                }
                TryPlaceOrReturn(innerInventory, child, form);
            }
        }

        /// <summary>
        /// 往“刚好等于张数”的内容格里放一张散钞：放不下时不能让它凭空消失。
        ///
        /// 内容格是按张数精确切的（不留空格），任何一次放置失败都会让这个包装变少一张 ——
        /// 玩家看到的就是“5 捆凑不够一个盒”。所以失败时退回玩家仓库并记日志，
        /// 宁可多跑一趟去仓库拿，也不静默吃钱。
        /// </summary>
        private static void TryPlaceOrReturn(GameInventory innerInventory, GameItem child, CashForm form)
        {
            if (GraphUtils.TryAcceptAll(innerInventory, child) <= 0)
            {
                return;
            }
            ModEntry.Instance?.Log?.Warning(
                $"打包物内容区放不下 {child.identifier}（{form}），已退回玩家库存");
            GraphUtils.EmporiumTryAdd(child);
        }

        /// <summary>
        /// 旧存档迁移：把打包物内部的嵌套包装（散叠里的散叠、盒里的捆）展开成一张张散钞。
        ///
        /// 为什么要迁移：老版本每一级只装下一级，玩家打开一捆会看到“三叠”而不是十张。
        /// 新版本每种包装都直接装单张，读档时必须把旧结构拆开，否则旧档里的钱还是嵌套的。
        /// 无嵌套时是空操作，所以可以每次读档都跑。
        /// </summary>
        private static void FlattenLegacyContents(GameItem pack, GameInventory innerInventory)
        {
            bool hasLegacy = false;
            foreach (GameItem child in innerInventory.childItems)
            {
                if (IsLegacyPackChild(child))
                {
                    hasLegacy = true;
                    break;
                }
            }
            if (!hasLegacy)
            {
                return;
            }

            // 先数清楚里面到底有哪些单张、各多少张（递归到最底层），
            // 再整片销毁旧壳、按数量重建单张。
            // 为什么不用“边掏边放”：内容格子现在正好等于张数、一个空格都不留，
            // 旧壳自己还占着格子，逐件搬会在中途放不下。
            Dictionary<string, int> noteTally = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (GameItem child in innerInventory.childItems)
            {
                CountNotesRecursively(child, noteTally);
            }

            foreach (GameItem child in new List<GameItem>(innerInventory.childItems))
            {
                // Destroy 会连带销毁旧壳里的嵌套包装与散钞；数量上面已经数过了
                child.Destroy();
            }

            // 内容格子容量 = 这一档应有的张数；异常存档超量时按容量截断，避免静默丢钱
            int capacity = ModItemIds.NotesInside(
                ModItemIds.TryParsePackId(pack.identifier, out CashForm form, out DenominationInfo _,
                    out CashQuality _)
                    ? form
                    : CashForm.Note);
            int spawned = 0;
            foreach (KeyValuePair<string, int> pair in noteTally)
            {
                for (int index = 0; index < pair.Value; index++)
                {
                    if (spawned >= capacity)
                    {
                        ModEntry.Instance?.Log?.Warning(
                            $"打包物 {pack.identifier} 里的散钞超过容量 {capacity}，多出的已跳过");
                        return;
                    }
                    GameItem note = DirectoryMaster.Item(pair.Key);
                    if (note == null)
                    {
                        return;
                    }
                    TryPlaceOrReturn(innerInventory, note,
                        ModItemIds.TryParsePackId(pack.identifier, out CashForm packForm,
                            out DenominationInfo _, out CashQuality _)
                            ? packForm
                            : CashForm.Stack);
                    spawned++;
                }
            }
        }

        /// <summary>递归统计一件物品里包含的单张散钞（本身是单张就算它自己）。</summary>
        private static void CountNotesRecursively(GameItem item, Dictionary<string, int> noteTally)
        {
            if (item == null)
            {
                return;
            }
            if (ModItemIds.IsNoteId(item.identifier))
            {
                int count = item.unitCount > 0 ? item.unitCount : 1;
                noteTally.TryGetValue(item.identifier, out int existing);
                noteTally[item.identifier] = existing + count;
                return;
            }
            GameInventory inner = GetInnerInventory(item);
            if (inner == null)
            {
                return;
            }
            foreach (GameItem child in inner.childItems)
            {
                CountNotesRecursively(child, noteTally);
            }
        }

        /// <summary>“本模组的假钞、但不是单张”= 旧版嵌套包装。</summary>
        private static bool IsLegacyPackChild(GameItem item)
        {
            return item != null
                && item.IsTag(ModItemTags.Cash)
                && !ModItemIds.IsNoteId(item.identifier)
                && GetInnerInventory(item) != null;
        }

        /// <summary>
        /// 递归累加内部散钞的面值。老存档里可能还有嵌套包装，
        /// 中间层的打包物只作为容器向下找散钞，不读取它自己的 unitValue，
        /// 避免盒/提箱溢价被重复计算。
        /// </summary>
        private static int SumNoteValue(GameItem item)
        {
            if (item == null)
            {
                return 0;
            }
            int stackCount = item.unitCount > 0 ? item.unitCount : 1;
            if (ModItemIds.IsNoteId(item.identifier))
            {
                return (int)(item.unitValue * stackCount);
            }

            GameInventory innerInventory = GetInnerInventory(item);
            if (innerInventory == null)
            {
                return 0;
            }
            int total = 0;
            foreach (GameItem child in innerInventory.childItems)
            {
                total += SumNoteValue(child);
            }
            return total;
        }

        /// <summary>
        /// 创建内容区窗口。
        /// 尺寸按“里面有几张单张”算：一行 5 张（10 格宽），行数 = 张数 / 5。
        /// </summary>
        private static (PixelWindow window, GameInventory inventory) CreateInnerWindow(CashForm form)
        {
            GetGridSize(form, out int width, out int height);
            return DirectoryUtils.CreateInventoryWindow(width, height);
        }

        /// <summary>
        /// 内容区尺寸：正好等于“这一档应有的张数”，不预留空行。
        /// 一捆 5 张 = 1 行、一盒 10 张 = 2 行；提箱 50 张用 20×5 格，正好 50 张无需滚动条。
        /// </summary>
        private static void GetGridSize(CashForm form, out int width, out int height)
        {
            if (form == CashForm.Case)
            {
                width = 20;
                height = 5;
                return;
            }
            int notes = Math.Max(1, ModItemIds.NotesInside(form));
            width = NotesPerRow * 2;
            height = (notes + NotesPerRow - 1) / NotesPerRow;
        }
    }
}
