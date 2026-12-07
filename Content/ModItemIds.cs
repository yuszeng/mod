using System;

namespace MyFirstMod.Content
{
    /// <summary>
    /// 假钞品质四档。枚举顺序即价值高低，木桶效应（纸与墨取较差一方）直接按枚举值比较。
    /// </summary>
    public enum CashQuality
    {
        Poor = 0,
        Normal = 1,
        High = 2,
        Top = 3
    }

    /// <summary>
    /// 纸张等级。纸张决定品质上限：粗糙纸最高普通、水印纸最高高级、只有特种纸才可能顶级。
    /// </summary>
    public enum PaperGrade
    {
        Rough = 0,
        Security = 1,
        Polymer = 2
    }

    /// <summary>
    /// 油墨等级。枚举值与 CashQuality 对齐（Poor=0 … Color=3），
    /// 这样“纸 + 墨取较差一方”可以直接对整数取 Min。
    /// </summary>
    public enum InkGrade
    {
        Poor = 0,
        Normal = 1,
        High = 2,
        Color = 3
    }

    /// <summary>
    /// 假钞形态。Phase 1 只注册单张（Note），
    /// 散叠 / 捆 / 盒 / 提箱在 Phase 2 与自动打包一起注册。
    /// </summary>
    public enum CashForm
    {
        Note = 0,
        Stack = 1,
        Bundle = 2,
        Box = 3,
        Case = 4
    }

    /// <summary>
    /// 面额信息：决定刻版 ID、票面金额、刻版售价，以及每张占用几个印位。
    /// </summary>
    public sealed class DenominationInfo
    {
        /// <summary>物品 ID 后缀，如 "50" / "limited"。</summary>
        public readonly string Suffix;

        /// <summary>票面金额（限定版 = 1500）。</summary>
        public readonly int FaceValue;

        /// <summary>大面额每张吃 3 个印位，小面额吃 1 个（见 MOD_PLAN 4.3）。</summary>
        public readonly bool IsLarge;

        /// <summary>刻版在博士处的售价（限定版走小偷掉落，这里是回收价）。</summary>
        public readonly int PlatePrice;

        /// <summary>对应刻版物品 ID。</summary>
        public readonly string PlateId;

        public DenominationInfo(string suffix, int faceValue, bool isLarge, int platePrice)
        {
            Suffix = suffix;
            FaceValue = faceValue;
            IsLarge = isLarge;
            PlatePrice = platePrice;
            PlateId = ModItemIds.PlateId(suffix);
        }
    }

    /// <summary>
    /// 机器信息：ID、贴图键、售价、占用的柜台格数。耗电与工作量在 ModBalance，按机器分别读取。
    /// </summary>
    public sealed class MachineInfo
    {
        public readonly string Id;
        public readonly string SpriteKey;
        public readonly int Price;

        /// <summary>机器在柜台/仓库里占用的宽（格）。</summary>
        public readonly int CellsWide;

        /// <summary>机器在柜台/仓库里占用的高（格）。</summary>
        public readonly int CellsHigh;

        public MachineInfo(string id, string spriteKey, int price, int cellsWide, int cellsHigh)
        {
            Id = id;
            SpriteKey = spriteKey;
            Price = price;
            CellsWide = cellsWide;
            CellsHigh = cellsHigh;
        }
    }

    /// <summary>
    /// 一条材料需求。ItemIds 含多个时表示“任一满足即可”
    /// （例如特种纸的 nutrifruit 或 meal_cap）。
    /// </summary>
    public sealed class IngredientNeed
    {
        public readonly int Count;
        public readonly string[] ItemIds;

        public IngredientNeed(int count, params string[] itemIds)
        {
            Count = count;
            ItemIds = itemIds;
        }
    }

    /// <summary>
    /// 造纸配方。水耗与工作量是全局配置（ModBalance），所以不放在配方表里。
    /// MinWaterPurity 与 WaterHelper.GetWaterPurity 同量纲：0~10000（9800 = 98%）。
    /// </summary>
    public sealed class PaperRecipe
    {
        public readonly PaperGrade Grade;
        public readonly string PaperId;
        public readonly int MinWaterPurity;
        public readonly IngredientNeed[] Materials;
        public readonly int UnitValue;

        public PaperRecipe(PaperGrade grade, string paperId, int minWaterPurity, int unitValue,
            params IngredientNeed[] materials)
        {
            Grade = grade;
            PaperId = paperId;
            MinWaterPurity = minWaterPurity;
            UnitValue = unitValue;
            Materials = materials;
        }
    }

    /// <summary>
    /// 调墨配方。MinIngotPurityLevel 对应游戏 IngotPurityHelper 的 PurityLevel（5~10），
    /// 只设下限：用更纯的锭也能调，玩家自己决定值不值。
    /// </summary>
    public sealed class InkRecipe
    {
        public readonly InkGrade Grade;
        public readonly string InkId;
        public readonly int MinWaterPurity;
        public readonly int MinIngotPurityLevel;
        public readonly IngredientNeed[] Materials;
        public readonly int UnitValue;

        public InkRecipe(InkGrade grade, string inkId, int minWaterPurity, int minIngotPurityLevel, int unitValue,
            params IngredientNeed[] materials)
        {
            Grade = grade;
            InkId = inkId;
            MinWaterPurity = minWaterPurity;
            MinIngotPurityLevel = minIngotPurityLevel;
            UnitValue = unitValue;
            Materials = materials;
        }
    }

    /// <summary>本模组用到的原版物品 ID，集中在这里避免业务代码散落魔法字符串。</summary>
    public static class VanillaItemIds
    {
        public const string KottonFiber = "kotton_fiber";
        public const string Fillerweed = "fillerweed";
        public const string Wire = "wire";
        public const string Nutrifruit = "nutrifruit";
        public const string MealCap = "meal_cap";
        public const string CoffeeBean = "coffee_bean";
        public const string DreamCap = "dream_cap";
        public const string NightmareCap = "nightmare_cap";
        public const string CommonOre = "common_ore";

        /// <summary>
        /// 原版透明水瓶的图集与瓶型。油墨罐直接复用这套外形，
        /// 液体颜色/液面靠图集里的遮罩子图 + tint 绘制（见 InkHelper.BuildLiquidSpriteModifiers），
        /// 所以油墨罐不需要任何自制贴图。外形仍用 750 mL 塑料瓶，实际产量见 ModBalance（默认 1000 mL，要装进水桶）。
        /// </summary>
        public const string WaterBottleAtlas = "Items/water_container3";
        public const string WaterBottleSprite = "normal";
    }

    /// <summary>
    /// 游戏 IngotPurityHelper 的 PurityLevel 取值，用于调墨配方的金属锭纯度门槛。
    /// </summary>
    public static class IngotPurityLevel
    {
        public const int VeryLow = 5;
        public const int Low = 6;
        public const int Fair = 7;
        public const int High = 8;
        public const int VeryHigh = 9;
        public const int Perfect = 10;
    }

    /// <summary>
    /// 所有物品 ID、面额 / 品质表、配方表的唯一集中处。
    /// 业务代码通过这里取数据，不要散落硬编码字符串与数字。
    /// </summary>
    public static class ModItemIds
    {
        public const string Prefix = "counterfeit_";

        // ---- 机器 ----
        public const string PaperMaker = Prefix + "paper_maker";
        public const string InkMixer = Prefix + "ink_mixer";
        public const string Printer = Prefix + "printer";
        public const string Packer = Prefix + "packer";

        /// <summary>灰手套名片。双击后写入电话簿，号码 8813。</summary>
        public const string SamCard = Prefix + "sam_card";

        // ---- 纸张 ----
        public const string PaperRough = Prefix + "paper_rough";
        public const string PaperSecurity = Prefix + "paper_security";
        public const string PaperPolymer = Prefix + "paper_polymer";

        // ---- 油墨罐（等级由调墨输入决定）----
        public const string InkPoor = Prefix + "ink_poor";
        public const string InkNormal = Prefix + "ink_normal";
        public const string InkHigh = Prefix + "ink_high";
        public const string InkColor = Prefix + "ink_color";

        /// <summary>
        /// 指南书物品 ID。这个物品不是在本模组的 C# 工厂里注册的，
        /// 而是由 Books/guide_counterfeiter.json 的 item 段自动生成（见 PaperBookRegistry）：
        /// 物品点开后就是整本指南，同时带 GUIDE_PAPER_TAG，所以也能插进机器的便签槽。
        /// </summary>
        public const string Guide = Prefix + "guide";

        // ---- 打包链张数关系（与 MOD_PLAN 10.5 一致）----
        // ---- 打包链张数（整体降一档：捆 5 / 盒 10 / 提箱 50）----
        public const int NotesPerStack = 5;   // 旧存档兼容：散叠 5 张
        public const int NotesPerBundle = 5;  // 5 张 → 1 捆
        public const int BundlesPerBox = 2;   // 2 捆 → 1 盒（10 张）
        public const int BoxesPerCase = 5;    // 5 盒 → 1 提箱（50 张）

        /// <summary>打包形态，按“低 → 高”排列（捆 5 / 盒 10 / 提箱 50）。</summary>
        public static readonly CashForm[] PackForms =
        {
            CashForm.Bundle,
            CashForm.Box,
            CashForm.Case
        };

        /// <summary>含旧版散叠在内的全部打包形态，仅用于物品目录注册以兼容旧存档。</summary>
        public static readonly CashForm[] AllPackForms =
        {
            CashForm.Stack,
            CashForm.Bundle,
            CashForm.Box,
            CashForm.Case
        };

        /// <summary>一个打包形态里装了多少张假钞（捆 5 / 盒 10 / 提箱 50；旧散叠 5）。</summary>
        public static int NotesInside(CashForm form)
        {
            switch (form)
            {
                case CashForm.Stack: return NotesPerStack;
                case CashForm.Bundle: return NotesPerBundle;
                case CashForm.Box: return NotesPerBundle * BundlesPerBox;
                case CashForm.Case: return NotesPerBundle * BundlesPerBox * BoxesPerCase;
                default: return 1;
            }
        }

        /// <summary>
        /// 合成 1 个高形态需要几张散钞。
        ///
        /// 打包链已改为“每种包装里都直接装单张散钞”（散叠 5 / 捆 10 / 盒 50 / 提箱 200），
        /// 不再有“散叠 → 捆 → 盒”的嵌套容器，所以任何档位都直接吃散钞，
        /// 玩家把几十张散钞丢进打包机就能一次压成盒，不用逐级点。
        /// </summary>
        public static int InputsPerPack(CashForm form)
        {
            return NotesInside(form);
        }

        /// <summary>
        /// 合成 <paramref name="form"/> 需要消耗的下层形态。
        /// 保留这张表只为了兼容旧存档里的嵌套内容（迁移时要按层级展开），
        /// 新的打包逻辑一律直接吃散钞，不再使用它。
        /// </summary>
        public static CashForm InputFormOf(CashForm form)
        {
            switch (form)
            {
                case CashForm.Stack: return CashForm.Note;
                case CashForm.Bundle: return CashForm.Stack;
                case CashForm.Box: return CashForm.Bundle;
                default: return CashForm.Box;
            }
        }

        /// <summary>
        /// 面额表。已移除 1000 面额，limited 面额调整为 800（博士商店 1% 刷新或小偷掉落）。
        /// </summary>
        public static readonly DenominationInfo[] Denominations =
        {
            new DenominationInfo("50", 50, false, 400),
            new DenominationInfo("100", 100, false, 900),
            new DenominationInfo("500", 500, true, 2200),
            new DenominationInfo("limited", 800, true, 1200)
        };

        /// <summary>含已停产 1000 面额的完整列表，仅用于注册物品以兼容旧存档。</summary>
        public static readonly DenominationInfo[] AllDenominationsForRegistration =
        {
            new DenominationInfo("50", 50, false, 400),
            new DenominationInfo("100", 100, false, 900),
            new DenominationInfo("500", 500, true, 2200),
            new DenominationInfo("1000", 1000, true, 4500),
            new DenominationInfo("limited", 800, true, 1200)
        };

        /// <summary>
        /// 4 台机器的 ID / 贴图键 / 售价 / 占用格数（MOD_PLAN 10.8）。
        /// 只有印钞机是 4×3（它要同时塞下纸张、刻版、油墨三组输入），其余都是方正的 3×3。
        /// </summary>
        public static readonly MachineInfo[] Machines =
        {
            new MachineInfo(PaperMaker, "paper_maker", 450, 3, 3),
            new MachineInfo(InkMixer, "ink_mixer", 450, 3, 3),
            new MachineInfo(Printer, "money_printer", 850, 4, 3),
            new MachineInfo(Packer, "cash_packer", 600, 3, 3)
        };

        /// <summary>品质遍历顺序（注册与打包分组都按这个顺序）。</summary>
        public static readonly CashQuality[] Qualities =
        {
            CashQuality.Poor,
            CashQuality.Normal,
            CashQuality.High,
            CashQuality.Top
        };

        /// <summary>
        /// 造纸配方（MOD_PLAN 10.2）。每版纸固定耗 ModBalance.PaperWaterMl 水。
        ///
        /// “每档要几份料”来自配置（ModBalance.PaperRoughFiber / PaperSecurityFiber / PaperPolymerFiber），
        /// 所以表改成首次访问时构建并缓存：配方表要在配置读好之后才定稿。
        /// </summary>
        public static PaperRecipe[] PaperRecipes => paperRecipes ??= BuildPaperRecipes();

        private static PaperRecipe[] paperRecipes;

        private static PaperRecipe[] BuildPaperRecipes()
        {
            // 三档纸统一只用“韧棉纤维”：档位越高只要数量越多（2 / 4 / 6），
            // 玩家只需要种一种作物，不用为这个模组铺好几种植物。
            // 韧棉纤维单价 46，明显贵于以前的填料草，所以 unitValue 同步上调到成本加成 ×1.2 的水平，
            // 否则“全用韧棉”会变成做一张亏一张。
            return new[]
            {
                new PaperRecipe(PaperGrade.Rough, PaperRough, 0, 120,
                    new IngredientNeed(ModBalance.PaperRoughFiber, VanillaItemIds.KottonFiber)),

                new PaperRecipe(PaperGrade.Security, PaperSecurity, 7000, 235,
                    new IngredientNeed(ModBalance.PaperSecurityFiber, VanillaItemIds.KottonFiber)),

                new PaperRecipe(PaperGrade.Polymer, PaperPolymer, 9800, 345,
                    new IngredientNeed(ModBalance.PaperPolymerFiber, VanillaItemIds.KottonFiber))
            };
        }

        /// <summary>调墨配方（MOD_PLAN 10.3）。每罐墨固定耗 ModBalance.InkWaterMl 水，产出 1 罐（容量见 ModBalance）。</summary>
        public static InkRecipe[] InkRecipes => inkRecipes ??= BuildInkRecipes();

        private static InkRecipe[] inkRecipes;

        private static InkRecipe[] BuildInkRecipes()
        {
            // 四档墨统一只用“梦帽菇”：档位越高数量越多（1 / 2 / 3 / 4），
            // 变色墨额外吃 1 份稀有金属矿石——“会变色”需要一个工艺理由，也让顶档墨有辨识度。
            // 梦帽菇是原版 2 级违禁品，拿它调墨正合“地下印钞”的设定。
            return new[]
            {
                new InkRecipe(InkGrade.Poor, InkPoor, 0, IngotPurityLevel.VeryLow, 85,
                    new IngredientNeed(ModBalance.InkPoorColorant, VanillaItemIds.DreamCap)),

                new InkRecipe(InkGrade.Normal, InkNormal, 7000, IngotPurityLevel.Fair, 130,
                    new IngredientNeed(ModBalance.InkNormalColorant, VanillaItemIds.DreamCap)),

                new InkRecipe(InkGrade.High, InkHigh, 9000, IngotPurityLevel.High, 170,
                    new IngredientNeed(ModBalance.InkHighColorant, VanillaItemIds.DreamCap)),

                new InkRecipe(InkGrade.Color, InkColor, 9800, IngotPurityLevel.VeryHigh, 250,
                    new IngredientNeed(ModBalance.InkColorColorant, VanillaItemIds.DreamCap))
            };
        }

        /// <summary>刻版 ID：counterfeit_plate_{后缀}。</summary>
        public static string PlateId(string denominationSuffix)
        {
            return Prefix + "plate_" + denominationSuffix;
        }

        /// <summary>品质后缀：poor / normal / high / top。</summary>
        public static string QualitySuffix(CashQuality quality)
        {
            switch (quality)
            {
                case CashQuality.Poor: return "poor";
                case CashQuality.Normal: return "normal";
                case CashQuality.High: return "high";
                default: return "top";
            }
        }

        /// <summary>形态后缀：note / stack / bundle / box / case。</summary>
        public static string FormSuffix(CashForm form)
        {
            switch (form)
            {
                case CashForm.Note: return "note";
                case CashForm.Stack: return "stack";
                case CashForm.Bundle: return "bundle";
                case CashForm.Box: return "box";
                default: return "case";
            }
        }

        /// <summary>假钞 ID：counterfeit_{形态}_{面额}_{品质}。</summary>
        public static string CashId(CashForm form, string denominationSuffix, CashQuality quality)
        {
            return Prefix + FormSuffix(form) + "_" + denominationSuffix + "_" + QualitySuffix(quality);
        }

        /// <summary>单张假钞 ID。</summary>
        public static string NoteId(DenominationInfo denomination, CashQuality quality)
        {
            return CashId(CashForm.Note, denomination.Suffix, quality);
        }

        /// <summary>打包物品 ID（散叠 / 捆 / 盒 / 提箱）。</summary>
        public static string PackId(CashForm form, DenominationInfo denomination, CashQuality quality)
        {
            return CashId(form, denomination.Suffix, quality);
        }

        public static string PackSpriteKey(CashForm form, string denominationSuffix)
        {
            return "cash_" + FormSuffix(form) + "_" + denominationSuffix;
        }

        /// <summary>
        /// 打包物在背包/柜台里占的格子数，直接取自贴图像素尺寸（16 像素 = 1 格）：
        /// 散叠 32×16 = 2×1、捆 32×32 = 2×2、盒 48×32 = 3×2、提箱 48×48 = 3×3。
        ///
        /// 必须显式写死，不能依赖 <c>SetSpriteAndShapeFromMod</c> 的 alpha 采样：
        /// 贴图四周只要有一圈透明留白，采样出来的形状就会少一行（盒会变成 3×1、提箱变 3×2），
        /// 玩家看到的就是“摆上去缺一角”。
        /// </summary>
        public static void PackGridSize(CashForm form, out int width, out int height)
        {
            switch (form)
            {
                case CashForm.Stack:
                    width = 2;
                    height = 1;
                    break;
                case CashForm.Bundle:
                    width = 2;
                    height = 2;
                    break;
                case CashForm.Box:
                    width = 3;
                    height = 2;
                    break;
                case CashForm.Case:
                    width = 3;
                    height = 3;
                    break;
                default:
                    // 单张假钞 32×16 = 2×1（这里只作兜底，单张走 NoteSpriteKey 那条路）
                    width = 2;
                    height = 1;
                    break;
            }
        }

        /// <summary>
        /// 打包物品价值（MOD_PLAN 10.5）：散叠 / 捆 = 内含张数的售价之和；
        /// 盒 +5%、提箱 +10% 的溢价来自配置，取整规则与原版一致（取 5 的倍数）。
        /// </summary>
        public static int PackUnitValue(DenominationInfo denomination, CashQuality quality, CashForm form)
        {
            int baseValue = ModBalance.NoteUnitValue(denomination, quality) * NotesInside(form);
            switch (form)
            {
                case CashForm.Box:
                    return RoundTo5(baseValue * (100 + ModBalance.BoxBonusPercent) / 100.0);
                case CashForm.Case:
                    return RoundTo5(baseValue * (100 + ModBalance.CaseBonusPercent) / 100.0);
                default:
                    return baseValue;
            }
        }

        /// <summary>
        /// 把打包物品 ID 反解成形态 / 面额 / 品质。
        /// 反查而不是另存 tag，和纸张、油墨的做法保持一致：物品 ID 就是唯一数据源。
        /// </summary>
        public static bool TryParsePackId(string identifier, out CashForm form, out DenominationInfo denomination,
            out CashQuality quality)
        {
            form = CashForm.Note;
            denomination = null;
            quality = CashQuality.Poor;
            if (string.IsNullOrEmpty(identifier))
            {
                return false;
            }
            foreach (CashForm candidateForm in AllPackForms)
            {
                foreach (DenominationInfo candidateDenomination in AllDenominationsForRegistration)
                {
                    foreach (CashQuality candidateQuality in Qualities)
                    {
                        if (PackId(candidateForm, candidateDenomination, candidateQuality) != identifier)
                        {
                            continue;
                        }
                        form = candidateForm;
                        denomination = candidateDenomination;
                        quality = candidateQuality;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 一个打包物品内部应该装的物品 ID。
        /// 现在所有档位内部都直接装单张散钞（不再装下一级包装），
        /// 所以这里永远返回单张 ID —— 打开散叠、捆、盒、提箱看到的都是一张张钞票。
        /// </summary>
        public static string PackInputId(CashForm form, DenominationInfo denomination, CashQuality quality)
        {
            return NoteId(denomination, quality);
        }

        /// <summary>物品 ID 是否是一张单张假钞（打包时用来区分“钱”和“包装”）。</summary>
        public static bool IsNoteId(string identifier)
        {
            return TryParseNoteId(identifier, out DenominationInfo _, out CashQuality _);
        }

        /// <summary>物品 ID 是否是一档包装物（散叠 / 捆 / 盒 / 提箱）。</summary>
        public static bool IsPackId(string identifier)
        {
            return TryParsePackId(identifier, out CashForm _, out DenominationInfo _, out CashQuality _);
        }

        /// <summary>
        /// 把单张假钞 ID 反解成面额 / 品质。打包机需要按具体物品分组，
        /// 不能只按 ID 字符串前缀猜，否则改面额/品质表时会漏掉新档位。
        /// </summary>
        public static bool TryParseNoteId(string identifier, out DenominationInfo denomination,
            out CashQuality quality)
        {
            denomination = null;
            quality = CashQuality.Poor;
            if (string.IsNullOrEmpty(identifier))
            {
                return false;
            }
            foreach (DenominationInfo candidateDenomination in AllDenominationsForRegistration)
            {
                foreach (CashQuality candidateQuality in Qualities)
                {
                    if (NoteId(candidateDenomination, candidateQuality) != identifier)
                    {
                        continue;
                    }
                    denomination = candidateDenomination;
                    quality = candidateQuality;
                    return true;
                }
            }
            return false;
        }

        /// <summary>盒 / 提箱的包装溢价百分比（散叠与捆为 0）。</summary>
        public static int PackBonusPercent(CashForm form)
        {
            switch (form)
            {
                case CashForm.Box: return ModBalance.BoxBonusPercent;
                case CashForm.Case: return ModBalance.CaseBonusPercent;
                default: return 0;
            }
        }

        /// <summary>贴图键：Textures/Items/ 下的文件名（不含扩展名），必须和美术资产一致。</summary>
        public static string PaperSpriteKey(PaperGrade grade)
        {
            switch (grade)
            {
                case PaperGrade.Rough: return "paper_rough";
                case PaperGrade.Security: return "paper_security";
                default: return "paper_polymer";
            }
        }

        public static string PlateSpriteKey(string denominationSuffix)
        {
            return "plate_" + denominationSuffix;
        }

        public static string NoteSpriteKey(string denominationSuffix)
        {
            return "cash_note_" + denominationSuffix;
        }

        /// <summary>
        /// 油墨罐的自制贴图键（ink_can_{poor|normal|high|color}，32×32 = 2×2 格）。
        /// 当前**未使用**：油墨罐已改为复用原版水瓶外形 + 液体遮罩上色，不需要自制美术。
        /// 保留此方法，日后想把四个等级换成不同瓶身时，直接 SetSpriteAndShapeFromMod 即可。
        /// </summary>
        public static string InkCanSpriteKey(InkGrade grade)
        {
            switch (grade)
            {
                case InkGrade.Poor: return "ink_can_poor";
                case InkGrade.Normal: return "ink_can_normal";
                case InkGrade.High: return "ink_can_high";
                default: return "ink_can_color";
            }
        }

        /// <summary>
        /// 按物品 ID 反查造纸配方。机器运行时只拿得到槽位里的物品 ID，
        /// 所以“这张纸是几档”一律通过 ID 反查而不是另存 tag，避免两份数据不同步。
        /// </summary>
        public static PaperRecipe FindPaperRecipe(string paperId)
        {
            if (string.IsNullOrEmpty(paperId))
            {
                return null;
            }
            foreach (PaperRecipe recipe in PaperRecipes)
            {
                if (recipe.PaperId == paperId)
                {
                    return recipe;
                }
            }
            return null;
        }

        /// <summary>按物品 ID 反查调墨配方（油墨罐 ID 自带等级，见 CreateInk）。</summary>
        public static InkRecipe FindInkRecipe(string inkId)
        {
            if (string.IsNullOrEmpty(inkId))
            {
                return null;
            }
            foreach (InkRecipe recipe in InkRecipes)
            {
                if (recipe.InkId == inkId)
                {
                    return recipe;
                }
            }
            return null;
        }

        /// <summary>按刻版 ID 反查面额（印钞机靠刻版决定票面金额与每张占几个印位）。</summary>
        public static DenominationInfo FindDenominationByPlate(string plateId)
        {
            if (string.IsNullOrEmpty(plateId))
            {
                return null;
            }
            foreach (DenominationInfo denomination in AllDenominationsForRegistration)
            {
                if (denomination.PlateId == plateId)
                {
                    return denomination;
                }
            }
            return null;
        }

        /// <summary>纸张等级能支撑的最高品质（粗糙纸封顶普通，水印纸封顶高级）。</summary>
        public static CashQuality PaperQualityCap(PaperGrade grade)
        {
            switch (grade)
            {
                case PaperGrade.Rough: return CashQuality.Normal;
                case PaperGrade.Security: return CashQuality.High;
                default: return CashQuality.Top;
            }
        }

        /// <summary>品质 = 纸与墨取较差一方（木桶效应），模组不改成品品质。</summary>
        public static CashQuality ResolveQuality(PaperGrade paper, InkGrade ink)
        {
            int cap = (int)PaperQualityCap(paper);
            return (CashQuality)Math.Min(cap, (int)ink);
        }

        /// <summary>违禁品等级：劣/普/高 = 1/2/3，顶级 = 0（不挂违禁标签）。</summary>
        public static int ContrabandLevel(CashQuality quality)
        {
            return quality == CashQuality.Top ? 0 : (int)quality + 1;
        }

        /// <summary>
        /// 单张售价 = 面额 × 品质折扣，取 5 的整数。
        /// 折扣上限锁 100%，保证售价永不超过面额。
        /// </summary>
        public static int NoteUnitValue(int faceValue, int discountPercent)
        {
            int percent = Math.Min(discountPercent, 100);
            return RoundTo5(faceValue * percent / 100.0);
        }

        /// <summary>把价格取整到 5 的倍数（12.5 → 15，规则同 MOD_PLAN 10.6）。</summary>
        public static int RoundTo5(double value)
        {
            return (int)Math.Round(value / 5.0, MidpointRounding.AwayFromZero) * 5;
        }
    }

    /// <summary>
    /// 本模组自定义的物品标签。机器槽位靠标签过滤物品，
    /// 比在每个槽位里比对 ID 列表更快、也不会漏掉以后新增的等级。
    /// </summary>
    public static class ModItemTags
    {
        /// <summary>本模组的机器（印钞机升级等系统靠它识别“这是我们的机器”）。</summary>
        public const string Machine = "COUNTERFEIT_MACHINE_TAG";

        /// <summary>假钞与打包物（单张 / 散叠 / 捆 / 盒 / 提箱），打包机与自动打包靠它筛选物品。</summary>
        public const string Cash = "COUNTERFEIT_CASH_TAG";

        /// <summary>整版钞票纸，印钞机的纸槽只收这个。</summary>
        public const string Paper = "COUNTERFEIT_PAPER_TAG";

        /// <summary>面额刻版，印钞机的刻版槽只收这个。</summary>
        public const string Plate = "COUNTERFEIT_PLATE_TAG";

        /// <summary>油墨罐，印钞机的墨槽只收这个（同时用来把油墨罐排除在“水容器”之外）。</summary>
        public const string InkCan = "COUNTERFEIT_INK_CAN_TAG";
    }
}
