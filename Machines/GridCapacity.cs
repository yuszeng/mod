using System.Collections.Generic;
using MyFirstMod.Content;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 网格库存的“还能不能塞下这一批”判定。
    ///
    /// 为什么不直接用 GraphUtils.EmporiumTryAdd：那个函数在输出区放不下时会
    /// 继续往柜台各处塞，甚至最后直接销毁物品。机器必须“放不下就不开工”，
    /// 所以这里用两级校验：
    /// 1. 空余格数（面积）快速筛掉明显放不下的情况，不打洞、不创建物品；
    /// 2. 面积够时再按物品真实掩码贪心摆 count 次，能摆下才算放得下。
    ///    贪心可能比人工摆放更保守（极端 L 形缺口会判为放不下），但方向是安全的：
    ///    最差只是机器多等一天，绝不会产出溢出被销毁的物品。
    /// </summary>
    internal static class GridCapacity
    {
        /// <summary>统计网格里还剩多少个空单元格（形状外的格子不算）。与原版 HasFreeCell 同算法。</summary>
        public static int CountFreeCells(GameGridInventory grid)
        {
            GridShape shape = grid?.inventoryShape;
            if (shape == null)
            {
                return 0;
            }
            // childItems 每次访问都会新建列表，先取一次快照，避免在双层循环里反复分配
            List<GameItem> items = grid.childItems;
            int freeCells = 0;
            for (int y = 0; y < shape.height; y++)
            {
                for (int x = 0; x < shape.width; x++)
                {
                    // 原版约定：0 = 可用格，非 0 = 形状外/不可用
                    if (shape.Get(x, y) != 0)
                    {
                        continue;
                    }
                    bool occupied = false;
                    foreach (GameItem item in items)
                    {
                        // 物品形状里 1 = 占用（与原版 GameGridInventory.HasFreeCell 完全一致）
                        if (item.modifiedShape.Intersects(x, y))
                        {
                            occupied = true;
                            break;
                        }
                    }
                    if (!occupied)
                    {
                        freeCells++;
                    }
                }
            }
            return freeCells;
        }

        /// <summary>
        /// 输出区能否放下 <paramref name="count"/> 个 <paramref name="itemId"/>。
        /// <paramref name="cellsPerItem"/> 是单个物品占的格数（贴图像素 ÷ 16 的格数），
        /// 只用于面积预筛；最终判定以物品真实掩码为准。
        /// </summary>
        public static bool CanFit(GameGridInventory grid, string itemId, int count, int cellsPerItem)
        {
            if (grid == null || count <= 0 || string.IsNullOrEmpty(itemId) || cellsPerItem <= 0)
            {
                return false;
            }
            if (CountFreeCells(grid) < count * cellsPerItem)
            {
                return false;
            }

            GameItem probe = DirectoryMaster.Item(itemId);
            if (probe?.modifiedShape == null)
            {
                probe?.Destroy();
                return false;
            }
            try
            {
                GridShape gridShape = grid.inventoryShape;
                int width = gridShape.width;
                int height = gridShape.height;
                bool[] occupied = BuildOccupiedCells(grid, gridShape, width, height);
                for (int placed = 0; placed < count; placed++)
                {
                    if (!TryPlaceOne(occupied, width, height, probe.modifiedShape))
                    {
                        return false;
                    }
                }
                return true;
            }
            finally
            {
                // 探测用的临时物品不能留在内存里（销毁未入格的物品是空操作，不会影响库存）
                probe.Destroy();
            }
        }

        /// <summary>
        /// 输出区放得下才生成并放入物品，放不下返回 false 且一个物品都不生成。
        /// 加工完成的那一夜必须先走这里：原版 <c>GraphUtils.EmporiumTryAdd</c> 在网格塞满时
        /// 会直接销毁物品，等于把玩家等了几天的成品凭空吞掉。
        /// </summary>
        public static bool TrySpawn(GameGridInventory grid, string itemId, int count, int cellsPerItem)
        {
            if (!CanFit(grid, itemId, count, cellsPerItem))
            {
                return false;
            }
            return SpawnUnchecked(grid, itemId, count);
        }

        /// <summary>
        /// 直接生成并放入输出区，不再做容量预检。调用方必须自己已经确认放得下
        /// （例如先用 <see cref="CanFit"/> 在扣耗材之前拦一次，避免“扣了料却放不下”）。
        /// </summary>
        public static bool SpawnUnchecked(GameGridInventory grid, string itemId, int count)
        {
            if (grid == null || string.IsNullOrEmpty(itemId) || count <= 0)
            {
                return false;
            }
            for (int index = 0; index < count; index++)
            {
                GameItem spawned = DirectoryMaster.Item(itemId);
                if (spawned == null)
                {
                    return false;
                }
                // DirectoryMaster 创建物品后会销毁“新建时就带的子物品”，
                // 打包物的内在散钞/下一级包装需要在这里补回来（内部会按 tag 防止重复填充）
                PackContentsHelper.EnsureFilled(spawned);
                // 只往自己的输出区放，不走“背包 → 后仓 → 货架 → 前台”的溢出链
                GraphUtils.TryAcceptAll(grid, spawned);
                if (spawned.parentInventory == null)
                {
                    // 兜底：正常不会走到这里（调用方已预检容量）。
                    // 万一真的没放进去，宁可退到溢出链也不让物品漂浮存活
                    GraphUtils.EmporiumTryAdd(spawned);
                }
            }
            return true;
        }

        /// <summary>
        /// 生成网格占用表：true = 该格已被“形状外”或已有物品占据。
        /// 尺寸固定为 width × height，后续贪心摆放直接在这张表上打标记，不碰真实库存。
        /// </summary>
        private static bool[] BuildOccupiedCells(GameGridInventory grid, GridShape gridShape,
            int width, int height)
        {
            bool[] occupied = new bool[width * height];
            List<GameItem> items = grid.childItems;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isOccupied = gridShape.Get(x, y) != 0;
                    if (!isOccupied)
                    {
                        foreach (GameItem item in items)
                        {
                            if (item.modifiedShape.Intersects(x, y))
                            {
                                isOccupied = true;
                                break;
                            }
                        }
                    }
                    occupied[y * width + x] = isOccupied;
                }
            }
            return occupied;
        }

        /// <summary>
        /// 在占用表上按“从上到下、从左到右”的顺序摆一个物品；
        /// 找到位置就顺手把它的格子标成占用，返回 true。物品掩码用 GetLocal 读取，
        /// 这样不受探针物品自身摆放位置/朝向的影响。
        /// </summary>
        private static bool TryPlaceOne(bool[] occupied, int width, int height, GridShape itemShape)
        {
            int itemWidth = itemShape.width;
            int itemHeight = itemShape.height;
            if (itemWidth <= 0 || itemHeight <= 0)
            {
                return false;
            }

            for (int offsetY = 0; offsetY + itemHeight <= height; offsetY++)
            {
                for (int offsetX = 0; offsetX + itemWidth <= width; offsetX++)
                {
                    if (!FitsAt(occupied, width, itemShape, offsetX, offsetY, itemWidth, itemHeight))
                    {
                        continue;
                    }
                    MarkPlaced(occupied, width, itemShape, offsetX, offsetY, itemWidth, itemHeight);
                    return true;
                }
            }
            return false;
        }

        /// <summary>物品掩码能否完整放在 (offsetX, offsetY)，只检查实心格。</summary>
        private static bool FitsAt(bool[] occupied, int width, GridShape itemShape,
            int offsetX, int offsetY, int itemWidth, int itemHeight)
        {
            for (int localY = 0; localY < itemHeight; localY++)
            {
                for (int localX = 0; localX < itemWidth; localX++)
                {
                    // 0 = 掩码空白，不占格，直接跳过
                    if (itemShape.GetLocal(localX, localY) == 0)
                    {
                        continue;
                    }
                    if (occupied[(offsetY + localY) * width + offsetX + localX])
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>把已确认放下的物品格子标成占用。</summary>
        private static void MarkPlaced(bool[] occupied, int width, GridShape itemShape,
            int offsetX, int offsetY, int itemWidth, int itemHeight)
        {
            for (int localY = 0; localY < itemHeight; localY++)
            {
                for (int localX = 0; localX < itemWidth; localX++)
                {
                    if (itemShape.GetLocal(localX, localY) != 0)
                    {
                        occupied[(offsetY + localY) * width + offsetX + localX] = true;
                    }
                }
            }
        }
    }
}
