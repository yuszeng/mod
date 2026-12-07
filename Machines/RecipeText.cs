using System;
using System.Collections.Generic;
using System.Text;
using MyFirstMod.Content;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 把“配方表 + 配置数值”翻译成给玩家看的说明文字。
    ///
    /// 为什么要生成而不是写死在本地化里：配方数量已经全部搬进 config，
    /// 玩家把纤维从 2 改成 5 之后，写死的说明立刻就会骗人。
    /// 机器描述、便签、状态栏都从这里取文字，永远和实际配方一致。
    /// </summary>
    internal static class RecipeText
    {
        /// <summary>造纸机配方摘要（每档一行，带份数、水质要求与耗水）。</summary>
        public static string Paper(string modId)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Loc(modId, "recipe_header_paper", ModBalance.PaperWaterMl));
            foreach (PaperRecipe recipe in ModItemIds.PaperRecipes)
            {
                builder.Append('\n').Append(Loc(modId, "recipe_line_paper",
                    ItemName(modId, recipe.PaperId),
                    DescribeMaterials(modId, recipe.Materials),
                    DescribeWater(modId, recipe.MinWaterPurity)));
            }
            return builder.ToString();
        }

        /// <summary>调墨机配方摘要（每档一行，带份数、水质与金属锭纯度门槛）。</summary>
        public static string Ink(string modId)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Loc(modId, "recipe_header_ink",
                ModBalance.InkCanCapacityMl, ModBalance.InkWaterMl));
            foreach (InkRecipe recipe in ModItemIds.InkRecipes)
            {
                builder.Append('\n').Append(Loc(modId, "recipe_line_ink",
                    ItemName(modId, recipe.InkId),
                    DescribeMaterials(modId, recipe.Materials),
                    PurityName(modId, recipe.MinIngotPurityLevel),
                    DescribeWater(modId, recipe.MinWaterPurity)));
            }
            return builder.ToString();
        }

        /// <summary>印钞机配方摘要：按面额列出纸张与油墨消耗（50 / 100 / 500 / 限定 800），避免和便签用法重复。</summary>
        public static string Printer(string modId)
        {
            int smallCount = ModBalance.SheetUses / Math.Max(1, ModBalance.NoteUnitsSmall);
            int largeCount = ModBalance.SheetUses / Math.Max(1, ModBalance.NoteUnitsLarge);
            StringBuilder builder = new StringBuilder();
            builder.Append(Loc(modId, "recipe_header_print"));
            builder.Append('\n').Append(Loc(modId, "recipe_line_print_paper_quality", smallCount, largeCount));
            builder.Append('\n').Append(Loc(modId, "recipe_line_print_small",
                ModBalance.SheetsForBatch(ModItemIds.Denominations[0]),
                ModBalance.InkMlPerNote(ModItemIds.Denominations[0]),
                ModBalance.SheetsForBatch(ModItemIds.Denominations[1]),
                ModBalance.InkMlPerNote(ModItemIds.Denominations[1])));
            builder.Append('\n').Append(Loc(modId, "recipe_line_print_large",
                ModBalance.SheetsForBatch(ModItemIds.Denominations[2]),
                ModBalance.InkMlPerNote(ModItemIds.Denominations[2]),
                ModBalance.SheetsForBatch(ModItemIds.Denominations[3]),
                ModBalance.InkMlPerNote(ModItemIds.Denominations[3])));
            builder.Append('\n').Append(Loc(modId, "recipe_line_print_quality"));
            builder.Append('\n').Append(Loc(modId, "recipe_line_print_autopack",
                ModItemIds.NotesInside(CashForm.Bundle),
                ModItemIds.NotesInside(CashForm.Box),
                ModItemIds.NotesInside(CashForm.Case)));
            return builder.ToString();
        }

        /// <summary>打包机配方摘要：每一档要几张散钞（打包链张数也由 ModItemIds 统一定义）。</summary>
        public static string Packer(string modId)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Loc(modId, "recipe_header_pack"));
            foreach (CashForm form in ModItemIds.PackForms)
            {
                builder.Append('\n').Append(Loc(modId, "recipe_line_pack",
                    PackFormName(modId, form),
                    ModItemIds.NotesInside(form)));
            }
            return builder.ToString();
        }

        /// <summary>打包档位的显示名（散叠 / 捆 / 盒 / 提箱）。</summary>
        public static string PackFormName(string modId, CashForm form)
        {
            return Loc(modId, PackFormLabelKey(form));
        }

        private static string PackFormLabelKey(CashForm form)
        {
            switch (form)
            {
                case CashForm.Stack: return "pack_target_stack";
                case CashForm.Bundle: return "pack_target_bundle";
                case CashForm.Box: return "pack_target_box";
                default: return "pack_target_case";
            }
        }

        /// <summary>
        /// 物品显示名，**不创建物品实例**：
        /// 模组自己的物品走模组本地化（item_&lt;短ID&gt;_name），
        /// 原版物品走游戏自带的 Item 表（原版也是同样的 key 规则）。
        ///
        /// 为什么不用 GeneralHelper.GetDisplayNameFromID：它会 DirectoryMaster.Item(id) 造一个实例，
        /// 而机器描述是在物品注册阶段就生成的，那时 PlayerStore / 物品树还没准备好。
        /// </summary>
        internal static string ItemName(string modId, string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return itemId;
            }
            try
            {
                if (itemId.StartsWith(ModItemIds.Prefix, StringComparison.Ordinal))
                {
                    return Loc(modId, "item_" + itemId.Substring(ModItemIds.Prefix.Length) + "_name");
                }
                string key = "item_" + itemId + "_name";
                string name = LocHelper.GetLocalizedItem(key);
                // 查不到时原版会原样返回 key：这时宁可显示 ID，也别把 key 印到说明里
                return string.IsNullOrEmpty(name) || name == key ? itemId : name;
            }
            catch (Exception)
            {
                // 本地化表还没就绪时退回 ID，宁可难看也不让机器造不出来
                return itemId;
            }
        }

        /// <summary>把一组材料需求拼成“韧棉纤维 ×2 + 稀有金属矿石 ×1”。</summary>
        private static string DescribeMaterials(string modId, IngredientNeed[] needs)
        {
            if (needs == null || needs.Length == 0)
            {
                return "-";
            }
            List<string> parts = new List<string>();
            foreach (IngredientNeed need in needs)
            {
                string text = IngredientUtil.DescribeNeed(need, itemId => ItemName(modId, itemId));
                if (!string.IsNullOrEmpty(text))
                {
                    parts.Add(text);
                }
            }
            return string.Join(" + ", parts);
        }

        /// <summary>水质要求：0 表示不限，其余按百分比显示（内部量纲是 0~10000）。</summary>
        private static string DescribeWater(string modId, int minWaterPurity)
        {
            return minWaterPurity <= 0
                ? Loc(modId, "recipe_water_any")
                : Loc(modId, "recipe_water_min", minWaterPurity / 100);
        }

        /// <summary>
        /// 金属锭纯度等级名。原版只有英文字面量（"Fair Purity"），
        /// 这里按等级号走模组本地化，中文界面才不会突然冒英文。
        /// 调墨机的状态提示（“金属锭需 ≥高”）也要用它，所以开放给同程序集。
        /// </summary>
        internal static string PurityName(string modId, int level)
        {
            return Loc(modId, "ingot_purity_" + level);
        }

        private static string Loc(string modId, string key, params object[] args)
        {
            return ModHelper.GetLocalized(modId, key, args);
        }
    }
}
