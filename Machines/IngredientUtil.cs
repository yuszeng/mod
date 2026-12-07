using System;
using System.Collections.Generic;
using MyFirstMod.Content;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 配方材料的“够不够 / 扣多少”工具。
    /// 造纸机与调墨机共用：配方表里的 <see cref="IngredientNeed"/> 允许一条需求写多个候选 ID
    /// （例如 nutrifruit 或 meal_cap），所以不能只按单个 ID 计数。
    /// </summary>
    internal static class IngredientUtil
    {
        /// <summary>
        /// 只收中等或大号大小的梦帽菇与韧棉纤维，小号和食用菇一概不认。
        /// 它们在游戏里共用同一个 identifier，必须看 spritePath 区分尺寸。
        /// </summary>
        public static bool IsMediumPlantProduct(GameItem item)
        {
            if (item == null)
            {
                return false;
            }
            if (item.identifier == VanillaItemIds.DreamCap)
            {
                return item.spritePath == "dream_cap" || item.spritePath == "dream_cap_l";
            }
            if (item.identifier == VanillaItemIds.KottonFiber)
            {
                return item.spritePath == "kotton_plant" || item.spritePath == "kotton_plant_l";
            }
            return true;
        }

        /// <summary>
        /// 统计库存内每种物品的可用数量。
        /// 注意必须累加 <c>unitCount</c>：水培作物是堆叠物品，一格里可能躺着 5 个。
        /// </summary>
        public static Dictionary<string, int> CountAvailable(List<GameItem> items)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            if (items == null)
            {
                return counts;
            }
            foreach (GameItem item in items)
            {
                if (item == null || !IsMediumPlantProduct(item))
                {
                    continue;
                }
                int amount = item.unitCount > 0 ? item.unitCount : 1; // 防御 unitCount 为 0 的异常物品
                counts.TryGetValue(item.identifier, out int existing);
                counts[item.identifier] = existing + amount;
            }
            return counts;
        }

        /// <summary>按 <see cref="CountAvailable"/> 的结果判断配方材料是否齐备。</summary>
        public static bool HasAll(Dictionary<string, int> available, IngredientNeed[] needs)
        {
            if (needs == null || needs.Length == 0)
            {
                return true;
            }
            foreach (IngredientNeed need in needs)
            {
                int amount = CountForNeed(available, need);
                if (amount < need.Count)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 按配方扣除材料。只在 <see cref="HasAll"/> 通过之后调用，
        /// 因此这里不再做“够不够”的回滚，扣不到的部分直接忽略（属于逻辑错误，不该发生）。
        /// </summary>
        public static void Consume(List<GameItem> items, IngredientNeed[] needs)
        {
            if (items == null || needs == null)
            {
                return;
            }
            // childItems 是活列表：Destroy 会把它改掉。先拷一份，再按副本下标扣，避免扣到一半抛异常
            List<GameItem> pending = new List<GameItem>(items);
            foreach (IngredientNeed need in needs)
            {
                int remaining = need.Count;
                for (int index = pending.Count - 1; index >= 0 && remaining > 0; index--)
                {
                    GameItem item = pending[index];
                    if (item == null || !Contains(need.ItemIds, item.identifier) || !IsMediumPlantProduct(item))
                    {
                        continue;
                    }
                    int stack = item.unitCount > 0 ? item.unitCount : 1;
                    if (stack <= remaining)
                    {
                        remaining -= stack;
                        item.Destroy();
                        pending.RemoveAt(index);
                    }
                    else
                    {
                        // 整叠用不完：从叠里拿走需要的数量，剩下的留给下一批
                        // 用原版 SetUnitCount 而不是直改字段，它会顺带刷新数量显示与价值
                        item.SetUnitCount(stack - remaining);
                        remaining = 0;
                    }
                }
            }
        }

        /// <summary>
        /// 只吃掉 1 个单位：可堆叠物品（如金属锭）从叠里减一，最后一个才销毁。
        /// 机器“一块锭出一罐墨”必须按这个语义扣，直接 Destroy 会把整叠一起吞掉。
        /// </summary>
        public static void ConsumeSingle(GameItem item)
        {
            if (item == null)
            {
                return;
            }
            int stack = item.unitCount > 0 ? item.unitCount : 1;
            if (stack > 1)
            {
                item.SetUnitCount(stack - 1);
                return;
            }
            item.Destroy();
        }

        /// <summary>
        /// 按“物品 ID + 数量”扣除库存（打包机用）。
        /// <paramref name="items"/> 必须是 childItems 的快照副本；扣除过程中会被就地删减，
        /// 但不会影响真实库存顺序，因此调用方可以放心传进来。
        /// </summary>
        public static void ConsumeCount(List<GameItem> items, string itemId, int count)
        {
            if (items == null || count <= 0 || string.IsNullOrEmpty(itemId))
            {
                return;
            }
            int remaining = count;
            for (int index = items.Count - 1; index >= 0 && remaining > 0; index--)
            {
                GameItem item = items[index];
                if (item == null || item.identifier != itemId)
                {
                    continue;
                }
                int stack = item.unitCount > 0 ? item.unitCount : 1;
                if (stack <= remaining)
                {
                    remaining -= stack;
                    item.Destroy();
                    items.RemoveAt(index);
                }
                else
                {
                    // 整叠用不完：只减需要的数量，剩下的留给下一次打包
                    item.SetUnitCount(stack - remaining);
                    remaining = 0;
                }
            }
        }

        /// <summary>
        /// 列出配方里还缺哪些材料，供状态栏说明“为什么做不了更高一档”。
        /// 一条需求写多个候选 ID 时（如果实或菌菇），把候选名字用 / 连起来显示。
        /// </summary>
        public static List<string> DescribeMissing(Dictionary<string, int> available, IngredientNeed[] needs)
        {
            List<string> missing = new List<string>();
            if (needs == null)
            {
                return missing;
            }
            foreach (IngredientNeed need in needs)
            {
                if (CountForNeed(available, need) >= need.Count)
                {
                    continue;
                }
                missing.Add(DescribeNeed(need));
            }
            return missing;
        }

        /// <summary>
        /// 一条材料需求的人类可读名字：候选 ID 取显示名（多个用 / 连接），
        /// 数量大于 1 时补上“×N”——玩家才知道是“纤维不够”还是“只放了一份”。
        /// 机器说明里的配方摘要也复用这个方法，保证两边写法一致。
        /// </summary>
        internal static string DescribeNeed(IngredientNeed need)
        {
            return DescribeNeed(need, GeneralHelper.GetDisplayNameFromID);
        }

        /// <summary>
        /// 同上，但名字解析交给调用方。
        /// 配方摘要是在“物品注册阶段”生成文字的，那时不能调 GetDisplayNameFromID
        /// （它会真的造一个物品实例、还会碰 PlayerStore），所以要走纯本地化的解析器。
        /// </summary>
        internal static string DescribeNeed(IngredientNeed need, Func<string, string> resolveName)
        {
            if (need == null)
            {
                return string.Empty;
            }
            List<string> names = new List<string>();
            foreach (string itemId in need.ItemIds)
            {
                string name = resolveName == null ? itemId : resolveName(itemId);
                if (!string.IsNullOrEmpty(name) && !names.Contains(name))
                {
                    names.Add(name);
                }
            }
            string label = names.Count == 0 ? string.Join("/", need.ItemIds) : string.Join("/", names);
            return need.Count > 1 ? label + " ×" + need.Count : label;
        }

        internal static int CountForNeed(Dictionary<string, int> available, IngredientNeed need)
        {
            int total = 0;
            foreach (string itemId in need.ItemIds)
            {
                if (available.TryGetValue(itemId, out int amount))
                {
                    total += amount;
                }
            }
            return total;
        }

        private static bool Contains(string[] itemIds, string itemId)
        {
            foreach (string candidate in itemIds)
            {
                if (candidate == itemId)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
