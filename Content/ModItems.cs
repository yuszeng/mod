using MyFirstMod.Machines;

namespace MyFirstMod.Content
{
    /// <summary>
    /// Phase 1 物品注册：4 台机器 + 3 种纸 + 5 个刻版 + 4 种油墨 + 20 种单张假钞。
    /// 全部走 ModHook.OnModItemDirectoryInit 的工厂函数，按表循环生成，不手写重复块。
    ///
    /// 注意：工厂函数会在“物品被创建时”运行（远晚于资源加载），
    /// 因此这里解析本地化与模组贴图都是安全的。
    /// </summary>
    public static class ModItems
    {
        /// <summary>在 ModHook.OnModItemDirectoryInit 里调用一次。</summary>
        public static void Register(ModItemDirectory directory, string modId)
        {
            RegisterMachines(directory, modId);
            RegisterPapers(directory, modId);
            RegisterPlates(directory, modId);
            RegisterInks(directory, modId);
            RegisterNotes(directory, modId);
            RegisterPacks(directory, modId);
            directory.Add(ModItemIds.SamCard, () => CreateSamCard(modId));
        }

        /// <summary>
        /// 名片走原版卡纸：DOCUMENT + 可双击。外观借用原版矿商名片格子，避免再做一张卡片贴图。
        /// 双击只负责把山姆高写进电话簿，对话本身在 Victor 里。
        /// </summary>
        private static GameItem CreateSamCard(string modId)
        {
            // 背包里是一张名片，不是人物立绘。放大时也用这张卡片的原图。
            GameItem item = ItemDirectory.CreateEmptyItem()
                .SetSpriteAndShapeFromMod(modId, "sam_gao_card")
                .SetName(Loc(modId, "item_sam_card_name"));
            item.flavorText = Loc(modId, "item_sam_card_flavor");
            item.unitValue = 0L;
            item.SetGameItemType("DOCUMENT");
            item.EnableTag("IMPORTANT_TAG");
            AudioHelper.InitCartonCard(item);
            item.mayActivateSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) => true;
            item.canActivateSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) => true;
            item.onActivateSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) =>
            {
                MyFirstMod.Npc.Victor.OnCardUsed(modId);
                MyFirstMod.Npc.SamCardView.Open(modId);
            };
            return item;
        }

        // ---------------- 机器 ----------------
        // 机器的窗口与行为在 Machines/MachineBuilder.cs 里按 ID 分发；
        // 面板顺序 = 存档槽位顺序，一旦发布只能在末尾追加，所以窗口在工厂里一次建全。
        private static void RegisterMachines(ModItemDirectory directory, string modId)
        {
            foreach (MachineInfo machine in ModItemIds.Machines)
            {
                MachineInfo captured = machine;
                directory.Add(captured.Id, () => MachineBuilder.Create(modId, captured));
            }
        }

        // ---------------- 纸张 ----------------
        private static void RegisterPapers(ModItemDirectory directory, string modId)
        {
            foreach (PaperRecipe recipe in ModItemIds.PaperRecipes)
            {
                PaperRecipe captured = recipe;
                directory.Add(captured.PaperId, () => CreatePaper(modId, captured));
            }
        }

        private static GameItem CreatePaper(string modId, PaperRecipe recipe)
        {
            GameItem item = ItemDirectory.CreateEmptyItem()
                .SetName(Loc(modId, PaperNameKey(recipe.Grade)))
                .SetSpriteAndShapeFromMod(modId, ModItemIds.PaperSpriteKey(recipe.Grade));

            item.shortDescription = Loc(modId, PaperDescKey(recipe.Grade));
            item.unitValue = recipe.UnitValue;
            item.SetType("MATERIAL_TAG");
            item.SetGameItemType(TypeHelper.MATERIAL);
            item.EnableTag(ModItemTags.Paper);
            return item;
        }

        private static string PaperNameKey(PaperGrade grade)
        {
            switch (grade)
            {
                case PaperGrade.Rough: return "item_paper_rough_name";
                case PaperGrade.Security: return "item_paper_security_name";
                default: return "item_paper_polymer_name";
            }
        }

        private static string PaperDescKey(PaperGrade grade)
        {
            switch (grade)
            {
                case PaperGrade.Rough: return "item_paper_rough_desc";
                case PaperGrade.Security: return "item_paper_security_desc";
                default: return "item_paper_polymer_desc";
            }
        }

        // ---------------- 刻版 ----------------
        private static void RegisterPlates(ModItemDirectory directory, string modId)
        {
            foreach (DenominationInfo denomination in ModItemIds.AllDenominationsForRegistration)
            {
                DenominationInfo captured = denomination;
                directory.Add(captured.PlateId, () => CreatePlate(modId, captured));
            }
        }

        private static GameItem CreatePlate(string modId, DenominationInfo denomination)
        {
            string label = DenominationLabel(modId, denomination);
            GameItem item = ItemDirectory.CreateEmptyItem()
                .SetName(denomination.Suffix == "limited"
                    ? Loc(modId, "item_plate_limited_name")
                    : Loc(modId, "item_plate_name", label))
                .SetSpriteAndShapeFromMod(modId, ModItemIds.PlateSpriteKey(denomination.Suffix));

            item.shortDescription = Loc(modId, "item_plate_desc", label);
            item.unitValue = denomination.PlatePrice;
            item.SetGameItemType(TypeHelper.TOOL);
            item.EnableTag(ModItemTags.Plate);
            // 所有刻版均有耐久：每印一批扣 1 点，用尽销毁，可在博士商店重新补货
            DurabilityHelper.InitItemWithDurability(item, ModBalance.PlateUses(denomination));
            return item;
        }

        /// <summary>刻版上的面额标签：普通面额直接印数字，限定版额外标出“限定”。</summary>
        private static string DenominationLabel(string modId, DenominationInfo denomination)
        {
            return denomination.Suffix == "limited"
                ? Loc(modId, "denom_limited")
                : denomination.FaceValue.ToString();
        }

        // ---------------- 油墨 ----------------
        private static void RegisterInks(ModItemDirectory directory, string modId)
        {
            foreach (InkRecipe recipe in ModItemIds.InkRecipes)
            {
                InkRecipe captured = recipe;
                directory.Add(captured.InkId, () => CreateInk(modId, captured));
            }
        }

        private static GameItem CreateInk(string modId, InkRecipe recipe)
        {
            GameItem item = ItemDirectory.CreateEmptyItem()
                .SetName(Loc(modId, InkNameKey(recipe.Grade)))
                // 直接用原版水瓶外形（bottled_water 的 750 mL 瓶），不占用自制贴图：
                // 液体颜色与液面高度由原版透明容器的“遮罩 + tint”绘制（见 InkHelper.InitCan）。
                // 四个等级共用同一瓶型与同一墨色，等级靠物品名/描述区分（原版水瓶也是靠扫描区分水质）。
                .SetSpriteAndShape(VanillaItemIds.WaterBottleAtlas, VanillaItemIds.WaterBottleSprite);

            item.shortDescription = Loc(modId, InkDescKey(recipe.Grade));
            item.unitValue = recipe.UnitValue;
            // 刻意不用 WATER / HOUSEHOLD_GOOD：否则原版“想买水的客人”会把油墨罐当水买走
            item.SetType("MATERIAL_TAG");
            item.SetGameItemType(TypeHelper.MATERIAL);
            item.EnableTag(ModItemTags.InkCan);

            // 一罐新墨就是满的：容量走配置，机器按印位（每印位 10 mL）扣减
            int capacityMl = ModBalance.InkCanCapacityMl;
            InkHelper.InitCan(item, capacityMl);
            InkHelper.WriteMl(item, capacityMl);
            return item;
        }

        private static string InkNameKey(InkGrade grade)
        {
            switch (grade)
            {
                case InkGrade.Poor: return "item_ink_poor_name";
                case InkGrade.Normal: return "item_ink_normal_name";
                case InkGrade.High: return "item_ink_high_name";
                default: return "item_ink_color_name";
            }
        }

        private static string InkDescKey(InkGrade grade)
        {
            switch (grade)
            {
                case InkGrade.Poor: return "item_ink_poor_desc";
                case InkGrade.Normal: return "item_ink_normal_desc";
                case InkGrade.High: return "item_ink_high_desc";
                default: return "item_ink_color_desc";
            }
        }

        // ---------------- 单张假钞 ----------------
        private static void RegisterNotes(ModItemDirectory directory, string modId)
        {
            foreach (DenominationInfo denomination in ModItemIds.AllDenominationsForRegistration)
            {
                foreach (CashQuality quality in ModItemIds.Qualities)
                {
                    DenominationInfo capturedDenomination = denomination;
                    CashQuality capturedQuality = quality;
                    string id = ModItemIds.NoteId(capturedDenomination, capturedQuality);
                    directory.Add(id, () => CreateNote(modId, capturedDenomination, capturedQuality));
                }
            }
        }

        private static GameItem CreateNote(string modId, DenominationInfo denomination, CashQuality quality)
        {
            string qualityName = Loc(modId, QualityNameKey(quality));
            string noteName = denomination.Suffix == "limited"
                ? Loc(modId, "item_note_limited_name", qualityName)
                : Loc(modId, "item_note_name", denomination.FaceValue, qualityName);
            GameItem item = ItemDirectory.CreateEmptyItem()
                .SetName(noteName)
                .SetSpriteAndShapeFromMod(modId, ModItemIds.NoteSpriteKey(denomination.Suffix));

            item.shortDescription = Loc(modId, "item_note_desc", qualityName);
            // 售价 = 面额 × 品质折扣，取 5 的整数，永不超过面额（MOD_PLAN 10.6）
            item.unitValue = ModBalance.NoteUnitValue(denomination, quality);
            // 假钞按“材料”归类，和金属锭完全一致（原版 metal_ingot：SetType("MATERIAL_TAG") + SetGameItemType("MATERIAL")）。
            // 之前挂 BASIC_MATERIAL 会被商店当成粗料，工艺品类收购价/寄售位都按低档处理；
            // 现在按 MATERIAL 归类，商人会当作正经材料收货，也不会被“想买水的客人”之类误认。
            item.SetType("MATERIAL_TAG");
            item.SetGameItemType(TypeHelper.MATERIAL);
            if (denomination.Suffix == "limited")
            {
                // 限定钞票额外带奢侈品标签
                item.EnableTag("LUXURY_ITEM");
            }

            // 违禁品等级：劣/普/高 = 1/2/3；顶级不加违禁标签，可以合法流通
            int contrabandLevel = ModItemIds.ContrabandLevel(quality);
            if (contrabandLevel > 0)
            {
                ContrabandHelper.InitContrabandItem(item, contrabandLevel);
            }

            item.EnableTag(ModItemTags.Cash);
            ApplyFixedPriceFeature(item);
            return item;
        }

        // ---------------- 打包链（散叠 / 捆 / 盒 / 提箱） ----------------

        /// <summary>
        /// 4 个形态 × 5 面额 × 4 品质 = 80 个 ID（MOD_PLAN Phase 2）。
        /// 贴图只按“形态 + 面额”区分（品质体现在名字与售价上），所以 80 个 ID 共用 24 张贴图。
        /// </summary>
        private static void RegisterPacks(ModItemDirectory directory, string modId)
        {
            foreach (CashForm form in ModItemIds.AllPackForms)
            {
                foreach (DenominationInfo denomination in ModItemIds.AllDenominationsForRegistration)
                {
                    foreach (CashQuality quality in ModItemIds.Qualities)
                    {
                        // 闭包捕获：循环变量必须复制一份，否则工厂延迟调用时拿到的都是最后一次的值
                        CashForm capturedForm = form;
                        DenominationInfo capturedDenomination = denomination;
                        CashQuality capturedQuality = quality;
                        directory.Add(
                            ModItemIds.PackId(capturedForm, capturedDenomination, capturedQuality),
                            () => CreatePack(modId, capturedForm, capturedDenomination, capturedQuality));
                    }
                }
            }
        }

        private static GameItem CreatePack(string modId, CashForm form, DenominationInfo denomination,
            CashQuality quality)
        {
            string qualityName = Loc(modId, QualityNameKey(quality));
            string packName = denomination.Suffix == "limited"
                ? Loc(modId, PackLimitedNameKey(form), qualityName)
                : Loc(modId, PackNameKey(form), denomination.FaceValue, qualityName);
            GameItem item = ItemDirectory.CreateEmptyItem()
                .SetName(packName)
                .SetSpriteAndShapeFromMod(modId, ModItemIds.PackSpriteKey(form, denomination.Suffix));

            // 描述里带上内含张数，玩家不必自己算“一盒到底几张”
            item.shortDescription = Loc(modId, "item_pack_desc",
                ModItemIds.NotesInside(form), qualityName);
            item.unitValue = ModItemIds.PackUnitValue(denomination, quality, form);
            // 与散钞保持一致：当材料而不是奢侈品，商店才会当作普通货物收购/寄售
            item.SetType("MATERIAL_TAG");
            item.SetGameItemType(TypeHelper.MATERIAL);
            if (denomination.Suffix == "limited")
            {
                item.EnableTag("LUXURY_ITEM");
            }

            // 打包物形状显式写死，不跟贴图 alpha 采样走：
            // 散叠 2×1 / 捆 2×2 / 盒 3×2 / 提箱 3×3，与贴图像素尺寸一一对应。
            // 之前只有提箱写了形状，盒子按 alpha 采样会少一行，摆进背包就缺一角。
            ModItemIds.PackGridSize(form, out int packWidth, out int packHeight);
            item.SetShape(new GridShapeBuilder(packWidth, packHeight).SetDataFill(1).Build());

            // 双击打开的内部格子：类似“一包营养果”，每一级只装下一级（散叠→捆→盒→提箱）
            PackContentsHelper.Init(item, form, denomination, quality);

            // 违禁等级与单张一致：劣/普/高 = 1/2/3，顶级不加违禁标签
            int contrabandLevel = ModItemIds.ContrabandLevel(quality);
            if (contrabandLevel > 0)
            {
                ContrabandHelper.InitContrabandItem(item, contrabandLevel);
            }

            item.EnableTag(ModItemTags.Cash);
            ApplyFixedPriceFeature(item);
            return item;
        }

        private static string PackNameKey(CashForm form)
        {
            switch (form)
            {
                case CashForm.Stack: return "item_pack_stack_name";
                case CashForm.Bundle: return "item_pack_bundle_name";
                case CashForm.Box: return "item_pack_box_name";
                default: return "item_pack_case_name";
            }
        }

        private static string PackLimitedNameKey(CashForm form)
        {
            switch (form)
            {
                case CashForm.Stack: return "item_pack_stack_limited_name";
                case CashForm.Bundle: return "item_pack_bundle_limited_name";
                case CashForm.Box: return "item_pack_box_limited_name";
                default: return "item_pack_case_limited_name";
            }
        }

        private static string QualityNameKey(CashQuality quality)
        {
            switch (quality)
            {
                case CashQuality.Poor: return "quality_poor";
                case CashQuality.Normal: return "quality_normal";
                case CashQuality.High: return "quality_high";
                default: return "quality_top";
            }
        }

        /// <summary>
        /// 售价封顶保护（MOD_PLAN 第十三节）：给物品挂一个 0 值的 retailMarkUp 特性。
        /// GameItem.GetCurrentValue 只要发现物品自带 retailMarkUp，就会跳过通用零售加成；
        /// 而两个 modifier 都设为 0，保证曝光前（读 preExposeValueModifier）与曝光后
        /// （读 valueModifier）都是 +0%，最终售价不会超过面额。
        /// </summary>
        private static void ApplyFixedPriceFeature(GameItem item)
        {
            ItemFeature fixedPrice = new ItemFeature(ItemFeature.FeatureType.TemporarySelling);
            fixedPrice.identifier = "retailMarkUp"; // 名字必须与 GameItem 里的判断完全一致
            fixedPrice.category = "retailMarkUp";
            fixedPrice.valueStage = ItemFeature.ValueStage.Market;
            fixedPrice.SetValueModifier(0);
            fixedPrice.SetPreExposedValueMod(0);
            fixedPrice.isFeatureMatch = true;
            fixedPrice.SetPublicHidden(true); // 不在工具提示里显示成“零售加成”
            fixedPrice.SetPublicDisplay("");
            item.AddItemFeature(fixedPrice);
        }

        /// <summary>本地化查询：模组 ID + 键，缺失时返回键本身（原生行为）。</summary>
        private static string Loc(string modId, string key, params object[] args)
        {
            return ModHelper.GetLocalized(modId, key, args);
        }
    }
}
