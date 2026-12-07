using MyFirstMod.Content;
using MyFirstMod.Machines;
using MyFirstMod.Npc;
using MyFirstMod.UI;

namespace MyFirstMod
{
    /// <summary>
    /// Mod 入口类：加载器会查找实现 IMod 的类，应用程序集中的 [HarmonyPatch]，
    /// 然后依次调用 Init 与 OnEnable（此时游戏处于主菜单，存档尚未加载）。
    /// </summary>
    public class ModEntry : IMod
    {
        public static ModEntry Instance { get; private set; }
        public ModManifest Manifest { get; private set; }
        public ModLog Log { get; private set; }

        public void Init(ModManifest manifest)
        {
            Instance = this;
            Manifest = manifest;
            Log = new ModLog(manifest);

            // 配置项必须在这里定义：Define 返回时已应用玩家保存的值。
            // 标签是延迟求值的函数，所以此时调用是安全的（资源要 OnEnable 之后才就绪）。
            ModBalance.Define(manifest);

            Log.Log($"{manifest.Name} v{manifest.ModVersion} loaded.");
        }

        public void OnEnable()
        {
            // 自定义液体 ink 必须在任何油墨罐被创建前注册（此时是主菜单，早于存档加载）
            InkHelper.EnsureLiquidRegistered(Manifest.ID);

            // 物品目录初始化时注册全部物品（工厂函数在真正创建物品时才运行）
            ModHook.OnModItemDirectoryInit += RegisterItems;

            // 指南书由原版 PaperBookRegistry 注册，晚于我们的订阅；
            // 这里挂读档事件去外层包装它的工厂，把物品形状固定成 2×3
            GuideShapeFix.Hook();

            // 本地化 CSV 载入完成后把油墨的显示名换成当前语言
            // （注册液体发生在 OnEnable，那时本地化还没读进来，只能先中文兜底）
            ModHook.OnModAssetsLoaded += OnModAssetsLoaded;

            // 博士货架上架机器与刻版（常驻、每样一台；见 Content/InventorShelf.cs）
            ModHook.OnPlaceInventorInventoryItemEarly += InventorShelf.PlaceStock;

            // 王尔德人脉卡片**不能**在 OnEnable 注册：AddNetworkUpgrade 会访问 PlayerStore.Instance，
            // 主菜单阶段构造 PlayerStore 会抛空引用，从而让整个模组初始化失败被禁用。
            // 也不要用 OnGameLoadedInit —— 那时存档还没反序列化，注册的卡片会被随后的读档覆盖；
            // 按官方经验库（坑 #18）用 OnGameLoadedNormal：PlayerStore 已经读好、物品树还没重建。
            ModHook.OnGameLoadedNormal += RegisterWildeNetwork;
            ModHook.OnNewGameStarted += OnNewGameStarted;

            // 给原生配置面板的滑条补数字输入框（手动挂载，失败也不影响模组其它功能）
            ConfigNumberFieldPatch.TryInstall();

            // 印钞机电子元件拖拽升级补丁
            PrinterUpgrade.TryInstallPatch();

            Log.Log("Enabled.");
        }

        public void OnDisable()
        {
            // 与 OnEnable 的订阅一一对应地注销，避免场景重载后重复执行
            ModHook.OnModItemDirectoryInit -= RegisterItems;
            ModHook.OnModAssetsLoaded -= OnModAssetsLoaded;
            ModHook.OnPlaceInventorInventoryItemEarly -= InventorShelf.PlaceStock;
            ModHook.OnGameLoadedNormal -= RegisterWildeNetwork;
            ModHook.OnNewGameStarted -= OnNewGameStarted;
            GuideShapeFix.Unhook();
            // 机器引擎的“读档完成后刷新状态”也是静态事件，同样要注销
            MachineStatusRefresh.Shutdown();
            // 打包物的“读档后补内容”同样挂在静态事件上
            PackContentsHelper.Shutdown();
            Victor.Shutdown();
            ConfigNumberFieldPatch.Uninstall();

            Log.Log("Disabled.");
        }

        private void RegisterItems(ModItemDirectory directory)
        {
            ModItems.Register(directory, Manifest.ID);
            // 缓存目录实例：指南书的工厂要等 PaperBookRegistry 之后才注册，届时用它替换
            GuideShapeFix.OnDirectoryInit(directory);
        }

        private void OnModAssetsLoaded(LoadedMod loadedMod)
        {
            // 只处理自己的模组：事件是所有模组共用的一条广播
            if (loadedMod == null || loadedMod.Manifest?.ID != Manifest.ID)
            {
                return;
            }
            InkHelper.RefreshLiquidNames(Manifest.ID);
        }

        /// <summary>存档读好后注册人脉卡片（此时 PlayerStore 已读好、物品树还没重建）。</summary>
        private void RegisterWildeNetwork()
        {
            WildeNetwork.Register(Manifest.ID);
            Victor.EnsureRegistered(Manifest.ID);
        }

        /// <summary>开新档时同样补注册，否则新游戏的存档里不会有这两张卡片。</summary>
        private void OnNewGameStarted(string scenarioId)
        {
            WildeNetwork.Register(Manifest.ID);
            Victor.EnsureRegistered(Manifest.ID);
        }
    }
}
