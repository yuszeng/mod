using System;

namespace MyFirstMod.Content
{
    /// <summary>
    /// 把指南书物品的形状固定为 2×3 格。
    ///
    /// 为什么要单独修：书籍物品不是我们在 ModItems 里注册的，而是原版
    /// PaperBookRegistry 读 Books/*.json 后自动生成的；它的形状由 SetSpriteAndShapeFromMod
    /// 按贴图 alpha 采样得出。当前贴图是 32×32（美术之后会换成 32×48），
    /// 采样结果只有 2×2，在背包里比原版图鉴矮一截。这里在工厂外层包一层，
    /// 物品创建后显式覆盖形状——贴图还没换也能先拿到 2×3 的占格。
    ///
    /// 为什么不直接在 OnModItemDirectoryInit 里 Set：
    /// 书籍注册来自 ModLoader.LoadModAssets，晚于我们 OnEnable 的订阅，
    /// 事件触发时我们排在它前面，那时 guide 还没注册。所以改挂读档早期事件再替换工厂。
    /// </summary>
    internal static class GuideShapeFix
    {
        private const int Width = 2;
        private const int Height = 3;

        private static ModItemDirectory cachedDirectory;
        private static bool hooked;

        /// <summary>物品目录初始化时缓存实例，后面替换工厂要用。</summary>
        public static void OnDirectoryInit(ModItemDirectory directory)
        {
            cachedDirectory = directory;
        }

        public static void Hook()
        {
            if (hooked)
            {
                return;
            }
            hooked = true;
            // 读档早期替换工厂：此时书籍工厂已由 PaperBookRegistry 注册完毕
            ModHook.OnGameLoadedEarly += WrapFactory;
            // 读档晚期兜底：存档里已经建好的旧物品也要修一次
            ModHook.OnGameLoadedLate += FixLoadedItems;
        }

        public static void Unhook()
        {
            if (!hooked)
            {
                return;
            }
            hooked = false;
            ModHook.OnGameLoadedEarly -= WrapFactory;
            ModHook.OnGameLoadedLate -= FixLoadedItems;
        }

        /// <summary>用 Set 覆盖工厂（Add 遇到同 ID 会忽略，只有 Set 会替换）。</summary>
        private static void WrapFactory()
        {
            ModItemDirectory directory = cachedDirectory;
            if (directory == null)
            {
                return;
            }
            if (!directory.factoryDictionary.TryGetValue(ModItemIds.Guide, out Func<GameItem> original))
            {
                // 书籍资源还没加载（理论上不会）：保持原工厂，读档晚期仍会兜底修形状
                return;
            }
            directory.Set(ModItemIds.Guide, () =>
            {
                GameItem item = original();
                ApplyShape(item);
                return item;
            });
        }

        private static void ApplyShape(GameItem item)
        {
            if (item == null)
            {
                return;
            }
            if (item.modifiedShape != null
                && item.modifiedShape.width == Width
                && item.modifiedShape.height == Height)
            {
                return;
            }
            item.SetShape(new GridShapeBuilder(Width, Height).SetDataFill(1).Build());
        }

        private static void FixLoadedItems()
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null)
            {
                return;
            }
            foreach (GameItem item in store.FindAllItem())
            {
                if (item != null && item.identifier == ModItemIds.Guide)
                {
                    ApplyShape(item);
                }
            }
        }
    }
}
