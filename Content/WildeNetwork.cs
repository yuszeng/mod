using System;

namespace MyFirstMod.Content
{
    /// <summary>
    /// 王尔德（Wilde）人脉面板里的两个模组项目。
    ///
    /// 注册时机：必须等 PlayerStore 已经存在（读档开始后 / 新游戏开始后）再调用 <see cref="Register"/>，
    /// 详见该方法注释；注册后旧存档会被 NetworkUpgrade.AddMissingAfterLoad 自动补进清单。
    ///
    /// 通缉值刻意做成模组自有数值（存进 PlayerStore.ModData），
    /// 不去硬改原版的通缉/安检系统，风险最低。
    /// </summary>
    internal static class WildeNetwork
    {
        /// <summary>“解锁地下印钞”：买下之后博士的柜台才开始卖本模组的机器与刻版。</summary>
        public const string ShopUpgradeId = "counterfeit_unlock_press";

        /// <summary>“地下印钞中间人”：解锁后进入客户池（Phase 3 接入维克托本体）。</summary>
        public const string VictorUpgradeId = "counterfeit_victor_contact";

        /// <summary>通缉值（0~100）在模组存档数据里的键。</summary>
        private const string WantedKey = "wanted_level";

        /// <summary>维克托是否已解锁的标记（留给人脉面板/来访逻辑读取）。</summary>
        private const string VictorUnlockedKey = "victor_unlocked";

        /// <summary>
        /// 卡片分组键。原版按 <c>tab + subtitle</c> 把升级项合并成一张卡，
        /// 卡头取**第一格**的 subtitleProvider。
        /// 所以这里必须用模组自己的键：如果沿用 "People"，我们的两格会被并进原版的
        /// PEOPLE 卡里，卡头仍然是 "PEOPLE"（第一格是原版升级），看起来就是“标题不对”。
        /// 用独立键 → 单独一张卡，卡头由 subtitleLabel（"地下印钞"）决定。
        /// </summary>
        private const string CardSubtitle = "UndergroundMint";

        /// <summary>是否已经注册过（同一次运行里只需注册一次）。</summary>
        private static bool registered;

        /// <summary>
        /// 注册两张人脉卡片。
        ///
        /// **调用时机极其重要**：绝对不能在 OnEnable（主菜单）里调用。
        /// <c>ModHelper.AddNetworkUpgrade</c> 内部会访问 <c>PlayerStore.Instance</c>，
        /// 而该属性在实例为空时会直接 <c>new PlayerStore()</c>；主菜单阶段场景还没建起来，
        /// 构造过程必然空引用 —— 异常会冒到 ModLoader，把整个模组标记为 Init failed 并禁用，
        /// 表现就是“所有贴图全变成问号”。所以只能在存档加载后/新游戏开始后调用。
        /// </summary>
        public static void Register(string modId)
        {
            if (registered)
            {
                return;
            }
            try
            {
                RegisterUpgrades(modId);
                registered = true;
                ModEntry.Instance?.Log?.Log("王尔德人脉项目已注册：" + ShopUpgradeId + " / " + VictorUpgradeId);
            }
            catch (Exception exception)
            {
                // 人脉卡片只是加分项：注册失败也不能影响物品、机器与贴图
                ModEntry.Instance?.Log?.Error("注册王尔德人脉项目失败: " + exception);
            }
        }

        private static void RegisterUpgrades(string modId)
        {
            // 卡片一：解锁地下印钞（入行门槛）。买下后 InventorShelf 才会把机器与刻版摆上博士柜台。
            ModHelper.AddNetworkUpgrade(
                modId,
                ShopUpgradeId,
                ModBalance.ShopUnlockCost,
                CardSubtitle,
                () => ModHelper.GetLocalized(modId, "network_upgrade_shop_title"),
                () => ModHelper.GetLocalized(modId, "network_upgrade_shop_desc"),
                onUnlock: () => GrantStarterMachinesIfMissing(modId),
                tab: null,
                // 贴图键支持 "modId:spriteKey" 写法（CustomUIManager.GetSprite 会走 GetModSprite），
                // 所以直接用项目里已经生成好的职业解锁图标（印钞机 + 钞票）
                iconKey: ModIcon(modId, "skill_counterfeiter"),
                prerequisites: null,
                cooldownDays: 0,
                subtitleLabel: () => ModHelper.GetLocalized(modId, "network_upgrade_group_title"),
                alreadyBought: null,
                recommended: true);

            // 卡片二：维克托收购渠道。必须先解锁印钞作坊，逻辑上才说得通。
            ModHelper.AddNetworkUpgrade(
                modId,
                VictorUpgradeId,
                ModBalance.VictorUnlockCost,
                // subtitle 只是分组用的内部键（原版用 "Store" / "People" 这类固定英文），
                // 卡片上方真正显示的名字必须走 subtitleLabel —— 否则界面上会直接印出 "PEOPLE"。
                CardSubtitle,
                () => ModHelper.GetLocalized(modId, "network_upgrade_victor_title"),
                () => ModHelper.GetLocalized(modId, "network_upgrade_victor_desc"),
                onUnlock: () => SetVictorUnlockedMarker(modId),
                tab: null,
                // 中间人卡片用“灰手套 + 一捆钞票”的收购图标（victor_buy_cash），
                // 比维克托头像更能说明“他是来收假钞的”
                iconKey: ModIcon(modId, "victor_buy_cash"),
                prerequisites: new[] { ShopUpgradeId },
                cooldownDays: 0,
                subtitleLabel: () => ModHelper.GetLocalized(modId, "network_upgrade_group_title"),
                alreadyBought: null,
                recommended: false);
        }

        /// <summary>
        /// 模组贴图键：原版 <c>CustomUIManager.GetSprite</c> 支持 "modId:spriteKey" 形式，
        /// 会转去 <c>GetModSprite</c> 读 Textures/Items 下同名 PNG。
        /// 这样人脉卡片也能用项目里已经生成好的美术，而不必塞进原版图集。
        /// </summary>
        private static string ModIcon(string modId, string spriteKey)
        {
            return modId + ":" + spriteKey;
        }

        /// <summary>
        /// 地下印钞作坊是否已解锁（博士柜台是否该卖本模组的机器与刻版）。
        /// PlayerStore 还没就绪时一律按“未解锁”处理，避免主菜单阶段误判。
        /// </summary>
        public static bool IsShopUnlocked()
        {
            return ModHelper.IsNetworkUpgradeUnlocked(ShopUpgradeId);
        }

        // ---- 通缉值读写（Phase 3 的维克托收购、柜台安检都可以复用）----

        public static int GetWanted(string modId)
        {
            int value = ModHelper.GetModDataInt(modId, WantedKey);
            return Math.Clamp(value, 0, 100);
        }

        public static void SetWanted(string modId, int value)
        {
            ModHelper.SetModDataInt(modId, WantedKey, Math.Clamp(value, 0, 100));
        }

        public static void AddWanted(string modId, int amount)
        {
            SetWanted(modId, GetWanted(modId) + amount);
        }

        private static void ReduceWanted(string modId, int amount)
        {
            AddWanted(modId, -Math.Abs(amount));
        }

        /// <summary>解锁维克托时打一个标记：将来接入来访逻辑时直接读它。</summary>
        private static void SetVictorUnlockedMarker(string modId)
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data != null)
                {
                    data[VictorUnlockedKey] = "1";
                }
                MyFirstMod.Npc.Victor.EnsureRegistered(modId);
            }
            catch
            {
            }
        }

        private static void GrantStarterMachinesIfMissing(string modId)
        {
            try
            {
                string[] machineIds =
                {
                    ModItemIds.PaperMaker,
                    ModItemIds.InkMixer,
                    ModItemIds.Printer,
                    ModItemIds.Packer,
                    "counterfeit_guide"
                };
                foreach (string stockId in machineIds)
                {
                    if (PlayerStore.Instance != null && PlayerStore.Instance.IsPlayerOwnThisItem(stockId))
                    {
                        continue;
                    }
                    GameItem item = DirectoryMaster.Item(stockId);
                    if (item != null)
                    {
                        GraphUtils.EmporiumTryAdd(item);
                    }
                }
                ModEntry.Instance?.Log?.Log("Granted starter machines on shop unlock.");
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("GrantStarterMachinesIfMissing failed: " + ex.Message);
            }
        }

        /// <summary>维克托是否已通过人脉解锁。</summary>
        public static bool IsVictorUnlocked(string modId)
        {
            return ModHelper.GetModDataInt(modId, VictorUnlockedKey) > 0;
        }
    }
}
