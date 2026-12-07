using System;
using HarmonyLib;
using MyFirstMod.Content;
using UnityEngine;

namespace MyFirstMod.Npc
{
    /// <summary>
    /// “灰手套”维克托（Victor）NPC 与电话系统：
    /// - 解锁王尔德人脉节点（WildeNetwork.VictorUpgradeId）后，向 PlayerStore.PhoneClientDict 注册维克托号码。
    /// - 向 PhoneClientList.DialogFuncs 注册电话对话：
    ///   1) 呼叫维克托上门收购假钞（受通缉值影响，>=80 时暂避风头）
    ///   2) 查询当前风声（通缉值）与花钱消灾
    /// </summary>
    internal static class Victor
    {
        public const long VictorPhoneId = 900421001L;
        public const long VictorPhoneNumber = 8813;
        public const string DialogKey = "counterfeit_victor_dialog";
        public const string ClientId = "counterfeit_sam_gao";
        private const string NameLocId = "sam_gao_name";
        private const string WantedKey = "victor_wanted_level";
        private const string PendingVisitKey = "victor_pending_visit";
        private const string CooldownDaysKey = "victor_cooldown_days";
        private const string VisitCountKey = "victor_visit_count";
        private const string TotalSoldKey = "victor_total_sold";
        private const string CardGivenKey = "sam_gao_card_given";

        public const int BaseMinBudget = 1500;
        public const int BaseMaxBudget = 3000;
        public const int BaseCooldownDays = 4;
        public const int PhoneExtraCooldownDays = 2;

        private static bool dialogRegistered;
        private static bool hooksInstalled;
        private static bool namePatched;

        public static void EnsureRegistered(string modId)
        {
            RegisterDialogOnce(modId);
            if (!IsBrokerUnlocked())
            {
                return;
            }
            EnsurePhoneClientInStore(modId);
            InstallHooks(modId);
            GiveCardIfMissing(modId);
        }

        public static void Shutdown()
        {
            if (!hooksInstalled)
            {
                return;
            }
            ModHook.OnGenerateCustomerNormal -= OnCustomers;
            ModHook.OnGameLoadedLate -= OnGameLoadedLate;
            ModHook.OnWakingUpEarly -= OnWakingUp;
            hooksInstalled = false;
        }

        private static void InstallHooks(string modId)
        {
            InstallNamePatch();
            if (StoreClientListDict.storeClientDict != null &&
                !StoreClientListDict.storeClientDict.ContainsKey(ClientId))
            {
                StoreClientListDict.storeClientDict[ClientId] = () => CreateVisitor(modId);
            }
            if (hooksInstalled)
            {
                return;
            }
            ModHook.OnGenerateCustomerNormal += OnCustomers;
            ModHook.OnGameLoadedLate += OnGameLoadedLate;
            ModHook.OnWakingUpEarly += OnWakingUp;
            hooksInstalled = true;
        }

        private static void OnWakingUp()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data != null &&
                    data.TryGetValue(PendingVisitKey, out string val) &&
                    val == "wait_day")
                {
                    // 昨天预约的“第二天来”，醒来后才翻成今天可生成
                    data[PendingVisitKey] = "1";
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// 电话抬头和电话簿用的是原版 ClientName 表，不读模组 CSV。
        /// 枪匠模组同样补丁 GetLocalizedClientName，否则名字会变成英文的缺译提示。
        /// </summary>
        private static void InstallNamePatch()
        {
            if (namePatched)
            {
                return;
            }
            try
            {
                var harmony = new Harmony("com.myfirstmod.samgao.name");
                var method = AccessTools.Method(typeof(LocHelper), "GetLocalizedClientName", new[] { typeof(string) });
                if (method != null)
                {
                    harmony.Patch(
                        method,
                        prefix: new HarmonyMethod(typeof(Victor), nameof(ClientNamePrefix)));
                }
                var buyingMethod = AccessTools.Method(typeof(StoreClient), "IsClientBuyingThisItem",
                    new[] { typeof(GameItem), typeof(bool) });
                if (buyingMethod != null)
                {
                    harmony.Patch(
                        buyingMethod,
                        postfix: new HarmonyMethod(typeof(Victor), nameof(BuyingFilterPostfix)));
                }
                var priceMethod = AccessTools.Method(typeof(GameItem), "GetNegociatedValue", Type.EmptyTypes);
                if (priceMethod != null)
                {
                    harmony.Patch(
                        priceMethod,
                        postfix: new HarmonyMethod(typeof(Victor), nameof(NegociatedValuePostfix)));
                }
                // 小偷 NPC 掉落限定版刻版（解锁地下印钞后，按 ModBalance.LimitedDropRate 概率带货上门）
                foreach (string thiefMethodName in new[] { "CreateThief", "CreatePettyThief" })
                {
                    var thiefMethod = AccessTools.Method(typeof(StoreClientList), thiefMethodName, Type.EmptyTypes);
                    if (thiefMethod != null)
                    {
                        harmony.Patch(
                            thiefMethod,
                            postfix: new HarmonyMethod(typeof(Victor), nameof(ThiefDropPostfix)));
                    }
                }
                namePatched = true;
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("Sam Gao name patch failed: " + ex.Message);
            }
        }

        private static void BuyingFilterPostfix(StoreClient __instance, GameItem gameItem, ref bool __result)
        {
            if (__instance != null && __instance.identifier == ClientId)
            {
                // 平板 UI 靠 CONTRABAND 标签显示“意愿物品：违禁品”，实际收货仍只收假钞
                __result = gameItem != null && gameItem.IsTag(ModItemTags.Cash);
            }
        }

        private static void NegociatedValuePostfix(GameItem __instance, ref long __result)
        {
            if (__instance == null || __result <= 0 || !__instance.IsTag(ModItemTags.Cash))
            {
                return;
            }
            StoreClient currentClient = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
            if (currentClient == null || currentClient.identifier != ClientId)
            {
                return;
            }
            // 只有限定版假钞（含散钞与各类包装）按 100% 等值收购，普通假钞一律按配置的折扣（默认 80%）收购
            if (IsLimitedCash(__instance))
            {
                return;
            }
            int rate = Math.Clamp(ModBalance.VictorBuyRatePercent, 1, 100);
            __result = Math.Max(1L, (long)Math.Round(__result * (rate / 100.0)));
        }

        private static bool IsLimitedCash(GameItem item)
        {
            string id = item?.identifier;
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }
            return id.Contains("_limited_") || id.EndsWith("_limited", StringComparison.Ordinal);
        }

        private static void ThiefDropPostfix(StoreClient __result)
        {
            if (__result?.mainDialogue == null)
            {
                return;
            }
            Dialogue tail = __result.mainDialogue;
            while (tail.nextDialogue != null && tail.endAction == null)
            {
                tail = tail.nextDialogue;
            }
            tail.endAction = (Action)Delegate.Combine(tail.endAction, (Action)(() =>
            {
                if (!WildeNetwork.IsShopUnlocked() || PlayerStore.Instance == null)
                {
                    return;
                }
                if (RNG.Roll(ModBalance.LimitedDropRatePercent))
                {
                    PlayerStore.Instance.AddDirectSellingItemToTable(
                        ModItemIds.PlateId("limited"), isOwend: false, isStolen: true);
                }
            }));
        }

        private static bool ClientNamePrefix(string key, ref string __result)
        {
            if (key != NameLocId)
            {
                return true;
            }
            string modId = ModEntry.Instance?.Manifest?.ID;
            __result = string.IsNullOrEmpty(modId) ? "灰手套 · 山姆高" : ModHelper.GetLocalized(modId, NameLocId);
            return false;
        }

        private static void OnGameLoadedLate()
        {
            string modId = ModEntry.Instance?.Manifest?.ID;
            if (!string.IsNullOrEmpty(modId))
            {
                GiveCardIfMissing(modId);
            }
        }

        private static void OnCustomers(StoreClientManager manager)
        {
            if (manager == null || !HasPendingVisit())
            {
                return;
            }
            SetPendingVisit(false);
            string modId = ModEntry.Instance?.Manifest?.ID ?? "";
            // AddNextClient 插到队列最前，开门第一个见到的就是他。
            manager.AddNextClient(CreateVisitor(modId));
        }

        /// <summary>人脉节点买下之后才发名片、才占号码。没买之前电话簿里不该出现他。</summary>
        private static bool IsBrokerUnlocked()
        {
            try
            {
                return ModHelper.IsNetworkUpgradeUnlocked(WildeNetwork.VictorUpgradeId);
            }
            catch
            {
                return false;
            }
        }

        public static int GetWantedLevel()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data != null &&
                    data.TryGetValue(WantedKey, out string val) &&
                    int.TryParse(val, out int level))
                {
                    return Math.Clamp(level, 0, 100);
                }
            }
            catch
            {
            }
            return 0;
        }

        public static void AddWantedLevel(int delta)
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data == null) return;
                int next = Math.Clamp(GetWantedLevel() + delta, 0, 100);
                data[WantedKey] = next.ToString();
            }
            catch
            {
            }
        }

        public static bool HasPendingVisit()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                return data != null &&
                       data.TryGetValue(PendingVisitKey, out string val) &&
                       val == "1";
            }
            catch
            {
                return false;
            }
        }

        public static bool IsWaitingForTomorrow()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                return data != null &&
                       data.TryGetValue(PendingVisitKey, out string val) &&
                       val == "wait_day";
            }
            catch
            {
                return false;
            }
        }

        public static void SetPendingVisit(bool pending)
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data == null) return;
                data[PendingVisitKey] = pending ? "wait_day" : "0";
            }
            catch
            {
            }
        }

        private static void RegisterDialogOnce(string modId)
        {
            if (dialogRegistered)
            {
                return;
            }
            try
            {
                if (PhoneClientList.DialogFuncs != null && !PhoneClientList.DialogFuncs.ContainsKey(DialogKey))
                {
                    PhoneClientList.DialogFuncs[DialogKey] = client => ShowVictorPhoneDialog(modId, client);
                }
                dialogRegistered = true;
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("Victor.RegisterDialogOnce failed: " + ex.Message);
            }
        }

        public static void EnsurePhoneClientInStore(string modId)
        {
            try
            {
                if (PlayerStore.Instance == null || PlayerStore.Instance.PhoneClientDict == null)
                {
                    return;
                }
                if (!PlayerStore.Instance.PhoneClientDict.ContainsKey(VictorPhoneNumber))
                {
                    // 默认构造是 NotResponding，原版 HandleCall 对这个状态直接播“无人接听”。
                    // 矿商解锁时写成 Introduction，电话才能打通；名片用过之后再改成 Regular 并进电话簿。
                    var client = new StorePhoneClient
                    {
                        phoneClientType = StorePhoneClient.PhoneClientType.Supplier,
                    displayName = ModHelper.GetLocalized(modId, NameLocId),
                    locID = NameLocId,
                        dialogFuncId = DialogKey,
                        cooldownDuration = BaseCooldownDays,
                        phoneState = StorePhoneClient.PhoneState.Introduction
                    };
                    PlayerStore.Instance.PhoneClientDict[VictorPhoneNumber] = client;
                    ModEntry.Instance?.Log?.Log("Sam Gao phone registered: 8813");
                }
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("Victor.EnsurePhoneClientInStore failed: " + ex.Message);
            }
            RepairStuckClient(modId);
        }

        /// <summary>旧档里已经写进去的联系人停在 NotResponding，读档时抬到能接电话的状态。</summary>
        private static void RepairStuckClient(string modId)
        {
            try
            {
                if (PlayerStore.Instance?.PhoneClientDict == null ||
                    !PlayerStore.Instance.PhoneClientDict.TryGetValue(VictorPhoneNumber, out var client) ||
                    client == null)
                {
                    return;
                }
                client.dialogFuncId = DialogKey;
                client.cooldownDuration = BaseCooldownDays;
                client.locID = NameLocId;
                client.displayName = ModHelper.GetLocalized(modId, NameLocId);
                // 电话簿只在真正打通过之后出现。解锁或看过名片都不算。
                if (!HasCalled())
                {
                    client.dialedBefore = false;
                    if (client.phoneState != StorePhoneClient.PhoneState.Cooldown)
                    {
                        client.phoneState = StorePhoneClient.PhoneState.Introduction;
                    }
                }
            }
            catch
            {
            }
        }

        private static bool HasCalled()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                return data != null && data.TryGetValue(CardGivenKey, out string val) && val == "called";
            }
            catch
            {
                return false;
            }
        }

        private static bool HasUsedCard()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                return data != null && data.TryGetValue(CardGivenKey, out string val) && val == "used";
            }
            catch
            {
                return false;
            }
        }

        /// <summary>解锁中间人时发一张名片。发过就记标记，避免每次读档再塞一张。</summary>
        private static void GiveCardIfMissing(string modId)
        {
            try
            {
                if (!IsBrokerUnlocked())
                {
                    return;
                }
                var data = PlayerStore.Instance?.ModData();
                if (data == null)
                {
                    return;
                }
                // 只要已经发放/查看/拨打过，就不再重复塞名片，避免每次读档重刷
                if (data.TryGetValue(CardGivenKey, out string cardStatus) &&
                    (cardStatus == "placed" || cardStatus == "used" || cardStatus == "called"))
                {
                    return;
                }
                if (PlayerStore.Instance.IsPlayerOwnThisItem(ModItemIds.SamCard))
                {
                    data[CardGivenKey] = "placed";
                    return;
                }
                if (EmporiumEntry.Instance == null)
                {
                    return;
                }
                GameItem card = DirectoryMaster.Item(ModItemIds.SamCard);
                if (card == null)
                {
                    return;
                }
                GeneralHelper.SetItemOwned(card, true);
                GraphUtils.TryAcceptAll(EmporiumEntry.Instance.backInvinvElement, card, -1);
                if (card.parentInventory == null)
                {
                    GraphUtils.EmporiumTryAdd(card);
                }
                if (card.parentInventory != null)
                {
                    data[CardGivenKey] = "placed";
                    ModEntry.Instance?.Log?.Log("Sam Gao card placed on the back counter.");
                }
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("Victor.GiveCardIfMissing failed: " + ex.Message);
            }
        }

        private static StoreClient CreateVisitor(string modId)
        {
            string name = string.IsNullOrEmpty(modId)
                ? "灰手套 · 山姆高"
                : ModHelper.GetLocalized(modId, NameLocId);
            StoreClient client = new StoreClient();
            client.identifier = ClientId;
            client.displayName = name;
            RegisterPortrait(modId);
            client.spriteName = "sam_gao_npc_full";
            client.clientFaction = "FACTION_BLACK_MARKET";
            client.clientIntent = StoreClient.ClientIntent.BUY;
            client.isBargainAvailable = true;
            client.AcceptingContrabandOverride = true;
            // NegociationUIManager 只展示 TypeHelper.ALL_TYPES_LIST 里的标签，加 CONTRABAND 才会显示“意愿物品：违禁品”
            // 实际可收购物品由 BuyingFilterPostfix 限制为只收假钞
            client.clientBuyingTagList.Add("CONTRABAND");
            client.clientBuyingTagList.Add(ModItemTags.Cash);
            client.SetBudget(GetVisitBudget());
            RecordVisit();
            int cashSnapshot = PlayerStore.Instance != null ? PlayerStore.Instance.playerCash : 0;
            client.onDealAccepted += () =>
            {
                int nowCash = PlayerStore.Instance != null ? PlayerStore.Instance.playerCash : cashSnapshot;
                int dealAmount = Math.Max(0, nowCash - cashSnapshot);
                cashSnapshot = nowCash;
                if (dealAmount > 0)
                {
                    AddTotalSold(dealAmount);
                }
            };
            string hello = string.IsNullOrEmpty(modId)
                ? "货呢？摆到柜台上我看看。"
                : ModHelper.GetLocalized(modId, "sam_gao_visit_normal");
            client.mainDialogue.SetText(name, hello);
            client.AddBasicDialog();
            client.CompleteClientCreation(false);
            return client;
        }

        /// <summary>
        /// 客人立绘只查 SpriteDict，不查模组贴图。进店前把全身像塞进字典，否则会落到随机拾荒者。
        /// </summary>
        private static Sprite FitClientSprite(Sprite source)
        {
            try
            {
                // 尺寸、pixelsPerUnit 和 pivot 都跟原版客人立绘保持 1:1 一致，底边才能贴紧柜台不浮空。
                // 为了缩小人物同时不让底边离柜台浮起，把人物画在画布下方 74%，上方 26% 留透明。
                Sprite sample = SampleVanillaClient();
                int dstH = sample != null ? Mathf.RoundToInt(sample.rect.height) : 96;
                float ppu = sample != null ? sample.pixelsPerUnit : 1f;
                Vector2 pivot = sample != null ? sample.pivot / sample.rect.size : new Vector2(0.5f, 0f);
                if (dstH < 32)
                {
                    dstH = 96;
                }

                Color[] pixels = ReadSpritePixels(source, out int srcW, out int srcH);
                if (pixels == null || srcH <= 0)
                {
                    return source;
                }
                Color backdrop = pixels[0];
                bool hasOpaqueBackdrop = backdrop.a > 0.5f;
                int charH = Math.Max(1, Mathf.RoundToInt(dstH * 0.74f));
                int dstW = Math.Max(1, srcW * charH / srcH);
                Texture2D scaled = new Texture2D(dstW, dstH, TextureFormat.RGBA32, false);
                scaled.filterMode = FilterMode.Point;
                Color[] clear = new Color[dstW * dstH];
                scaled.SetPixels(clear);
                for (int y = 0; y < charH; y++)
                {
                    int sy = y * srcH / charH;
                    for (int x = 0; x < dstW; x++)
                    {
                        int sx = x * srcW / dstW;
                        Color color = pixels[sy * srcW + sx];
                        if (hasOpaqueBackdrop &&
                            Mathf.Abs(color.r - backdrop.r) < 0.08f &&
                            Mathf.Abs(color.g - backdrop.g) < 0.08f &&
                            Mathf.Abs(color.b - backdrop.b) < 0.08f)
                        {
                            color.a = 0f;
                        }
                        scaled.SetPixel(x, y, color);
                    }
                }
                scaled.Apply();
                return Sprite.Create(scaled, new Rect(0, 0, dstW, dstH), pivot, ppu);
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("Sam Gao portrait scale failed: " + ex.Message);
                return source;
            }
        }

        private static Sprite SampleVanillaClient()
        {
            if (SpriteDict.Instance?.spriteDictionary == null)
            {
                return null;
            }
            foreach (Sprite sprite in SpriteDict.Instance.spriteDictionary.Values)
            {
                if (sprite != null && sprite.rect.height >= 48f)
                {
                    return sprite;
                }
            }
            return null;
        }

        /// <summary>模组贴图经常不可读，GetPixels 会失败，改用临时 RenderTexture 把像素读出来。</summary>
        private static Color[] ReadSpritePixels(Sprite source, out int width, out int height)
        {
            Rect rect = source.textureRect;
            width = Mathf.RoundToInt(rect.width);
            height = Mathf.RoundToInt(rect.height);
            try
            {
                return source.texture.GetPixels(Mathf.RoundToInt(rect.x), Mathf.RoundToInt(rect.y), width, height);
            }
            catch
            {
            }
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source.texture, rt);
                RenderTexture.active = rt;
                Texture2D readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readable.Apply();
                return readable.GetPixels();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void RegisterPortrait(string modId)
        {
            try
            {
                if (SpriteDict.Instance?.spriteDictionary == null)
                {
                    return;
                }
                Sprite portrait = CustomUIManager.Instance?.GetModSprite(modId, "sam_gao_npc_full", true);
                if (portrait != null)
                {
                    // 原图 864×1152，按原尺寸塞进客人立绘会顶出屏幕。缩到大约 280 像素高。
                    // 每次覆盖：上一版缩到 280 仍偏大，店内立绘大约一百像素高。
                    SpriteDict.Instance.spriteDictionary["sam_gao_npc_full"] = FitClientSprite(portrait);
                }
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("Sam Gao portrait register failed: " + ex.Message);
            }
        }

        /// <summary>双击名片：写进电话簿。ShownInPhoneBook 要求 Regular/Cooldown 且 dialedBefore。</summary>
        public static void OnCardUsed(string modId)
        {
            try
            {
                EnsurePhoneClientInStore(modId);
                var data = PlayerStore.Instance?.ModData();
                if (data != null)
                {
                    data[CardGivenKey] = "used";
                }
                if (PlayerStore.Instance.PhoneClientDict.TryGetValue(VictorPhoneNumber, out var client) && client != null)
                {
                    // 看过名片只能拨号，不能进电话簿。拨通时游戏自己把 dialedBefore 写成 true。
                    client.dialedBefore = false;
                    client.phoneState = StorePhoneClient.PhoneState.Introduction;
                }
                ModEntry.Instance?.Log?.Log("Sam Gao card opened. Number 8813 can be dialed.");
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("Victor.OnCardUsed failed: " + ex.Message);
            }
        }

        private static void EndCall()
        {
            PhoneUIManager.Instance?.OnPhoneDialogEnd(true);
        }

        private static Dialogue ShowVictorPhoneDialog(string modId, StorePhoneClient client)
        {
            string name = client != null && !string.IsNullOrEmpty(client.displayName)
                ? client.displayName
                : ModHelper.GetLocalized(modId, "sam_gao_name");
            Dialogue dialogue = new Dialogue();
            if (client != null && client.phoneState == StorePhoneClient.PhoneState.Cooldown)
            {
                int days = Math.Max(1, client.currentCooldown);
                dialogue.SetText(name, ModHelper.GetLocalized(modId, "sam_gao_phone_cooldown", days))
                    .SetEndAction((Action)EndCall);
                return dialogue;
            }
            if (HasPendingVisit() || IsWaitingForTomorrow())
            {
                dialogue.SetText(name, ModHelper.GetLocalized(modId, "sam_gao_phone_pending"))
                    .SetEndAction((Action)EndCall);
                return dialogue;
            }

            dialogue.SetText(name, ModHelper.GetLocalized(modId, "sam_gao_phone_greet"));
            // 每个选项必须是新的 $ 物品。共用同一个物品时，点第二个会命中第一个，电话界面就卡住。
            // 挂断写在下一句的 EndAction 上，和原版矿商电话一样，不能在点选项的同一句里关电话。
            Dialogue visit = new Dialogue();
            visit.SetText("PLAYER", "上门收货");
            Dialogue hang = new Dialogue();
            hang.SetText("PLAYER", ModHelper.GetLocalized(modId, "sam_gao_phone_hangup"));
            dialogue.AddChoice(DirectoryMaster.Item("$"), "上门收货", "", visit, () =>
            {
                visit.NextDialogue()
                    .SetText(name, ModHelper.GetLocalized(modId, "sam_gao_phone_call_visit"))
                    .SetEndAction((Action)(() => FinishCall(client, scheduleVisit: true)));
            });
            dialogue.AddChoice(DirectoryMaster.Item("$"), ModHelper.GetLocalized(modId, "sam_gao_phone_hangup"), "", hang, () =>
            {
                hang.NextDialogue()
                    .SetText(name, ModHelper.GetLocalized(modId, "sam_gao_phone_bye"))
                    .SetEndAction((Action)(() => FinishCall(client, scheduleVisit: false)));
            });
            return dialogue;
        }

        /// <summary>上门才进冷却。挂断和打听风声只把号码写入电话簿。</summary>
        private static void FinishCall(StorePhoneClient client, bool scheduleVisit)
        {
            if (scheduleVisit)
            {
                SetPendingVisit(true);
            }
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data != null)
                {
                    data[CardGivenKey] = "called";
                }
            }
            catch
            {
            }
            if (client != null)
            {
                client.dialedBefore = true;
                if (scheduleVisit)
                {
                    client.UseService();
                }
                else if (client.phoneState != StorePhoneClient.PhoneState.Cooldown)
                {
                    client.phoneState = StorePhoneClient.PhoneState.Regular;
                }
            }
            EndCall();
        }

        public static int GetVisitCount()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data != null &&
                    data.TryGetValue(VisitCountKey, out string val) &&
                    int.TryParse(val, out int visits))
                {
                    return Math.Max(0, visits);
                }
            }
            catch
            {
            }
            return 0;
        }

        private static void RecordVisit()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data != null)
                {
                    data[VisitCountKey] = (GetVisitCount() + 1).ToString();
                }
            }
            catch
            {
            }
        }

        public static long GetTotalSold()
        {
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data != null &&
                    data.TryGetValue(TotalSoldKey, out string val) &&
                    long.TryParse(val, out long total))
                {
                    return Math.Max(0L, total);
                }
            }
            catch
            {
            }
            return 0L;
        }

        private static void AddTotalSold(int amount)
        {
            if (amount <= 0)
            {
                return;
            }
            try
            {
                var data = PlayerStore.Instance?.ModData();
                if (data != null)
                {
                    data[TotalSoldKey] = (GetTotalSold() + amount).ToString();
                }
            }
            catch
            {
            }
        }

        public static int GetVisitBudget()
        {
            int wanted = GetWantedLevel();
            int visits = GetVisitCount();
            long totalSold = GetTotalSold();

            // 随灰手套上门次数与累计交易金额增长携带资金（不再按天增长）
            long growthFromSales = totalSold * ModBalance.VictorBudgetGrowthSalePercent / 100L;
            long rawMax = (long)ModBalance.VictorBaseBudget
                + (long)visits * ModBalance.VictorBudgetGrowthPerVisit
                + growthFromSales;
            int maxBudget = (int)Math.Clamp(rawMax, BaseMinBudget, 1000000L);
            int minBudget = Math.Max(BaseMinBudget, maxBudget / 2);

            // 通缉值越高，携带资金越保守
            float ratio = 1f - (wanted / 200f);
            int budget = (int)(maxBudget * ratio);
            return Math.Clamp(budget, minBudget, maxBudget);
        }

        public static int GetCooldownDays()
        {
            var data = PlayerStore.Instance?.ModData();
            if (data != null && data.TryGetValue(CooldownDaysKey, out string val) && int.TryParse(val, out int days))
            {
                return Math.Max(0, days);
            }
            return 0;
        }

        public static void SetCooldownDays(int days)
        {
            var data = PlayerStore.Instance?.ModData();
            if (data != null)
            {
                data[CooldownDaysKey] = Math.Max(0, days).ToString();
            }
        }
    }
}
