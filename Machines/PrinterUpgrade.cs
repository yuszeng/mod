using System;
using HarmonyLib;
using MyFirstMod.Content;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 印钞机电子元件拖拽升级：
    /// 直接通过 Harmony 拦截 GameItem.MayTarget / CanTarget / OnTarget，
    /// 无论电子元件是新生成的还是旧存档里已有的，拖到印钞机上都能 100% 生效。
    /// </summary>
    internal static class PrinterUpgrade
    {
        public const string TagLevel = "counterfeit_printer_upgrade_level";
        public const string TagPoints = "counterfeit_printer_upgrade_points";
        public const string TagAutoPackEnabled = "counterfeit_printer_autopack_enabled";
        /// <summary>自动打包档位：0 捆、1 盒、2 提箱。不能超过当前等级允许的最高档。</summary>
        public const string TagAutoPackForm = "counterfeit_printer_autopack_form";

        public const int MaxLevel = 3;
        // 每级点数：2 / 3 / 4。三级合计 9 个普通元件，避免原来的 4+10+20 把元件吃光。
        private static readonly int[] LevelRequirements = { 2, 3, 4 };

        /// <summary>升级写入 tag 之后通知印钞机刷新状态栏。引擎实例不在这里，由 MoneyPrinter 订阅。</summary>
        public static event Action<GameItem> Upgraded;

        private static bool patched;

        public static void TryInstallPatch()
        {
            if (patched)
            {
                return;
            }
            try
            {
                var harmony = new Harmony("com.myfirstmod.printerupgrade");
                var mayMethod = AccessTools.Method(typeof(GameItem), "MayTarget", new[] { typeof(GameItem) });
                var canMethod = AccessTools.Method(typeof(GameItem), "CanTarget", new[] { typeof(GameItem) });
                var onMethod = AccessTools.Method(typeof(GameItem), "Target", new[] { typeof(GameItem) });

                if (mayMethod != null)
                {
                    harmony.Patch(mayMethod, postfix: new HarmonyMethod(typeof(PrinterUpgrade), nameof(MayTargetPostfix)));
                }
                if (canMethod != null)
                {
                    harmony.Patch(canMethod, postfix: new HarmonyMethod(typeof(PrinterUpgrade), nameof(CanTargetPostfix)));
                }
                if (onMethod != null)
                {
                    harmony.Patch(onMethod, prefix: new HarmonyMethod(typeof(PrinterUpgrade), nameof(OnTargetPrefix)));
                }

                var electronic = AccessTools.Method(typeof(MaterialDirectory), "Electronic");
                var wire = AccessTools.Method(typeof(MaterialDirectory), "Wire");
                if (electronic != null)
                {
                    harmony.Patch(electronic, postfix: new HarmonyMethod(typeof(PrinterUpgrade), nameof(OnUpgradePart)));
                }
                if (wire != null)
                {
                    harmony.Patch(wire, postfix: new HarmonyMethod(typeof(PrinterUpgrade), nameof(OnUpgradePart)));
                }
                ModEntry.Instance?.Log?.Log("PrinterUpgrade GameItem target patches installed.");
                patched = true;
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("PrinterUpgrade patch failed: " + ex.Message);
            }
        }

        private static void OnUpgradePart(ref GameItem __result)
        {
            AttachUpgradeCallbacks(__result, 1);
        }

        private static void AttachUpgradeCallbacks(GameItem partItem, int points)
        {
            if (partItem == null)
            {
                return;
            }
            Func<GameItem, GameItem, bool> mayFunc = (src, target) => true;
            partItem.mayThisTargetItemFunc = (Func<GameItem, GameItem, bool>)Delegate.Combine(partItem.mayThisTargetItemFunc, mayFunc);
            Func<GameItem, GameItem, bool> canFunc = (src, target) => !IsMoneyPrinter(target) || GetLevel(target) < MaxLevel;
            partItem.canThisTargetItemFunc = (Func<GameItem, GameItem, bool>)Delegate.Combine(partItem.canThisTargetItemFunc, canFunc);
            Action<GameItem, GameItem> onFunc = (src, target) =>
            {
                if (IsMoneyPrinter(target) && GetLevel(target) < MaxLevel && TryAddUpgradePoint(target, points))
                {
                    StartingPerkContent.ConsumeUpgradeMaterial(src);
                }
            };
            partItem.onThisTargetItemFunc = (Action<GameItem, GameItem>)Delegate.Combine(partItem.onThisTargetItemFunc, onFunc);
        }

        private static int GetPartPoints(GameItem item)
        {
            if (item == null) return 0;
            string id = item.identifier;
            if (string.IsNullOrEmpty(id)) return 0;
            if (id == "common_electronic" || id.EndsWith(":common_electronic") ||
                id == "wire" || id.EndsWith(":wire"))
                return 1;
            return 0;
        }

        // 参数名必须是 targetItem：Harmony 按名字注入，写成 target 时目标永远是 null，补丁不会生效。
        // 容器拓展（pawnshop_upgrade_expansion）的 GameItemMayTargetPatch 用的就是这个名字。
        private static void MayTargetPostfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            if (!__result && GetPartPoints(__instance) > 0 && IsMoneyPrinter(targetItem))
            {
                __result = true;
            }
        }

        private static void CanTargetPostfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            if (!__result && GetPartPoints(__instance) > 0 && IsMoneyPrinter(targetItem))
            {
                __result = GetLevel(targetItem) < MaxLevel;
            }
        }

        private static bool OnTargetPrefix(GameItem __instance, GameItem targetItem)
        {
            int pts = GetPartPoints(__instance);
            if (pts > 0 && IsMoneyPrinter(targetItem) && GetLevel(targetItem) < MaxLevel)
            {
                if (TryAddUpgradePoint(targetItem, pts))
                {
                    // 坑 #43：不能在这里 Destroy。EndDrag 收尾还会 Validate 拖拽物，提前销毁会把升级中断。
                    // 从原库存摘出来即可，EndDrag 看到没落进任何格子会自己销毁。
                    if (__instance.parentInventory != null)
                    {
                        __instance.parentInventory.Expel(__instance);
                    }
                    try
                    {
                        // ratchet 的类型是 AudioSource，工程没有引用 Audio 模块，所以整段用反射。
                        object player = EmporiumAudioPlayer.Instance;
                        object ratchet = player?.GetType().GetField("ratchet")?.GetValue(player);
                        ratchet?.GetType().GetMethod("Play", Type.EmptyTypes)?.Invoke(ratchet, null);
                    }
                    catch
                    {
                    }
                    Upgraded?.Invoke(targetItem);
                }
                return false;
            }
            return true;
        }

        public static bool IsMoneyPrinter(GameItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.identifier))
            {
                return false;
            }
            return item.identifier == ModItemIds.Printer || item.identifier.EndsWith(":" + ModItemIds.Printer);
        }

        public static int GetLevel(GameItem machine)
        {
            if (machine == null) return 0;
            return Math.Clamp(machine.GetTagReadonly(TagLevel).GetInt(), 0, MaxLevel);
        }

        public static int GetPoints(GameItem machine)
        {
            if (machine == null) return 0;
            return Math.Max(0, machine.GetTagReadonly(TagPoints).GetInt());
        }

        public static int GetRequiredPointsForNextLevel(int currentLevel)
        {
            if (currentLevel < 0 || currentLevel >= MaxLevel) return 0;
            return LevelRequirements[currentLevel];
        }

        public static bool IsAutoPackEnabled(GameItem machine)
        {
            if (machine == null) return true;
            return machine.GetTagReadonly(TagAutoPackEnabled).GetInt() != 0;
        }

        public static bool TryAddUpgradePoint(GameItem machine, int addPoints)
        {
            int lv = GetLevel(machine);
            if (lv >= MaxLevel) return false;

            int pts = GetPoints(machine) + addPoints;
            int req = GetRequiredPointsForNextLevel(lv);

            while (lv < MaxLevel && pts >= req)
            {
                pts -= req;
                lv++;
                req = GetRequiredPointsForNextLevel(lv);
            }

            if (lv >= MaxLevel)
            {
                pts = 0;
            }

            machine.ModifyTag(TagLevel, state => state.Enable().SetInt(lv));
            machine.ModifyTag(TagPoints, state => state.Enable().SetInt(pts));
            if (!machine.IsTag(TagAutoPackEnabled))
            {
                machine.ModifyTag(TagAutoPackEnabled, state => state.Enable().SetInt(1));
            }
            return true;
        }

        public static string GetStatusLine(GameItem machine)
        {
            int lv = GetLevel(machine);
            if (lv == 0)
            {
                int pts = GetPoints(machine);
                return pts > 0 ? $"自动打包: Lv0 ({pts}/{LevelRequirements[0]})" : "自动打包: 未升级 (拖入电子元件)";
            }
            if (lv >= MaxLevel)
            {
                return "自动打包: Lv3 (已满级)";
            }
            return $"自动打包: Lv{lv} ({GetPoints(machine)}/{GetRequiredPointsForNextLevel(lv)})";
        }
    }
}
