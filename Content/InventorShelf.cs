using System;
using System.Collections.Generic;

namespace MyFirstMod.Content
{
    /// <summary>
    /// 博士（Dr. Jackson）货架：把本模组的 4 台机器、一本指南和各面额刻版（含限定刻版）摆到柜台出售。
    ///
    /// 上架规则：
    /// 1. 机器与指南：玩家未拥有时必定上架；
    /// 2. 刻版（含限定）：按较高概率随机出现（普通 80%、限定 50%，至少保底一块未买过的），
    ///    且一旦买过（记入存档 ModData）就不再出现；
    /// 3. 机器与刻版要先在王尔德那边买下「解锁地下印钞」才会出售（指南书不进此门槛）。
    ///
    /// 挂 Early 而不是 Late：柜台格子有限（14×21），原版随机库存有几十件，
    /// 放不下时 AddDirectSellingItemToTable 会直接销毁那件物品。我们的商品先占位，
    /// 让原版随机库存去承担溢出风险。
    /// </summary>
    internal static class InventorShelf
    {
        private const string LimitedPlateSuffix = "limited";

        /// <summary>普通刻版每次进店出现概率（0~100）。</summary>
        private const int RegularPlateChance = 80;

        /// <summary>限定刻版每次进店出现概率（0~100）。</summary>
        private const int LimitedPlateChance = 1;

        /// <summary>记录“买过这一块刻版”的 ModData 键前缀。</summary>
        private const string PlateBoughtKeyPrefix = "plate_bought_";

        private static readonly string[] FixedStockIds = BuildFixedStockIds();
        private static readonly string[] PlateStockIds = BuildPlateStockIds();
        private static readonly string LimitedPlateId = ModItemIds.PlateId(LimitedPlateSuffix);
        private static readonly Random Rng = new Random();

        /// <summary>
        /// ModHook.OnPlaceInventorInventoryItemEarly 的回调。
        /// 参数是游戏已经收集好的“玩家当前拥有的物品”，直接拿来判重，避免再全库扫描一遍。
        /// </summary>
        private const int MaxOwnedPlatesPerType = 5;

        public static void PlaceStock(List<GameItem> playerOwnedItems)
        {
            if (playerOwnedItems == null || PlayerStore.Instance == null)
            {
                return;
            }

            // 只在买下「解锁地下印钞」之后才上架机器与刻版：没解锁时柜台保持空白，
            // 玩家得先去王尔德那里花钱打开路子（这是本模组的入行门槛）。
            bool shopUnlocked = WildeNetwork.IsShopUnlocked();

            // 按实例去重后统计每种物品数量（多格物品在列表中可能出现多次）
            HashSet<GameItem> seenItems = new HashSet<GameItem>();
            HashSet<string> ownedIds = new HashSet<string>();
            Dictionary<string, int> ownedCounts = new Dictionary<string, int>();
            foreach (GameItem item in playerOwnedItems)
            {
                if (item == null || !seenItems.Add(item))
                {
                    continue;
                }
                ownedIds.Add(item.identifier);
                ownedCounts.TryGetValue(item.identifier, out int count);
                ownedCounts[item.identifier] = count + 1;
            }

            foreach (string stockId in FixedStockIds)
            {
                if (!shopUnlocked && stockId != ModItemIds.Guide)
                {
                    // 没解锁就只留指南书，其余先不上架
                    continue;
                }
                if (ownedIds.Contains(stockId) || PlayerStore.Instance.IsPlayerOwnThisItem(stockId))
                {
                    continue;
                }

                TryPlaceOnShelf(stockId);
            }

            if (!shopUnlocked)
            {
                return;
            }

            List<string> availablePlates = new List<string>();
            foreach (string plateId in PlateStockIds)
            {
                // 每种刻版最多持有 5 个；未达上限时允许继续刷新补货
                ownedCounts.TryGetValue(plateId, out int ownedCount);
                if (ownedCount >= MaxOwnedPlatesPerType)
                {
                    continue;
                }
                availablePlates.Add(plateId);
            }

            if (availablePlates.Count == 0)
            {
                return;
            }

            int placedCount = 0;
            foreach (string plateId in availablePlates)
            {
                int chance = plateId == LimitedPlateId ? LimitedPlateChance : RegularPlateChance;
                if (Rng.Next(100) < chance)
                {
                    TryPlaceOnShelf(plateId);
                    placedCount++;
                }
            }

            // 保底：还有未达上限的普通刻版但本趟全没随到时，随机上架其中一块（限定刻版只按 1% 走，不进保底）
            if (placedCount == 0)
            {
                List<string> regularAvailable = availablePlates.FindAll(id => id != LimitedPlateId);
                if (regularAvailable.Count > 0)
                {
                    string fallback = regularAvailable[Rng.Next(regularAvailable.Count)];
                    TryPlaceOnShelf(fallback);
                }
            }
        }

        /// <summary>标记某块刻版已经买过，后续博士商店不再刷新它。</summary>
        public static void MarkPlateBought(string plateId)
        {
            if (string.IsNullOrEmpty(plateId))
            {
                return;
            }
            string modId = ModEntry.Instance?.Manifest?.ID;
            if (string.IsNullOrEmpty(modId))
            {
                return;
            }
            ModHelper.SetModDataInt(modId, PlateBoughtKeyPrefix + plateId, 1);
        }

        private static bool IsPlateBought(string plateId)
        {
            string modId = ModEntry.Instance?.Manifest?.ID;
            if (string.IsNullOrEmpty(modId))
            {
                return false;
            }
            return ModHelper.GetModDataInt(modId, PlateBoughtKeyPrefix + plateId) > 0;
        }

        /// <summary>
        /// 上架一件商品，并且保证“放不下也不会凭空消失”。
        /// </summary>
        private static void TryPlaceOnShelf(string stockId)
        {
            GameItem shelfItem = DirectoryMaster.Item(stockId);
            if (shelfItem == null)
            {
                ModEntry.Instance?.Log?.Warning($"目录里找不到 {stockId}，未上架");
                return;
            }

            // 刻版被玩家买进背包/机器的瞬间就记下“已买过”，就算当场用完或卖掉也不会再刷
            if (shelfItem.IsTag(ModItemTags.Plate))
            {
                string boughtId = stockId;
                shelfItem.onSlotAddItemFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(
                    shelfItem.onSlotAddItemFunc,
                    new Action<GameItem, GameInventory, SlotMarker>((item, _, __) =>
                    {
                        if (item != null && GeneralHelper.IsItemOwned(item))
                        {
                            MarkPlateBought(boughtId);
                        }
                    }));
            }

            GameGridInventory frontCounter = EmporiumEntry.Instance?.frontInvinvElement;
            bool hasRoom = frontCounter != null && frontCounter.TryFindOneValidInventorySlot(shelfItem) != null;
            if (!hasRoom)
            {
                // 退回主仓库：不丢东西，也不占用人手摆放的位置
                GraphUtils.EmporiumTryAdd(shelfItem);
                ModEntry.Instance?.Log?.Warning($"博士柜台放不下 {stockId}，已退回仓库，下次进店再上架");
                return;
            }

            PlayerStore.Instance.AddDirectSellingItemToTable(shelfItem);
        }

        private static string[] BuildFixedStockIds()
        {
            List<string> ids = new List<string>();
            foreach (MachineInfo machine in ModItemIds.Machines)
            {
                ids.Add(machine.Id);
            }
            // 指南书：玩家买一本就够，同样按“已拥有”判重（书在物品栏里永远算拥有）
            ids.Add(ModItemIds.Guide);
            return ids.ToArray();
        }

        private static string[] BuildPlateStockIds()
        {
            List<string> ids = new List<string>();
            foreach (DenominationInfo denomination in ModItemIds.Denominations)
            {
                ids.Add(denomination.PlateId);
            }
            return ids.ToArray();
        }
    }
}
