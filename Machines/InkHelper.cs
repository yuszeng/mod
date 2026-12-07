using System;
using System.Collections.Generic;
using MyFirstMod.Content;
using UnityEngine;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 油墨（4 种自定义液体 <c>ink_poor / ink_normal / ink_high / ink_color</c>）的唯一读写入口。
    ///
    /// 为什么是 4 种而不是 1 种：原版瓶子靠“液体颜色”上色（见 BuildLiquidSpriteModifiers），
    /// 一种液体只能对应一种颜色，所以想让四个等级一眼可分，就必须一种等级一种液体。
    /// 罐子等级固定写在物品 ID 上（counterfeit_ink_poor …），液体只负责颜色与毫升数。
    ///
    /// 为什么不直接用 WaterHelper.AddLiquid / RemoveMl：
    /// 那两个函数会刷新水质特性并把 unitValue 改成水的价格，油墨罐会被算成“脏水”，
    /// 原版买水的客人也会来抢。所以这里只读写各液体自己的 <c>CURRENT_PART_INK_*</c> 标签，
    /// 单位与原版液体完全一致（1 mL = 1000），这样将来任何原版系统读到油墨罐时
    /// 拿到的都是标准液体数据，但价格/特性仍由我们自己的物品定义决定。
    ///
    /// 兜底设计：液体注册失败（游戏更新改了 Liquid 结构）时，标签照写不误，
    /// 机器逻辑完全不受影响，只是油墨罐不能再倒进原版容器、扫描器也看不到它。
    /// </summary>
    internal static class InkHelper
    {
        /// <summary>一种油墨液体：标识、液体标签、显示颜色与本地化键。</summary>
        private sealed class InkLiquidDef
        {
            public readonly InkGrade Grade;
            public readonly string LiquidId;
            public readonly string PartTag;
            public readonly string CurrentPartTag;
            public readonly string ColorHex;
            public readonly string DisplayNameKey;

            /// <summary>
            /// 本地化尚未载入时使用的兜底名称。为什么不用 DisplayNameKey：
            /// 注册发生在 OnEnable（主菜单），此时本地化 CSV 还没读进内存，
            /// 直接取本地化会拿到键名，游戏里就会显示成 liquid_ink_poor。
            /// </summary>
            public readonly string FallbackName;

            public InkLiquidDef(InkGrade grade, string liquidId, string colorHex, string displayNameKey,
                string fallbackName)
            {
                Grade = grade;
                LiquidId = liquidId;
                ColorHex = colorHex;
                DisplayNameKey = displayNameKey;
                FallbackName = fallbackName;
                // Liquid.SetIdentifier 是私有方法，按它的格式手写两个标签（PART_X / CURRENT_PART_X）
                string upperId = liquidId.ToUpperInvariant();
                PartTag = "PART_" + upperId;
                CurrentPartTag = "CURRENT_PART_" + upperId;
            }
        }

        /// <summary>
        /// 四级油墨。颜色已按 Liquid.GetColorBase 的分组规则挑过，保证四个等级落在不同的遮罩底色上：
        /// 劣质 → dark（灰）、普通 → blue（深紫）、高级 → red（品红）、变色 → blue（更亮更饱和，与普通区分）。
        /// </summary>
        private static readonly InkLiquidDef[] InkLiquids =
        {
            new InkLiquidDef(InkGrade.Poor,   "ink_poor",   "3d3b38", "liquid_ink_poor",   "劣质油墨"),
            new InkLiquidDef(InkGrade.Normal, "ink_normal", "2f3e4f", "liquid_ink_normal", "普通油墨"),
            new InkLiquidDef(InkGrade.High,   "ink_high",   "6b3644", "liquid_ink_high",   "高级油墨"),
            new InkLiquidDef(InkGrade.Color,  "ink_color",  "34585c", "liquid_ink_color",  "变色油墨")
        };

        /// <summary>容器容量标签（原版液体容器共用）。</summary>
        public const string CapacityTag = "LIQUID_CONTAINER_CAPACITY";

        private const int PartsPerMl = 1000;

        private static bool registrationAttempted;

        /// <summary>
        /// 把 4 种 ink 液体追加进原版两张静态液体表。必须在任何油墨罐被创建之前调用
        /// （ModEntry.OnEnable 里，早于存档加载），否则老存档里已存在的油墨罐读不到液体定义。
        /// </summary>
        public static void EnsureLiquidRegistered(string modId)
        {
            if (registrationAttempted)
            {
                return;
            }
            registrationAttempted = true;

            foreach (InkLiquidDef def in InkLiquids)
            {
                InkLiquidDef captured = def;
                try
                {
                    if (Liquid.LiquidDict != null && Liquid.LiquidDict.ContainsKey(captured.LiquidId))
                    {
                        continue;
                    }

                    Liquid ink = new Liquid();
                    // 这里不读本地化：OnEnable 早于 Localization 载入，
                    // 读到的只会是键名。先用中文兜底，资产载入完成后由 RefreshLiquidNames 换成当前语言。
                    ink.displayName = captured.FallbackName;
                    ink.identifier = captured.LiquidId;
                    ink.part = captured.PartTag;
                    ink.currentPart = captured.CurrentPartTag;
                    ink.color = captured.ColorHex;        // 不带 #
                    ink.canBeRemovedByPurifier = false;   // 净化器不许把油墨当杂质滤掉
                    ink.particleSize = 5;                 // 小颗粒，视觉上更接近墨

                    if (Liquid.Liquids == null)
                    {
                        Liquid.Liquids = new List<Liquid>();
                    }
                    if (Liquid.LiquidDict == null)
                    {
                        Liquid.LiquidDict = new Dictionary<string, Liquid>();
                    }
                    Liquid.Liquids.Add(ink);
                    Liquid.LiquidDict[captured.LiquidId] = ink;
                }
                catch (Exception exception)
                {
                    // 注册失败不影响机器：油墨罐仍然用 CURRENT_PART_INK_* 标签正常计数
                    ModEntry.Instance?.Log?.Warning(
                        "自定义液体 " + captured.LiquidId + " 注册失败，油墨改为纯标签模式: " + exception.Message);
                }
            }
        }

        /// <summary>
        /// 资源（含 Localization CSV）载入完成后调用：把 4 种油墨的显示名换成当前语言。
        /// 注册本身仍在 OnEnable 完成，保证老存档里的油墨罐能正常读到液体定义；
        /// 这里只改 displayName，不重复注册。
        /// </summary>
        public static void RefreshLiquidNames(string modId)
        {
            foreach (InkLiquidDef def in InkLiquids)
            {
                if (Liquid.LiquidDict == null || !Liquid.LiquidDict.TryGetValue(def.LiquidId, out Liquid liquid)
                    || liquid == null)
                {
                    continue;
                }
                string localized = ModHelper.GetLocalized(modId, def.DisplayNameKey);
                // GetLocalized 找不到键时会原样返回键名，这种情况保留中文兜底
                if (!string.IsNullOrEmpty(localized) && localized != def.DisplayNameKey)
                {
                    liquid.displayName = localized;
                }
            }
        }

        /// <summary>
        /// 把物品初始化成“600 mL 油墨罐”：只加液体容器所需的最小标签集合。
        /// 刻意不调用 WaterHelper.InitLiquidContainerItem——它会挂上“可饮用/HYDRATION”特性，
        /// 还会把物品类型改成 WATER。按 MOD_PLAN 6.4 的规则，这两件事都必须避免。
        /// </summary>
        public static void InitCan(GameItem can, int capacityMl)
        {
            can.EnableTag("LIQUID_CONTAINER_TAG");
            can.EnableTag("GRADUATED_CONTAINER_TAG"); // 原版体积条
            can.ModifyTag(CapacityTag, state => state.Enable().SetInt(capacityMl * PartsPerMl));

            // 原版 UI / 存档按“每种液体一条 CURRENT_PART_* 标签”读取，先把它们全部建出来
            List<Liquid> liquids = Liquid.Liquids;
            if (liquids != null)
            {
                foreach (Liquid liquid in liquids)
                {
                    can.ModifyTag(liquid.currentPart, state => state.Enable().SetInt(0));
                }
            }
            // 液体注册失败时 Liquid.Liquids 里没有 ink 液体，这里再补一遍 4 条，
            // 保证标签一定存在（重复 ModifyTag 只是再写一次 0，无副作用）
            foreach (InkLiquidDef def in InkLiquids)
            {
                InkLiquidDef captured = def;
                can.ModifyTag(captured.CurrentPartTag, state => state.Enable().SetInt(0));
            }

            // 液面显示：照搬 WaterHelper.InitLiquidContainerItem 里 isTransparentContainer 的那套回调，
            // 只是手写一份。原版透明瓶的“液体颜色 + 液面高度”不是给物品图标染色，
            // 而是叠加两张遮罩子图：液体本体（用液体颜色 tint）+ 瓶身高光。
            // 走这条路径才能做到“用原版瓶子、只换液体颜色”，不需要任何新美术。
            can.getItemSpriteModifierForItemFunc = BuildLiquidSpriteModifiers;
        }

        /// <summary>
        /// 生成油墨罐的液体叠加层。液面档位与原版一致（MapCapacity：0/10/25/50/75/100），
        /// 颜色由 WaterHelper.GetLiquidContainerColor 从罐内液体算出——罐里只有本档 ink 液体时就是它的 color。
        /// </summary>
        private static List<ItemSpriteModifier> BuildLiquidSpriteModifiers(GameItem can)
        {
            if (can == null)
            {
                return null;
            }
            // 空罐不画液体层，直接显示基础瓶身
            int fillPercent = WaterHelper.GetCurrentCapacity(can);
            if (fillPercent <= 0)
            {
                return null;
            }

            string fillLevel = SpriteHelper.MapCapacity(fillPercent);
            // spritePath 就是物品的基础瓶型（normal / large 等），由 CreateInk 设定
            string bottleSprite = can.spritePath;
            string liquidColor = WaterHelper.GetLiquidContainerColor(can);

            return new List<ItemSpriteModifier>
            {
                // 下层：液体本体。遮罩是瓶型轮廓，乘上液体颜色得到墨色
                new ItemSpriteModifier(
                    RenderHandler.LoadFromAtlas(VanillaItemIds.WaterBottleAtlas,
                        bottleSprite + "_" + Liquid.GetColorBase(liquidColor) + "_" + fillLevel),
                    Vector2.zero, 0, false, 0, false, MetaHelper.HexToColor(liquidColor)),
                // 上层：瓶身高光，纯白不参与染色
                new ItemSpriteModifier(
                    RenderHandler.LoadFromAtlas(VanillaItemIds.WaterBottleAtlas,
                        bottleSprite + "_hl_" + fillLevel),
                    Vector2.zero)
            };
        }

        /// <summary>
        /// 液量变化后重绘叠加层。不能用 SpriteHelper.UpdateWaterContainerSprite：
        /// 它对未知物品 ID 会提前 return（只认原版那几个瓶子的 identifier），根本走不到重绘。
        /// </summary>
        private static void RefreshSprite(GameItem can)
        {
            if (can == null)
            {
                return;
            }
            try
            {
                // 原版瓶子走这条：会按当前液体标签重画液面。模组油墨罐同样适用。
                SpriteHelper.UpdateWaterContainerSprite(can);
            }
            catch
            {
                try
                {
                    if (can is GameItemElement element)
                    {
                        element.HandleInnateModSprite();
                    }
                }
                catch
                {
                    // 贴图刷新失败不能吞掉已经写好的油墨标签
                }
            }
        }

        /// <summary>罐里还有多少毫升油墨（4 种墨相加，混倒过也按总量算）。</summary>
        public static int ReadMl(GameItem can)
        {
            if (can == null)
            {
                return 0;
            }
            int parts = 0;
            foreach (InkLiquidDef def in InkLiquids)
            {
                parts += can.GetTagReadonly(def.CurrentPartTag).GetInt();
            }
            return parts / PartsPerMl;
        }

        /// <summary>
        /// 把罐里的油墨设成指定毫升数（负数按 0 处理，上限由调用方保证）。
        /// 写入的是“这罐对应的那一档”液体：罐子等级由物品 ID 决定，所以先清空 4 条标签再写一条，
        /// 这样玩家把别的墨倒进来之后，机器补墨也不会出现两条标签同时有值。
        /// </summary>
        public static void WriteMl(GameItem can, int milliliters)
        {
            if (can == null)
            {
                return;
            }
            int clamped = milliliters < 0 ? 0 : milliliters;
            foreach (InkLiquidDef def in InkLiquids)
            {
                can.ModifyTag(def.CurrentPartTag, state => state.Enable().SetInt(0));
            }

            InkLiquidDef ownLiquid = ResolveDef(can);
            if (ownLiquid != null && clamped > 0)
            {
                can.ModifyTag(ownLiquid.CurrentPartTag, state => state.Enable().SetInt(clamped * PartsPerMl));
            }

            // 液面档位与颜色都来自罐内液量，改完必须立刻重绘
            RefreshSprite(can);
        }

        /// <summary>按物品 ID 反查这罐油墨的等级（罐子等级固定写在 ID 上）。</summary>
        private static InkLiquidDef ResolveDef(GameItem can)
        {
            InkRecipe recipe = ModItemIds.FindInkRecipe(can.identifier);
            if (recipe == null)
            {
                return null;
            }
            foreach (InkLiquidDef def in InkLiquids)
            {
                if (def.Grade == recipe.Grade)
                {
                    return def;
                }
            }
            return null;
        }

        /// <summary>罐里是否至少还有 <paramref name="milliliters"/> 毫升。</summary>
        public static bool HasEnough(GameItem can, int milliliters)
        {
            return ReadMl(can) >= milliliters;
        }

        /// <summary>
        /// 读出容器里油墨的等级（0=劣质 … 3=变色，-1=没有油墨）。
        ///
        /// 不能只看物品 ID：调墨机改成“把墨灌进玩家自带的液体容器”之后，
        /// 装的容器可能是原版水瓶/水桶，等级只存在于 CURRENT_PART_INK_* 标签里。
        /// 混装多种墨时取最低档（木桶效应），宁可算差也不算好。
        /// </summary>
        public static int ReadGradeLevel(GameItem can)
        {
            if (can == null)
            {
                return -1;
            }
            int lowest = -1;
            foreach (InkLiquidDef def in InkLiquids)
            {
                if (can.GetTagReadonly(def.CurrentPartTag).GetInt() <= 0)
                {
                    continue;
                }
                int level = (int)def.Grade;
                lowest = lowest < 0 ? level : Math.Min(lowest, level);
            }
            if (lowest >= 0)
            {
                return lowest;
            }

            // 兼容旧存档里的“油墨罐物品”：即使标签缺失，物品 ID 也写着等级
            InkRecipe recipe = ModItemIds.FindInkRecipe(can.identifier);
            return recipe == null ? -1 : (int)recipe.Grade;
        }

        /// <summary>
        /// 把指定等级、指定毫升数的油墨灌进一个液体容器（调墨机的产出槽用）。
        /// 只写油墨标签，不碰水质特性；容量由调用方先确认。
        /// </summary>
        public static bool TryAddInk(GameItem container, InkGrade grade, int milliliters)
        {
            if (container == null || milliliters <= 0 || !container.IsTag("LIQUID_CONTAINER_TAG"))
            {
                return false;
            }
            int freeMl = WaterHelper.GetFreeCapacity(container) / PartsPerMl;
            if (freeMl <= 0)
            {
                return false;
            }
            int addMl = Math.Min(milliliters, freeMl);
            InkLiquidDef def = FindDef(grade);
            if (def == null)
            {
                return false;
            }
            // 原版水瓶/水桶可能从未建过油墨标签；不 Enable 就写，读档后液量会丢
            int current = container.GetTagReadonly(def.CurrentPartTag).GetInt();
            container.ModifyTag(def.CurrentPartTag,
                state => state.Enable().SetInt(current + addMl * PartsPerMl));

            // 原版容器默认没有液体叠加回调：挂上后才能看到墨色液面，否则标签写了看起来还是空瓶
            if (container.getItemSpriteModifierForItemFunc == null)
            {
                container.getItemSpriteModifierForItemFunc = BuildLiquidSpriteModifiers;
            }
            RefreshSprite(container);
            return true;
        }

        /// <summary>
        /// 扣掉指定毫升数，够扣才扣（不够时容器保持原样并返回 false）。
        /// 与旧的 WriteMl 不同：这里按各等级的实际存量按比例扣，
        /// 玩家把两种墨混在一个瓶子里时也不会凭空清掉另一种。
        /// </summary>
        public static bool TryConsume(GameItem can, int milliliters)
        {
            int remaining = ReadMl(can);
            if (remaining < milliliters)
            {
                return false;
            }

            int[] parts = new int[InkLiquids.Length];
            for (int index = 0; index < InkLiquids.Length; index++)
            {
                parts[index] = can.GetTagReadonly(InkLiquids[index].CurrentPartTag).GetInt();
            }
            int[] removed = WaterHelper.SplitProportionally(parts, milliliters * PartsPerMl);
            for (int index = 0; index < InkLiquids.Length; index++)
            {
                int left = Math.Max(0, parts[index] - removed[index]);
                InkLiquidDef def = InkLiquids[index];
                can.ModifyTag(def.CurrentPartTag, state => state.Enable().SetInt(left));
            }
            RefreshSprite(can);
            return true;
        }

        /// <summary>按等级取对应的液体定义；没有匹配时返回 null。</summary>
        private static InkLiquidDef FindDef(InkGrade grade)
        {
            foreach (InkLiquidDef def in InkLiquids)
            {
                if (def.Grade == grade)
                {
                    return def;
                }
            }
            return null;
        }
    }
}
