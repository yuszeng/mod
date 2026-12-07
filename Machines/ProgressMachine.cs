using System;
using System.Collections.Generic;
using MyFirstMod.Content;
using MyFirstMod.UI;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 原版风格“每日推进一批”机器的共用引擎（造纸机 / 调墨机 / 印钞机）。
    ///
    /// 完全沿用基因编辑机 <c>MachineDnaManipulator</c> 的工作量模型：
    /// 1. 每日结算只有一个入口 <c>onCycleEndSlotItemFunc</c>，不做任何 Update/每帧轮询，性能开销可忽略；
    /// 2. 一批 = 一个工作量目标（<c>MACHINE_PROGRESS_TARGET_TAG</c>），每天推进
    ///    <c>CURRENT_PROCESSING_SPEED_TAG</c> 点，满了才产出；性能模块由原版
    ///    <c>ModuleHelper.ApplyBasicModuleEffect</c> 自动改速度，质量模块由本类降低工作量；
    /// 3. 断电池不推进也不掉进度：状态停在 STATE_WORKING，换电池后继续；
    /// 4. 开工前同时校验“输入够”和“产出放得下”，宁可多等一天也不产出半批。
    ///
    /// 批次快照（产物 ID / 数量 / 消耗印位）写在机器自己的 tag 上，
    /// 因为中途存档读档时物品会被工厂重建、引擎实例是全新的，内存字段活不过读档。
    /// </summary>
    internal abstract class ProgressMachine
    {
        /// <summary>进度型机器空闲状态：可以开工。</summary>
        protected const string StateReady = "STATE_READY";

        /// <summary>进度型机器加工中状态。</summary>
        protected const string StateWorking = "STATE_WORKING";

        /// <summary>
        /// 本次判定里“还缺哪些输入”的名称（如 刻版 / 纸 / 墨）。
        /// 每次 TryPlanBatch 开始清空，由子类按实际检查顺序补进来，
        /// 状态栏据此只显示真正缺的那几样（而不是把三个输入一股脑列出来）。
        /// </summary>
        protected readonly List<string> missingInputs = new List<string>();

        /// <summary>输入都齐了，但输出区放不下这一批（状态栏单独提示）。</summary>
        protected bool outputBlocked;

        // ---- 批次快照 tag（跟着机器存档走）----
        private const string BatchItemTag = "COUNTERFEIT_BATCH_ITEM_ID_TAG";
        private const string BatchCountTag = "COUNTERFEIT_BATCH_COUNT_TAG";
        private const string BatchUnitsTag = "COUNTERFEIT_BATCH_UNITS_TAG";
        private const string BatchInkTag = "COUNTERFEIT_BATCH_INK_ML_TAG";
        private const string BatchExtraTag = "COUNTERFEIT_BATCH_EXTRA_COUNT_TAG";

        private static readonly Random YieldRng = new Random();

        /// <summary>质量模块对工作量的换算除数，与原版 MACHINE_QUALITY_RATIO_INT 一致（加成 ÷ 2）。</summary>
        private const int QualityRatio = 2;

        protected readonly string ModId;
        protected readonly GameItem Machine;
        protected readonly GameSlotInventory BatterySlot;
        protected readonly GameGridInventory ModuleGrid;

        private readonly FixedWidthMachineryText statusText;

        /// <summary>读档或结算期间屏蔽槽位事件触发的状态刷新，避免扣料中途把 plannedRecipe 清空。</summary>
        private bool suppressStatusRefresh;

        /// <summary>
        /// 读档进行中：此时禁止状态预演。
        /// 预演会临时创建/销毁一个探测物品（见 GridCapacity.CanFit），
        /// 而 SaveManager.DecodeNodes 正在重建物品树，插队创建物品会导致子物品读不回来。
        /// </summary>
        private static bool restoreInProgress;

        /// <summary>读档守卫只注册一次（所有机器共用）。</summary>
        private static bool restoreGuardHooked;

        /// <summary>读档后刷新状态用的委托实例（注销时要拿它做匹配，不能每次新建 lambda）。</summary>
        private readonly Action lateRefresh;

        protected ProgressMachine(string modId, GameItem machine, GameSlotInventory batterySlot,
            GameGridInventory moduleGrid, FixedWidthMachineryText statusText)
        {
            // 先挂读档守卫，再登记读档刷新：确保守卫的“结束读档”回调比刷新更早执行，
            // 否则 OnGameLoadedLate 里刷新时 restoreInProgress 还是 true，状态会被跳过。
            EnsureRestoreGuard();

            ModId = modId;
            Machine = machine;
            BatterySlot = batterySlot;
            ModuleGrid = moduleGrid;
            this.statusText = statusText;

            // 状态预演要造探测物品，必须等读档彻底结束再刷（原因见 MachineStatusRefresh）
            lateRefresh = RefreshStatus;
            MachineStatusRefresh.Register(lateRefresh, () => Machine != null);
        }

        /// <summary>机器被卖掉/销毁后调用，避免静态名单一直持有已销毁对象。</summary>
        public void Detach()
        {
            MachineStatusRefresh.Unregister(lateRefresh);
        }

        /// <summary>是否正在加工（读原版状态标签，不做任何缓存）。</summary>
        protected bool IsWorking => MachineProgressHelper.GetMachineState(Machine) == StateWorking;

        /// <summary>
        /// 加工进度是否已经攒满。只能在加工中判断：
        /// 空闲时目标标签是 0，原版 <c>IsProgressTypeMachineFinished</c> 会误判成“已完成”。
        /// </summary>
        private bool IsProgressFinished =>
            IsWorking && MachineProgressHelper.IsProgressTypeMachineFinished(Machine);

        /// <summary>
        /// 每日结算入口，由 <c>machine.onCycleEndSlotItemFunc</c> 直接调用。
        /// 原料只在从空闲切到加工时扣一次，并锁到这一批交付；增压器沿用原版逻辑（白天推进一夜）。
        /// </summary>
        public void RunCycle()
        {
            suppressStatusRefresh = true;
            try
            {
                RunSinglePass();
            }
            catch (Exception exception)
            {
                // 模板方法里任何异常都不该把整轮昼夜结算带崩，这里兜住并记录
                ModEntry.Instance?.Log?.Error($"{Machine.name} 每日结算异常: {exception}");
            }
            finally
            {
                suppressStatusRefresh = false;
                RefreshStatus();
            }
        }

        private int ProcessingSpeed()
        {
            int speed = Machine.GetTagReadonly(MachineProgressHelper.CURRENT_PROCESSING_SPEED_TAG).GetInt();
            return speed > 0 ? speed : Math.Max(1, ModBalance.SpeedBase);
        }

        /// <summary>空闲时开工并推进一夜；加工中只续进度。</summary>
        private void RunSinglePass()
        {
            string stateName = MachineProgressHelper.GetMachineState(Machine);
            if (stateName == StateReady)
            {
                // 空闲状态若身上还留着旧版/异常残留的快照，先清掉再按正常流程开工扣料
                if (!string.IsNullOrEmpty(BatchItemId))
                {
                    ClearBatchSnapshot();
                }

                // 先判定有没有料、产出放不放得下，再扣电：避免“有电没料”白烧电量
                if (!TryPlanBatch(out int work))
                {
                    return;
                }
                if (!MachineHelper.TryDrawCyclePower(Machine, BatterySlot))
                {
                    return;
                }
                BeginBatch();
                MachineProgressHelper.StartProgressTypeMachine(Machine, work);
                // 开跑前锁模块区：中途抽模块会改变工作量/速度，锁住才能保证这一批的计算自洽
                MachineHelper.LockModuleInv(Machine);
                AdvanceProgress();
            }
            else if (stateName == StateWorking)
            {
                if (IsProgressFinished)
                {
                    // 已攒满但上一夜没交付（输出区被塞满）：只重试交付，不再扣一次电
                    TryDeliver();
                }
                else if (MachineHelper.TryDrawCyclePower(Machine, BatterySlot))
                {
                    AdvanceProgress();
                }
            }
        }

        /// <summary>刷新窗口里的状态文本（开工/产出/读档/输入变化时调用）。</summary>
        public void RefreshStatus()
        {
            if (statusText == null || suppressStatusRefresh || restoreInProgress)
            {
                return;
            }
            try
            {
                statusText.SetText(BuildStatusLine());
            }
            catch (Exception exception)
            {
                // 窗口可能还没挂到 UI 上，状态刷新失败不该影响机器本身
                ModEntry.Instance?.Log?.Warning("刷新机器状态文本失败: " + exception.Message);
            }
        }

        /// <summary>
        /// 读档期间抑制状态预演（槽位事件在读档恢复物品时也会触发，
        /// 不拦住的话会在 DecodeNodes 里创建探测物品）。
        /// </summary>
        private static void EnsureRestoreGuard()
        {
            if (restoreGuardHooked)
            {
                return;
            }
            restoreGuardHooked = true;
            ModHook.OnGameLoadedInit += () => restoreInProgress = true;
            ModHook.OnGameLoadedLate += () => restoreInProgress = false;
        }

        /// <summary>
        /// 把库存的增删/数量变化接到状态刷新上。
        ///
        /// 为什么必须挂：之前状态文本只在读档和每日结算后刷新，
        /// 玩家把料拖进槽位时状态栏还停在上一句“等待水/材料”，
        /// 看起来就像机器根本不识别这些材料 —— 实际只是文案没更新。
        /// 挂上事件后，放料/取料的瞬间状态就会重算。
        /// </summary>
        protected void BindStatusRefresh(params GameInventory[] inventories)
        {
            if (inventories == null)
            {
                return;
            }
            foreach (GameInventory inventory in inventories)
            {
                if (inventory == null)
                {
                    continue;
                }
                // 用 += 而不是 =：模块区等库存可能已经有原版回调，不能把它覆盖掉
                inventory.onSlotAddItemEndFunc += (_, __, ___) => RefreshStatus();
                inventory.onSlotRemoveItemEndFunc += (_, __, ___) => RefreshStatus();
                inventory.onSlotChangeAmountItemFunc += (_, __, ___) => RefreshStatus();
            }
        }

        private void AdvanceProgress()
        {
            MachineProgressHelper.ContinueProgressTypeMachine(Machine);
            // 原版每次推进都会重算模块效果（性能模块改速度、质量模块改加成）
            MachineHelper.OnMachineActioned(Machine, ModuleGrid);
            if (!MachineProgressHelper.IsProgressTypeMachineFinished(Machine))
            {
                return;
            }

            TryDeliver();
        }

        /// <summary>
        /// 交付这一批。产出放不下时保持“加工完成”状态、锁住模块与输入，
        /// 等玩家清空输出区后由下一夜重试——绝不静默丢弃成品。
        /// </summary>
        private void TryDeliver()
        {
            if (!FinishBatch())
            {
                return;
            }
            ClearBatchSnapshot();
            MachineProgressHelper.FinishProgressTypeMachine(Machine);
            MachineHelper.UnlockModuleInv(Machine);
        }

        /// <summary>
        /// 质量模块降低本批工作量（代表校准精度、减少返工），最多降配置里的上限。
        /// 注意质量模块不改成品品质——品质只由纸与墨决定，见 MOD_PLAN 4.3。
        /// </summary>
        protected int ApplyQualityModuleReduction(int baseWork)
        {
            if (baseWork <= 0 || !ModBalance.QualityWorkReductionEnabled)
            {
                return baseWork;
            }
            int bonus = ModuleHelper.GetAjustedQuality(Machine);
            int reduction = Math.Min(bonus, ModBalance.QualityReductionCapPercent);
            if (reduction <= 0)
            {
                return baseWork;
            }
            return Math.Max(1, baseWork * (100 - reduction) / 100);
        }

        /// <summary>
        /// 按当前速度估算这批要几天（给窗口做“预计 N 天”提示用，不影响实际推进）。
        /// </summary>
        protected int EstimateDays(int work)
        {
            int speed = ProcessingSpeed();
            return (work + speed - 1) / speed;
        }

        /// <summary>状态栏用的判定：按当前库存看这一批能不能开工。</summary>
        protected bool PrepareStatusPlan(out int work)
        {
            return TryPlanBatch(out work);
        }

        /// <summary>加工中显示“工作中 x/y”；进度攒满但没交付时提示输出区已满；否则用子类给的“预计产出”文案。</summary>
        protected string WorkingOrReadyLine(string readyLine)
        {
            if (!IsWorking)
            {
                return readyLine;
            }
            if (IsProgressFinished)
            {
                // 成品已经做完，只差输出区腾位置
                return Loc("status_output_full");
            }
            (int current, int target) = MachineProgressHelper.GetProgress(Machine);
            return Loc("status_working", current, target);
        }

        // ---- 批次快照 ----

        /// <summary>开工时调用：把这一批要产出什么、产出多少、吃多少印位写进机器 tag。</summary>
        protected void StoreBatchSnapshot(string itemId, int count, int units)
        {
            StoreBatchSnapshot(itemId, count, units, 0);
        }

        /// <summary>印钞机额外记下这一批要扣的墨。0 表示这台机器不耗墨。</summary>
        protected void StoreBatchSnapshot(string itemId, int count, int units, int inkMl)
        {
            Machine.ModifyTag(BatchItemTag, state => state.Enable().SetString(itemId));
            Machine.ModifyTag(BatchCountTag, state => state.Enable().SetInt(count));
            Machine.ModifyTag(BatchUnitsTag, state => state.Enable().SetInt(units));
            if (inkMl > 0)
            {
                Machine.ModifyTag(BatchInkTag, state => state.Enable().SetInt(inkMl));
            }
            else
            {
                Machine.DisableTag(BatchInkTag);
            }
        }

        /// <summary>本批产出的物品 ID（没有批次时为空串）。</summary>
        protected string BatchItemId => Machine.GetTagReadonly(BatchItemTag).GetString();

        /// <summary>本批产出数量。</summary>
        protected int BatchCount => Machine.GetTagReadonly(BatchCountTag).GetInt();

        /// <summary>本批消耗的纸张印位（印钞机用，其他机器为 0）。</summary>
        protected int BatchUnits => Machine.GetTagReadonly(BatchUnitsTag).GetInt();

        /// <summary>本批要扣的油墨毫升（印钞机；其它机器为 0）。</summary>
        protected int BatchInkMl => Machine.GetTagReadonly(BatchInkTag).GetInt();

        /// <summary>本批额外增产的散钞数（盒/提箱打包模式用）。</summary>
        protected int BatchExtraCount => Machine.GetTagReadonly(BatchExtraTag).GetInt();

        protected void SetBatchExtraCount(int extra)
        {
            if (extra > 0)
            {
                Machine.ModifyTag(BatchExtraTag, state => state.Enable().SetInt(extra));
            }
            else
            {
                Machine.DisableTag(BatchExtraTag);
            }
        }

        /// <summary>
        /// 性能模块带来的额外产出百分比（不增加用料）。
        /// 默认每 80% 性能 = +100% 产出（即多 1 倍）；上限配置为 0 时不封顶。
        /// </summary>
        protected int PerformanceYieldPercent()
        {
            if (!ModBalance.PerformanceYieldEnabled)
            {
                return 0;
            }
            int perf = Machine.GetTagReadonly("TOTAL_PERCENTAGE_PERFORMANCE_BONUS_INT").GetInt();
            if (perf <= 0)
            {
                return 0;
            }
            int step = Math.Max(1, ModBalance.PerformancePerBonusPercent);
            int pct = perf * 100 / step;
            int cap = ModBalance.PerformanceYieldCapPercent;
            return cap > 0 ? Math.Min(pct, cap) : pct;
        }

        /// <summary>
        /// 按增产百分比掷骰最终产出件数：整倍部分保底多出，余数作为概率再多出 1 件。
        /// </summary>
        protected static int RollYieldCount(int baseCount, int extraPercent)
        {
            if (baseCount <= 0 || extraPercent <= 0)
            {
                return baseCount;
            }
            int totalPct = baseCount * extraPercent;
            int guaranteed = totalPct / 100;
            int remainder = totalPct % 100;
            int extra = guaranteed + (remainder > 0 && YieldRng.Next(100) < remainder ? 1 : 0);
            return baseCount + extra;
        }

        private void ClearBatchSnapshot()
        {
            Machine.DisableTag(BatchItemTag);
            Machine.DisableTag(BatchCountTag);
            Machine.DisableTag(BatchUnitsTag);
            Machine.DisableTag(BatchInkTag);
            Machine.DisableTag(BatchExtraTag);
        }

        /// <summary>本模组的本地化短名，避免业务代码里到处写 ModHelper.GetLocalized(modId, ...)。</summary>
        protected string Loc(string key, params object[] args)
        {
            return ModHelper.GetLocalized(ModId, key, args);
        }

        /// <summary>记录“还缺这一样输入”，参数是面板标签的本地化键（mech_label_*）。</summary>
        protected void MarkMissing(string labelKey)
        {
            missingInputs.Add(Loc(labelKey));
        }

        /// <summary>
        /// 记录一条已经拼好的“缺什么”说明（水质不够、锭纯度不够、具体材料差几份之类）。
        /// 这类提示要带数值或物品名，没法只用一个标签键表达，所以单独留一个入口。
        /// </summary>
        protected void MarkMissingText(string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                missingInputs.Add(text);
            }
        }

        /// <summary>
        /// 空闲时的等待提示：只列出真正缺的输入；输入齐了但成品放不下时单独提示。
        /// 每次都按当前库存重新算，所以玩家放进/拿走一件东西，状态栏文案会立刻跟着变。
        /// </summary>
        protected string WaitingLine()
        {
            if (outputBlocked)
            {
                return Loc("status_waiting_output");
            }
            // 理论上不应该走到“什么都不缺却不开工”，兜底给一句通用提示
            if (missingInputs.Count == 0)
            {
                return Loc("status_waiting_inputs", Loc("mech_label_status"));
            }
            return Loc("status_waiting_inputs", string.Join(" / ", missingInputs));
        }

        /// <summary>
        /// 判定这批能不能开工，并给出扣掉质量减免后的工作量。要求无副作用（状态刷新也会调用它）。
        /// </summary>
        /// <param name="work">本批工作量；返回 false 时无意义。</param>
        protected abstract bool TryPlanBatch(out int work);

        /// <summary>扣材料 / 锁定输入物品（只在 TryPlanBatch 返回 true 后调用）。</summary>
        protected abstract void BeginBatch();

        /// <summary>
        /// 产出一批（读取批次快照）。返回 false 表示输出区放不下、本夜交付失败：
        /// 基类会保留批次快照与锁定状态，下一夜再试。
        /// </summary>
        protected abstract bool FinishBatch();

        /// <summary>窗口状态栏文案。</summary>
        protected abstract string BuildStatusLine();
    }
}
