using System;

namespace MyFirstMod.Content
{
    /// <summary>
    /// 全模组唯一的数值入口：所有可调数值都在 Init 里通过原生 ModConfig 定义，
    /// 业务代码只读这里的属性，不出现魔法数字。
    /// 注意：属性每次读 ConfigEntry.Value，不要缓存到字段，
    /// 否则玩家在游戏内改配置后必须重进存档才生效。
    /// </summary>
    public static class ModBalance
    {
        private const string SectionWork = "工作量";
        private const string SectionInput = "耗材";
        private const string SectionPrice = "价格";
        private const string SectionMachine = "机器与升级";
        private const string SectionRisk = "风险";
        private const string SectionRecipe = "配方材料数量";

        private static string modId;

        // ---- 工作量 ----
        private static ConfigEntry<int> speedBase;
        private static ConfigEntry<int> performanceRatio;
        private static ConfigEntry<bool> qualityWorkReduction;
        private static ConfigEntry<int> qualityReductionCap;
        private static ConfigEntry<bool> performanceYieldEnabled;
        private static ConfigEntry<int> performancePerBonusPercent;
        private static ConfigEntry<int> performanceYieldCapPercent;
        private static ConfigEntry<int> workPaperRough;
        private static ConfigEntry<int> workPaperSecurity;
        private static ConfigEntry<int> workPaperPolymer;
        private static ConfigEntry<int> workInkPoor;
        private static ConfigEntry<int> workInkNormal;
        private static ConfigEntry<int> workInkHigh;
        private static ConfigEntry<int> workInkColor;
        private static ConfigEntry<int> workPrintPoor;
        private static ConfigEntry<int> workPrintNormal;
        private static ConfigEntry<int> workPrintHigh;
        private static ConfigEntry<int> workPrintTop;

        // ---- 耗材 ----
        private static ConfigEntry<int> paperWaterMl;
        private static ConfigEntry<int> inkWaterMl;
        private static ConfigEntry<int> inkCanMl;
        private static ConfigEntry<int> inkSmallNoteMl;
        private static ConfigEntry<int> inkLargeNoteMl;
        private static ConfigEntry<int> sheetsDenom50;
        private static ConfigEntry<int> sheetsDenom100;
        private static ConfigEntry<int> sheetsDenom500;
        private static ConfigEntry<int> sheetsDenomLimited;
        private static ConfigEntry<int> inkDenom50Ml;
        private static ConfigEntry<int> inkDenom100Ml;
        private static ConfigEntry<int> inkDenom500Ml;
        private static ConfigEntry<int> inkDenomLimitedMl;
        private static ConfigEntry<int> sheetUses;
        private static ConfigEntry<int> plateUses50;
        private static ConfigEntry<int> plateUses100;
        private static ConfigEntry<int> plateUses500;
        private static ConfigEntry<int> limitedPlateUses;
        private static ConfigEntry<int> unitsSmall;
        private static ConfigEntry<int> unitsLarge;

        // ---- 价格（unitValue 在物品创建时写死，改完需要重启）----
        private static ConfigEntry<int> discountPoor;
        private static ConfigEntry<int> discountNormal;
        private static ConfigEntry<int> discountHigh;
        private static ConfigEntry<int> discountTop;
        private static ConfigEntry<int> boxBonus;
        private static ConfigEntry<int> caseBonus;

        // ---- 机器与升级 ----
        private static ConfigEntry<int> powerPaper;
        private static ConfigEntry<int> powerInk;
        private static ConfigEntry<int> powerPrinter;
        private static ConfigEntry<int> upgradePoints1;
        private static ConfigEntry<int> upgradePoints2;
        private static ConfigEntry<int> upgradePoints3;
        private static ConfigEntry<int> upgradePower1;
        private static ConfigEntry<int> upgradePower2;
        private static ConfigEntry<int> upgradePower3;
        private static ConfigEntry<int> upgradePointsCommon;
        private static ConfigEntry<int> upgradePointsRare;
        private static ConfigEntry<int> shopUnlockCost;

        // ---- 风险 ----
        private static ConfigEntry<int> victorUnlockCost;
        private static ConfigEntry<int> victorBuyRate;
        private static ConfigEntry<int> victorBaseBudget;
        private static ConfigEntry<int> victorBudgetGrowthPerVisit;
        private static ConfigEntry<int> victorBudgetGrowthSalePercent;
        private static ConfigEntry<int> wantedPerNote;
        private static ConfigEntry<int> wantedWarn;
        private static ConfigEntry<int> wantedStop;
        private static ConfigEntry<int> limitedDropRate;

        // ---- 配方材料数量（配方表在首次使用时构建，改完需要重启）----
        private static ConfigEntry<int> paperRoughFiber;
        private static ConfigEntry<int> paperSecurityFiber;
        private static ConfigEntry<int> paperPolymerFiber;
        private static ConfigEntry<int> inkPoorColorant;
        private static ConfigEntry<int> inkNormalColorant;
        private static ConfigEntry<int> inkHighColorant;
        private static ConfigEntry<int> inkColorColorant;

        /// <summary>
        /// 必须在 ModEntry.Init 里调用一次：Define 返回时已带出玩家保存的值。
        /// </summary>
        public static void Define(ModManifest manifest)
        {
            modId = manifest.ID;
            ModConfig config = ModHelper.GetConfig(modId);

            // ---- 工作量 ----
            speedBase = DefineInt(config, "work.speed_base", 10, 1, 100, SectionWork);
            performanceRatio = DefineInt(config, "work.performance_ratio", 2, 1, 10, SectionWork);
            qualityWorkReduction = DefineBool(config, "work.quality_work_reduction", true, SectionWork);
            qualityReductionCap = DefineInt(config, "work.quality_reduction_cap", 40, 0, 90, SectionWork);
            // 性能增产：每 80% 性能加成 = +100% 额外产出（仅造纸机与调墨机生效，0 = 无上限）
            performanceYieldEnabled = DefineBool(config, "work.performance_yield_enabled", true, SectionWork);
            performancePerBonusPercent = DefineInt(config, "work.performance_per_bonus_v2", 80, 10, 500, SectionWork);
            performanceYieldCapPercent = DefineInt(config, "work.performance_yield_cap_pct_v2", 0, 0, 10000, SectionWork);
            workPaperRough = DefineInt(config, "work.paper_rough", 15, 5, 400, SectionWork);
            workPaperSecurity = DefineInt(config, "work.paper_security", 30, 5, 400, SectionWork);
            workPaperPolymer = DefineInt(config, "work.paper_polymer", 60, 5, 400, SectionWork);
            workInkPoor = DefineInt(config, "work.ink_poor_v2", 10, 5, 400, SectionWork);
            workInkNormal = DefineInt(config, "work.ink_normal", 30, 5, 400, SectionWork);
            workInkHigh = DefineInt(config, "work.ink_high", 40, 5, 400, SectionWork);
            workInkColor = DefineInt(config, "work.ink_color", 60, 5, 400, SectionWork);
            workPrintPoor = DefineInt(config, "work.print_poor", 20, 5, 400, SectionWork);
            workPrintNormal = DefineInt(config, "work.print_normal", 30, 5, 400, SectionWork);
            workPrintHigh = DefineInt(config, "work.print_high", 40, 5, 400, SectionWork);
            workPrintTop = DefineInt(config, "work.print_top", 70, 5, 400, SectionWork);

            // ---- 耗材 ----
            paperWaterMl = DefineInt(config, "input.paper_water_ml", 250, 50, 2000, SectionInput);
            inkWaterMl = DefineInt(config, "input.ink_water_ml", 300, 50, 2000, SectionInput);
            // 小面额换键：上一版把 50 存成「一版」，若沿用旧键会被当成每张 50 mL。
            // 现在两种面额都按张计：小 10 mL、大 100 mL。一罐 1000 mL = 100 张小面额或 10 张大面额。
            inkCanMl = DefineInt(config, "input.ink_can_ml_v2", 1000, 100, 6000, SectionInput);
            inkSmallNoteMl = DefineInt(config, "input.ink_small_note_ml", 10, 1, 5000, SectionInput);
            inkLargeNoteMl = DefineInt(config, "input.ink_large_note_ml_v3", 100, 1, 5000, SectionInput);
            // 按面额阶梯控制纸张与油墨消耗：确保 500 / 限定(800) 一箱(50张) 的纸张(<=56版)和油墨(<=6000mL大水壶)都能在印钞机直出
            sheetsDenom50 = DefineInt(config, "input.sheets_denom_50_v7", 1, 1, 20, SectionInput);
            sheetsDenom100 = DefineInt(config, "input.sheets_denom_100_v7", 2, 1, 20, SectionInput);
            sheetsDenom500 = DefineInt(config, "input.sheets_denom_500_v7", 1, 1, 20, SectionInput);
            sheetsDenomLimited = DefineInt(config, "input.sheets_denom_limited_v7", 1, 1, 20, SectionInput);
            inkDenom50Ml = DefineInt(config, "input.ink_denom_50_ml_v7", 10, 1, 5000, SectionInput);
            inkDenom100Ml = DefineInt(config, "input.ink_denom_100_ml_v7", 20, 1, 5000, SectionInput);
            inkDenom500Ml = DefineInt(config, "input.ink_denom_500_ml_v7", 100, 1, 5000, SectionInput);
            inkDenomLimitedMl = DefineInt(config, "input.ink_denom_limited_ml_v7", 120, 1, 5000, SectionInput);
            sheetUses = DefineInt(config, "input.sheet_uses_v3", 5, 1, 100, SectionInput);
            // 全部刻版均带耐久（开工一次扣 1 点），避免一次性买断永久白嫖
            plateUses50 = DefineInt(config, "input.plate_uses_50_v2", 30, 1, 200, SectionInput, requiresRestart: true);
            plateUses100 = DefineInt(config, "input.plate_uses_100_v2", 25, 1, 200, SectionInput, requiresRestart: true);
            plateUses500 = DefineInt(config, "input.plate_uses_500_v2", 15, 1, 200, SectionInput, requiresRestart: true);
            limitedPlateUses = DefineInt(config, "input.limited_plate_uses_v2", 8, 1, 100, SectionInput, requiresRestart: true);
            unitsSmall = DefineInt(config, "input.units_small", 1, 1, 5, SectionInput);
            unitsLarge = DefineInt(config, "input.units_large", 3, 1, 5, SectionInput);

            // ---- 价格（拉开品质梯度：劣 15 / 普 35 / 高 65 / 顶 100；盒/箱溢价 +3% / +6%）----
            discountPoor = DefineInt(config, "price.discount_poor_v2", 15, 10, 100, SectionPrice, requiresRestart: true);
            discountNormal = DefineInt(config, "price.discount_normal_v2", 35, 10, 100, SectionPrice, requiresRestart: true);
            discountHigh = DefineInt(config, "price.discount_high_v2", 65, 10, 100, SectionPrice, requiresRestart: true);
            discountTop = DefineInt(config, "price.discount_top", 100, 10, 100, SectionPrice, requiresRestart: true);
            boxBonus = DefineInt(config, "price.box_bonus_v2", 3, 0, 100, SectionPrice, requiresRestart: true);
            caseBonus = DefineInt(config, "price.case_bonus_v2", 6, 0, 100, SectionPrice, requiresRestart: true);

            // ---- 机器与升级 ----
            powerPaper = DefineInt(config, "machine.power_paper", 4, 0, 50, SectionMachine);
            powerInk = DefineInt(config, "machine.power_ink", 6, 0, 50, SectionMachine);
            powerPrinter = DefineInt(config, "machine.power_printer", 8, 0, 50, SectionMachine);
            upgradePoints1 = DefineInt(config, "upgrade.points_1", 4, 1, 100, SectionMachine);
            upgradePoints2 = DefineInt(config, "upgrade.points_2", 10, 1, 100, SectionMachine);
            upgradePoints3 = DefineInt(config, "upgrade.points_3", 20, 1, 100, SectionMachine);
            upgradePower1 = DefineInt(config, "upgrade.power_1", 2, 0, 50, SectionMachine);
            upgradePower2 = DefineInt(config, "upgrade.power_2", 4, 0, 50, SectionMachine);
            upgradePower3 = DefineInt(config, "upgrade.power_3", 6, 0, 50, SectionMachine);
            upgradePointsCommon = DefineInt(config, "upgrade.points_common", 1, 1, 10, SectionMachine);
            upgradePointsRare = DefineInt(config, "upgrade.points_rare", 3, 1, 10, SectionMachine);
            // 王尔德“解锁地下印钞”人脉项目的价格：买下之后博士才开始卖我们的机器与刻版
            shopUnlockCost = DefineInt(config, "upgrade.shop_unlock_cost", 1500, 0, 20000, SectionMachine);

            // ---- 风险（Phase 3 使用，先定义好让玩家能提前调）----
            victorUnlockCost = DefineInt(config, "risk.victor_unlock_cost", 1200, 0, 20000, SectionRisk);
            // 灰手套对普通假钞默认 80% 收购价，只有限定版按 100% 等值收购
            victorBuyRate = DefineInt(config, "risk.victor_buy_rate_v2", 80, 50, 100, SectionRisk);
            // 灰手套携带资金随来访次数与累计交易额成长，不再按天数增长
            victorBaseBudget = DefineInt(config, "risk.victor_base_budget_v3", 2500, 500, 50000, SectionRisk);
            victorBudgetGrowthPerVisit = DefineInt(config, "risk.victor_budget_growth_visit", 800, 0, 20000, SectionRisk);
            victorBudgetGrowthSalePercent = DefineInt(config, "risk.victor_budget_growth_sale_pct", 30, 0, 200, SectionRisk);
            wantedPerNote = DefineInt(config, "risk.wanted_per_note", 2, 0, 20, SectionRisk);
            wantedWarn = DefineInt(config, "risk.wanted_warn", 50, 0, 100, SectionRisk);
            wantedStop = DefineInt(config, "risk.wanted_stop", 80, 0, 100, SectionRisk);
            limitedDropRate = DefineInt(config, "risk.limited_drop_rate", 3, 0, 100, SectionRisk);

            // ---- 配方材料数量 ----
            // 配方的“要几份”全部走这里：玩家想调难度/调平衡不用改代码。
            // requiresRestart：配方表在模组初始化时构建一次，运行中改数值不会立刻生效。
            // 纸张只用韧棉纤维、油墨只用梦帽菇：数量随档位递增，玩家只要种两种作物。
            // 同样换键，避免旧存档里的 2/4/10 把新消耗盖掉。韧棉太好种，低档不能再是两根纤维。
            paperRoughFiber = DefineInt(config, "recipe.paper_rough_fiber_v2", 6, 0, 30, SectionRecipe, requiresRestart: true);
            paperSecurityFiber = DefineInt(config, "recipe.paper_security_fiber_v2", 10, 0, 30, SectionRecipe, requiresRestart: true);
            paperPolymerFiber = DefineInt(config, "recipe.paper_polymer_fiber_v2", 18, 0, 30, SectionRecipe, requiresRestart: true);
            inkPoorColorant = DefineInt(config, "recipe.ink_poor_colorant", 1, 0, 10, SectionRecipe, requiresRestart: true);
            inkNormalColorant = DefineInt(config, "recipe.ink_normal_colorant", 2, 0, 10, SectionRecipe, requiresRestart: true);
            inkHighColorant = DefineInt(config, "recipe.ink_high_colorant", 3, 0, 10, SectionRecipe, requiresRestart: true);
            // 去掉金属原矿，改为只用中等梦帽菇并提高数量（6 -> 8）
            inkColorColorant = DefineInt(config, "recipe.ink_color_colorant_v2", 8, 0, 30, SectionRecipe, requiresRestart: true);
        }

        // ---- 工作量 ----
        public static int SpeedBase => speedBase.Value;
        public static int PerformanceRatio => performanceRatio.Value;
        public static bool QualityWorkReductionEnabled => qualityWorkReduction.Value;
        public static int QualityReductionCapPercent => qualityReductionCap.Value;
        public static bool PerformanceYieldEnabled => performanceYieldEnabled.Value;
        public static int PerformancePerBonusPercent => performancePerBonusPercent.Value;
        public static int PerformanceYieldCapPercent => performanceYieldCapPercent.Value;

        public static int WorkPaper(PaperGrade grade)
        {
            switch (grade)
            {
                case PaperGrade.Rough: return workPaperRough.Value;
                case PaperGrade.Security: return workPaperSecurity.Value;
                default: return workPaperPolymer.Value;
            }
        }

        public static int WorkInk(InkGrade grade)
        {
            switch (grade)
            {
                case InkGrade.Poor: return workInkPoor.Value;
                case InkGrade.Normal: return workInkNormal.Value;
                case InkGrade.High: return workInkHigh.Value;
                default: return workInkColor.Value;
            }
        }

        public static int WorkPrint(CashQuality quality)
        {
            switch (quality)
            {
                case CashQuality.Poor: return workPrintPoor.Value;
                case CashQuality.Normal: return workPrintNormal.Value;
                case CashQuality.High: return workPrintHigh.Value;
                default: return workPrintTop.Value;
            }
        }

        // ---- 耗材 ----
        public static int PaperWaterMl => paperWaterMl.Value;
        public static int InkWaterMl => inkWaterMl.Value;
        public static int InkCanCapacityMl => inkCanMl.Value;

        /// <summary>小面额每张耗墨。</summary>
        public static int InkSmallNoteMl => inkSmallNoteMl.Value;

        /// <summary>大面额每张耗墨。</summary>
        public static int InkLargeNoteMl => inkLargeNoteMl.Value;

        /// <summary>这一批假钞要扣多少毫升。大小面额都按张乘，不再把小面额折成整版。</summary>
        public static int InkMlForNotes(bool large, int noteCount)
        {
            if (noteCount <= 0)
            {
                return 0;
            }
            int perNote = large ? inkLargeNoteMl.Value : inkSmallNoteMl.Value;
            return perNote * noteCount;
        }

        /// <summary>按面额查询单张耗墨（mL）：高面额消耗更多油墨。</summary>
        public static int InkMlPerNote(DenominationInfo denomination)
        {
            if (denomination == null)
            {
                return inkSmallNoteMl.Value;
            }
            switch (denomination.Suffix)
            {
                case "50": return inkDenom50Ml.Value;
                case "100": return inkDenom100Ml.Value;
                case "500": return inkDenom500Ml.Value;
                case "limited": return inkDenomLimitedMl.Value;
                default: return denomination.IsLarge ? inkDenom500Ml.Value : inkDenom50Ml.Value;
            }
        }

        /// <summary>按面额查询这一批假钞要扣多少毫升油墨。</summary>
        public static int InkMlForNotes(DenominationInfo denomination, int noteCount)
        {
            if (noteCount <= 0)
            {
                return 0;
            }
            return InkMlPerNote(denomination) * noteCount;
        }

        /// <summary>按面额查询单批基础印刷需要消耗的纸张版数。</summary>
        public static int SheetsForBatch(DenominationInfo denomination)
        {
            if (denomination == null)
            {
                return 1;
            }
            switch (denomination.Suffix)
            {
                case "50": return sheetsDenom50.Value;
                case "100": return sheetsDenom100.Value;
                case "500": return sheetsDenom500.Value;
                case "limited": return sheetsDenomLimited.Value;
                default: return denomination.IsLarge ? sheetsDenom500.Value : 1;
            }
        }
        public static int SheetUses => sheetUses.Value;
        public static int LimitedPlateUses => limitedPlateUses.Value;

        /// <summary>按面额查询刻版耐久上限（每印一批消耗 1 点）。</summary>
        public static int PlateUses(DenominationInfo denomination)
        {
            if (denomination == null)
            {
                return plateUses50.Value;
            }
            switch (denomination.Suffix)
            {
                case "50": return plateUses50.Value;
                case "100": return plateUses100.Value;
                case "500": return plateUses500.Value;
                case "limited": return limitedPlateUses.Value;
                default: return plateUses500.Value;
            }
        }
        public static int NoteUnitsSmall => unitsSmall.Value;
        public static int NoteUnitsLarge => unitsLarge.Value;

        /// <summary>单张假钞占用的印位数（由面额档决定）。</summary>
        public static int NoteUnits(DenominationInfo denomination)
        {
            return denomination.IsLarge ? unitsLarge.Value : unitsSmall.Value;
        }

        // ---- 价格 ----
        public static int PriceDiscountPercent(CashQuality quality)
        {
            switch (quality)
            {
                case CashQuality.Poor: return discountPoor.Value;
                case CashQuality.Normal: return discountNormal.Value;
                case CashQuality.High: return discountHigh.Value;
                default: return discountTop.Value;
            }
        }

        public static int BoxBonusPercent => boxBonus.Value;
        public static int CaseBonusPercent => caseBonus.Value;

        /// <summary>按当前配置计算单张假钞的 unitValue。</summary>
        public static int NoteUnitValue(DenominationInfo denomination, CashQuality quality)
        {
            return ModItemIds.NoteUnitValue(denomination.FaceValue, PriceDiscountPercent(quality));
        }

        // ---- 机器与升级 ----
        public static int PowerPaper => powerPaper.Value;
        public static int PowerInk => powerInk.Value;
        public static int PowerPrinter => powerPrinter.Value;

        /// <summary>升到指定等级（1~3）需要的电子元件点数。</summary>
        public static int UpgradePointsRequired(int level)
        {
            switch (level)
            {
                case 1: return upgradePoints1.Value;
                case 2: return upgradePoints2.Value;
                default: return upgradePoints3.Value;
            }
        }

        /// <summary>指定等级（1~3）带来的额外耗电。</summary>
        public static int UpgradeExtraPower(int level)
        {
            switch (level)
            {
                case 1: return upgradePower1.Value;
                case 2: return upgradePower2.Value;
                default: return upgradePower3.Value;
            }
        }

        public static int ElectronicPointsCommon => upgradePointsCommon.Value;
        public static int ElectronicPointsRare => upgradePointsRare.Value;
        public static int ShopUnlockCost => shopUnlockCost.Value;

        // ---- 风险 ----
        public static int VictorUnlockCost => victorUnlockCost.Value;
        public static int VictorBuyRatePercent => victorBuyRate.Value;
        public static int VictorBaseBudget => victorBaseBudget.Value;
        public static int VictorBudgetGrowthPerVisit => victorBudgetGrowthPerVisit.Value;
        public static int VictorBudgetGrowthSalePercent => victorBudgetGrowthSalePercent.Value;
        public static int WantedPerNote => wantedPerNote.Value;
        public static int WantedWarnThreshold => wantedWarn.Value;
        public static int WantedStopThreshold => wantedStop.Value;
        public static int LimitedDropRatePercent => limitedDropRate.Value;

        // ---- 配方材料数量 ----
        public static int PaperRoughFiber => paperRoughFiber.Value;
        public static int PaperSecurityFiber => paperSecurityFiber.Value;
        public static int PaperPolymerFiber => paperPolymerFiber.Value;
        public static int InkPoorColorant => inkPoorColorant.Value;
        public static int InkNormalColorant => inkNormalColorant.Value;
        public static int InkHighColorant => inkHighColorant.Value;
        public static int InkColorColorant => inkColorColorant.Value;

        // ---- 定义辅助 ----

        /// <summary>
        /// 标签统一由配置键推导：work.speed_base → 本地化键 cfg_work_speed_base。
        /// 标签是函数，面板打开时才求值，因此不会在 Init 阶段提前读本地化。
        /// </summary>
        private static Func<string> BuildLabel(string key)
        {
            string localizationKey = "cfg_" + key.Replace('.', '_');
            return () => ModHelper.GetLocalized(modId, localizationKey);
        }

        private static ConfigEntry<int> DefineInt(ModConfig config, string key, int defaultValue,
            int min, int max, string section, bool requiresRestart = false)
        {
            return config.Define(key, defaultValue, section, BuildLabel(key),
                min: min, max: max, requiresRestart: requiresRestart);
        }

        private static ConfigEntry<bool> DefineBool(ModConfig config, string key, bool defaultValue, string section)
        {
            return config.Define(key, defaultValue, section, BuildLabel(key));
        }
    }
}
