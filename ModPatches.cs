using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KMod;
using UnityEngine;

namespace SmartCritterSensor
{
    public sealed class Mod : UserMod2
    {
        public static string ModDir { get; private set; }

        public override void OnLoad(Harmony harmony)
        {
            ModDir = path;
            base.OnLoad(harmony);
            STRINGS.RegisterAndLoadTranslations(ModDir);
        }
    }

    [HarmonyPatch(typeof(Localization), nameof(Localization.Initialize))]
    internal static class Patch_Localization_Initialize
    {
        private static void Postfix()
        {
            STRINGS.RegisterAndLoadTranslations(Mod.ModDir);
        }
    }

    /// <summary>
    /// 0. 将「精准拾蛋清扫器」注册到「运输」建筑栏（紧跟原版自动清扫器之后）与「固体运输」科技，
    ///    并为其建造栏、科技树、详情卡与百科提供牧场翠绿（Ranch Emerald）UI 图标。
    /// </summary>
    [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
    internal static class Patch_GeneratedBuildings_LoadGeneratedBuildings
    {
        private static void Prefix()
        {
            STRINGS.RegisterAndLoadTranslations(Mod.ModDir);

            string subcat = FindPlanSubcategory("Conveyance", SolidTransferArmConfig.ID, "automated");
            ModUtil.AddBuildingToPlanScreen(
                "Conveyance",
                PrecisionEggSweeperConfig.ID,
                subcat,
                SolidTransferArmConfig.ID,
                ModUtil.BuildingOrdering.After);
        }

        private static string FindPlanSubcategory(HashedString category, string buildingId, string fallback)
        {
            if (TUNING.BUILDINGS.PLANORDER != null)
            {
                for (int i = 0; i < TUNING.BUILDINGS.PLANORDER.Count; i++)
                {
                    PlanScreen.PlanInfo planInfo = TUNING.BUILDINGS.PLANORDER[i];
                    if (planInfo.category != category || planInfo.buildingAndSubcategoryData == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < planInfo.buildingAndSubcategoryData.Count; j++)
                    {
                        if (planInfo.buildingAndSubcategoryData[j].Key == buildingId)
                        {
                            return planInfo.buildingAndSubcategoryData[j].Value;
                        }
                    }
                }
            }

            return fallback;
        }
    }

    [HarmonyPatch(typeof(BuildingDef), nameof(BuildingDef.GetUISprite))]
    internal static class Patch_BuildingDef_GetUISprite
    {
        private static void Postfix(BuildingDef __instance, ref Sprite __result)
        {
            if (__instance != null && __instance.PrefabID == PrecisionEggSweeperConfig.ID && __result != null)
            {
                __result = PrecisionEggSweeperVisualTint.GetOrCreateTintedUISprite(__result);
            }
        }
    }

    [HarmonyPatch(typeof(Def), nameof(Def.GetUISprite), new[] { typeof(object), typeof(string), typeof(bool) })]
    internal static class Patch_Def_GetUISprite
    {
        private static void Postfix(object item, ref Tuple<Sprite, Color> __result)
        {
            if (__result == null || __result.first == null || item == null)
            {
                return;
            }

            bool isEggSweeper = false;
            if (item is BuildingDef def)
            {
                isEggSweeper = def.PrefabID == PrecisionEggSweeperConfig.ID;
            }
            else if (item is GameObject go)
            {
                KPrefabID kpid = go.GetComponent<KPrefabID>();
                isEggSweeper = kpid != null && kpid.PrefabTag.Name == PrecisionEggSweeperConfig.ID;
            }

            if (isEggSweeper)
            {
                Sprite tinted = PrecisionEggSweeperVisualTint.GetOrCreateTintedUISprite(__result.first);
                if (tinted != null && !ReferenceEquals(tinted, __result.first))
                {
                    __result = new Tuple<Sprite, Color>(tinted, __result.second);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    internal static class Patch_Db_Initialize
    {
        private static void Postfix()
        {
            Tech tech = Db.Get().Techs.TryGet("SolidTransport") ?? Db.Get().Techs.Get("SolidTransport");
            if (tech != null && !tech.unlockedItemIDs.Contains(PrecisionEggSweeperConfig.ID))
            {
                tech.unlockedItemIDs.Add(PrecisionEggSweeperConfig.ID);
            }
        }
    }

    /// <summary>
    /// 1. 为小动物传感器挂载 CritterSensorTransitFilter 组件。
    /// </summary>
    [HarmonyPatch(typeof(LogicCritterCountSensorConfig), nameof(LogicCritterCountSensorConfig.DoPostConfigureComplete))]
    internal static class Patch_LogicCritterCountSensorConfig_DoPostConfigureComplete
    {
        private static void Postfix(GameObject go)
        {
            if (go != null)
            {
                go.AddOrGet<CritterSensorTransitFilter>();
            }
        }
    }

    /// <summary>
    /// 2. 拦截小动物传感器计数逻辑：当「忽略处于运输状态」开启时，排除被运输装载器存储
    ///    以及正在固体轨道上运输的小动物与蛋（保留自动清扫器抓取中的计数，避免传感器控制清扫器时中途断电扔蛋）。
    /// </summary>
    [HarmonyPatch(typeof(LogicCritterCountSensor), nameof(LogicCritterCountSensor.Sim200ms))]
    internal static class Patch_LogicCritterCountSensor_Sim200ms
    {
        private static readonly MethodInfo SwitchSetStateMethod =
            AccessTools.Method(typeof(Switch), "SetState", new[] { typeof(bool) });

        private static bool Prefix(
            LogicCritterCountSensor __instance,
            bool ___countCritters,
            bool ___countEggs,
            int ___countThreshold,
            bool ___activateOnGreaterThan,
            ref int ___currentCount,
            KSelectable ___selectable,
            ref Guid ___roomStatusGUID)
        {
            if (__instance == null)
            {
                return true;
            }

            CritterSensorTransitFilter filter = __instance.GetComponent<CritterSensorTransitFilter>();
            if (filter == null || !filter.ignoreInTransit)
            {
                // 未开启忽略选项时，走 100% 原版逻辑
                return true;
            }

            Room room = Game.Instance.roomProber.GetRoomOfGameObject(__instance.gameObject);
            if (room != null && room.cavity != null)
            {
                int count = 0;

                if (___countCritters && room.cavity.creatures != null)
                {
                    List<KPrefabID> creatures = room.cavity.creatures;
                    for (int i = 0; i < creatures.Count; i++)
                    {
                        if (!ConveyorTransitTracker.IsInTransit(creatures[i]))
                        {
                            count++;
                        }
                    }
                }

                if (___countEggs && room.cavity.eggs != null)
                {
                    List<KPrefabID> eggs = room.cavity.eggs;
                    for (int i = 0; i < eggs.Count; i++)
                    {
                        if (!ConveyorTransitTracker.IsInTransit(eggs[i]))
                        {
                            count++;
                        }
                    }
                }

                ___currentCount = count;
                bool active = ___activateOnGreaterThan
                    ? (___currentCount > ___countThreshold)
                    : (___currentCount < ___countThreshold);

                SwitchSetStateMethod?.Invoke(__instance, new object[] { active });

                if (___selectable != null && ___selectable.HasStatusItem(Db.Get().BuildingStatusItems.NotInAnyRoom))
                {
                    ___selectable.RemoveStatusItem(___roomStatusGUID);
                }
            }
            else
            {
                if (___selectable != null && !___selectable.HasStatusItem(Db.Get().BuildingStatusItems.NotInAnyRoom))
                {
                    ___roomStatusGUID = ___selectable.AddStatusItem(Db.Get().BuildingStatusItems.NotInAnyRoom);
                }

                SwitchSetStateMethod?.Invoke(__instance, new object[] { false });
            }

            return false;
        }
    }

    /// <summary>
    /// 3. 在原生小动物传感器侧边栏（CritterSensorSideScreen）中直接克隆增加第 3 个勾选框：
    ///    「忽略处于运输状态」。
    /// </summary>
    public sealed class CritterSensorSideScreenExtension : MonoBehaviour
    {
        private CritterSensorSideScreen screen;
        private KToggle ignoreTransitToggle;
        private KImage ignoreTransitCheckmark;
        private LocText ignoreTransitLabel;
        private ToolTip ignoreTransitTooltip;
        private bool initialized;

        public void EnsureInitialized(
            CritterSensorSideScreen owner,
            KToggle countCrittersToggle,
            KToggle countEggsToggle,
            KImage eggsCheckmark)
        {
            if (initialized || owner == null || countEggsToggle == null)
            {
                return;
            }

            initialized = true;
            screen = owner;

            Transform crittersParent = countCrittersToggle != null ? countCrittersToggle.transform.parent : null;
            Transform eggsParent = countEggsToggle.transform.parent;

            GameObject rowTemplate;
            Transform rowContainer;
            if (crittersParent != null && crittersParent == eggsParent)
            {
                rowTemplate = countEggsToggle.gameObject;
                rowContainer = eggsParent;
            }
            else if (eggsParent != null && eggsParent.parent != null)
            {
                rowTemplate = eggsParent.gameObject;
                rowContainer = eggsParent.parent;
            }
            else
            {
                rowTemplate = countEggsToggle.gameObject;
                rowContainer = eggsParent;
            }

            if (rowTemplate == null || rowContainer == null)
            {
                return;
            }

            GameObject newRow = Util.KInstantiateUI(rowTemplate, rowContainer.gameObject, force_active: true);
            newRow.name = "IgnoreInTransitRow";
            newRow.transform.SetSiblingIndex(rowTemplate.transform.GetSiblingIndex() + 1);

            ignoreTransitToggle = newRow.GetComponent<KToggle>() ?? newRow.GetComponentInChildren<KToggle>(true);
            if (ignoreTransitToggle != null)
            {
                ignoreTransitToggle.ClearOnClick();
                ignoreTransitToggle.onClick += OnToggleIgnoreTransit;
            }

            if (eggsCheckmark != null)
            {
                string relPath = GetRelativePath(rowTemplate.transform, eggsCheckmark.transform);
                Transform found = !string.IsNullOrEmpty(relPath) ? newRow.transform.Find(relPath) : null;
                if (found != null)
                {
                    ignoreTransitCheckmark = found.GetComponent<KImage>();
                }

                if (ignoreTransitCheckmark == null)
                {
                    KImage[] images = newRow.GetComponentsInChildren<KImage>(true);
                    for (int i = 0; i < images.Length; i++)
                    {
                        if (images[i] != null && images[i].name == eggsCheckmark.name)
                        {
                            ignoreTransitCheckmark = images[i];
                            break;
                        }
                    }
                }
            }

            ignoreTransitLabel = newRow.GetComponentInChildren<LocText>(true);
            ignoreTransitTooltip = newRow.GetComponentInChildren<ToolTip>(true) ?? newRow.AddOrGet<ToolTip>();
            RefreshLocalizedText();
        }

        public void RefreshForTarget(LogicCritterCountSensor sensor)
        {
            RefreshLocalizedText();

            if (ignoreTransitCheckmark == null || sensor == null)
            {
                return;
            }

            CritterSensorTransitFilter filter = sensor.GetComponent<CritterSensorTransitFilter>();
            ignoreTransitCheckmark.enabled = filter != null && filter.ignoreInTransit;
        }

        private void RefreshLocalizedText()
        {
            if (ignoreTransitLabel != null)
            {
                ignoreTransitLabel.key = string.Empty;
                ignoreTransitLabel.SetText(STRINGS.UI.UISIDESCREENS.SMART_CRITTER_SENSOR.IGNORE_IN_TRANSIT_LABEL.text);
            }

            if (ignoreTransitTooltip != null)
            {
                ignoreTransitTooltip.SetSimpleTooltip(
                    STRINGS.UI.UISIDESCREENS.SMART_CRITTER_SENSOR.IGNORE_IN_TRANSIT_TOOLTIP.text);
            }
        }

        private void OnToggleIgnoreTransit()
        {
            if (screen == null || screen.targetSensor == null)
            {
                return;
            }

            CritterSensorTransitFilter filter = screen.targetSensor.gameObject.AddOrGet<CritterSensorTransitFilter>();
            filter.ignoreInTransit = !filter.ignoreInTransit;

            if (ignoreTransitCheckmark != null)
            {
                ignoreTransitCheckmark.enabled = filter.ignoreInTransit;
            }

            // 立刻刷新一次计数与信号输出，无需等待下一次 Sim200ms
            screen.targetSensor.Sim200ms(0f);
        }

        private static string GetRelativePath(Transform root, Transform child)
        {
            if (root == null || child == null || root == child)
            {
                return string.Empty;
            }

            List<string> segments = new List<string>();
            Transform cur = child;
            while (cur != null && cur != root)
            {
                segments.Add(cur.name);
                cur = cur.parent;
            }

            if (cur != root)
            {
                return string.Empty;
            }

            segments.Reverse();
            return string.Join("/", segments);
        }
    }

    [HarmonyPatch(typeof(CritterSensorSideScreen), "OnSpawn")]
    internal static class Patch_CritterSensorSideScreen_OnSpawn
    {
        private static void Postfix(
            CritterSensorSideScreen __instance,
            KToggle ___countCrittersToggle,
            KToggle ___countEggsToggle,
            KImage ___eggsCheckmark)
        {
            if (__instance == null)
            {
                return;
            }

            CritterSensorSideScreenExtension ext = __instance.gameObject.AddOrGet<CritterSensorSideScreenExtension>();
            ext.EnsureInitialized(__instance, ___countCrittersToggle, ___countEggsToggle, ___eggsCheckmark);
            if (__instance.targetSensor != null)
            {
                ext.RefreshForTarget(__instance.targetSensor);
            }
        }
    }

    [HarmonyPatch(typeof(CritterSensorSideScreen), nameof(CritterSensorSideScreen.SetTarget))]
    internal static class Patch_CritterSensorSideScreen_SetTarget
    {
        private static void Postfix(
            CritterSensorSideScreen __instance,
            KToggle ___countCrittersToggle,
            KToggle ___countEggsToggle,
            KImage ___eggsCheckmark)
        {
            if (__instance == null)
            {
                return;
            }

            CritterSensorSideScreenExtension ext = __instance.gameObject.AddOrGet<CritterSensorSideScreenExtension>();
            ext.EnsureInitialized(__instance, ___countCrittersToggle, ___countEggsToggle, ___eggsCheckmark);
            ext.RefreshForTarget(__instance.targetSensor);
        }
    }

    /// <summary>
    /// 4. 轻量追踪固体运输轨道上的物体集合（O(1) 判定，避免跨格插值瞬间漏判）。
    /// </summary>
    [HarmonyPatch(typeof(SolidConduitFlow), nameof(SolidConduitFlow.AddPickupable))]
    internal static class Patch_SolidConduitFlow_AddPickupable
    {
        private static void Postfix(Pickupable pickupable)
        {
            ConveyorTransitTracker.MarkOnConduit(pickupable);
        }
    }

    [HarmonyPatch(typeof(SolidConduitFlow), nameof(SolidConduitFlow.SetContents), new[] { typeof(int), typeof(Pickupable) })]
    internal static class Patch_SolidConduitFlow_SetContents
    {
        private static void Postfix(Pickupable pickupable)
        {
            ConveyorTransitTracker.MarkOnConduit(pickupable);
        }
    }

    [HarmonyPatch(typeof(SolidConduitFlow), nameof(SolidConduitFlow.RemovePickupable))]
    internal static class Patch_SolidConduitFlow_RemovePickupable
    {
        private static void Postfix(Pickupable __result)
        {
            ConveyorTransitTracker.UnmarkOnConduit(__result);
        }
    }

    [HarmonyPatch(typeof(SolidConduitFlow), "DumpPickupable")]
    internal static class Patch_SolidConduitFlow_DumpPickupable
    {
        private static void Prefix(Pickupable pickupable)
        {
            ConveyorTransitTracker.UnmarkOnConduit(pickupable);
        }
    }

    [HarmonyPatch(typeof(Pickupable), "OnCleanUp")]
    internal static class Patch_Pickupable_OnCleanUp
    {
        private static void Prefix(Pickupable __instance)
        {
            ConveyorTransitTracker.UnmarkOnConduit(__instance);
        }
    }

    [HarmonyPatch(typeof(Game), "OnDestroy")]
    internal static class Patch_Game_OnDestroy
    {
        private static void Postfix()
        {
            ConveyorTransitTracker.Clear();
        }
    }

    /// <summary>
    /// 5. 精准拾蛋清扫器（PrecisionEggSweeper）专属过滤与单蛋抓取限制：
    ///    - 只识别与拾取带 GameTags.Egg 标签的小动物蛋，完全忽略其他固体；
    ///    - 每次搬运任务严格只预订并抓取 1 枚蛋（不依赖房间内是否有传感器）；
    ///    - 原版自动清扫器（SolidTransferArm）100% 保持原样不受任何影响。
    /// </summary>
    [HarmonyPatch(typeof(SolidTransferArm), "IsPickupableRelevantToMyInterests", new[] { typeof(KPrefabID), typeof(int) })]
    internal static class Patch_SolidTransferArm_IsPickupableRelevantToMyInterests
    {
        private static bool Prefix(SolidTransferArm __instance, KPrefabID prefabID, ref bool __result)
        {
            if (!PrecisionEggSweeper.IsEggSweeper(__instance))
            {
                return true;
            }

            if (prefabID == null || !prefabID.HasTag(GameTags.Egg))
            {
                __result = false;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(SolidTransferArm), "AsyncUpdate")]
    internal static class Patch_SolidTransferArm_AsyncUpdate
    {
        private static void Postfix(SolidTransferArm __instance, List<Pickupable> ___pickupables)
        {
            if (!PrecisionEggSweeper.IsEggSweeper(__instance) || ___pickupables == null)
            {
                return;
            }

            for (int i = ___pickupables.Count - 1; i >= 0; i--)
            {
                Pickupable p = ___pickupables[i];
                if (ReferenceEquals(p, null) || ReferenceEquals(p.KPrefabID, null) || !p.KPrefabID.HasTag(GameTags.Egg))
                {
                    ___pickupables.RemoveAt(i);
                }
            }
        }
    }

    [HarmonyPatch(typeof(FetchAreaChore.StatesInstance), nameof(FetchAreaChore.StatesInstance.ReservePickupables))]
    internal static class Patch_FetchAreaChore_StatesInstance_ReservePickupables
    {
        private static void Prefix(
            FetchAreaChore.StatesInstance __instance,
            List<Pickupable> ___fetchables,
            ref float ___fetchAmountRequested)
        {
            if (__instance == null || ___fetchables == null || ___fetchables.Count == 0)
            {
                return;
            }

            GameObject fetcher = __instance.sm.fetcher.Get(__instance);
            if (fetcher == null)
            {
                return;
            }

            SolidTransferArm arm = fetcher.GetComponent<SolidTransferArm>();
            if (!PrecisionEggSweeper.IsEggSweeper(arm))
            {
                return;
            }

            Pickupable first = null;
            for (int i = 0; i < ___fetchables.Count; i++)
            {
                Pickupable candidate = ___fetchables[i];
                if (candidate != null
                    && candidate.KPrefabID != null
                    && candidate.KPrefabID.HasTag(GameTags.Egg)
                    && !candidate.KPrefabID.HasTag(GameTags.MarkedForMove)
                    && candidate.UnreservedFetchAmount > 0f)
                {
                    first = candidate;
                    break;
                }
            }

            if (first == null)
            {
                ___fetchables.Clear();
                ___fetchAmountRequested = 0f;
                return;
            }

            if (___fetchables.Count > 1 || ___fetchables[0] != first)
            {
                ___fetchables.Clear();
                ___fetchables.Add(first);
            }

            // FetchAreaChore.ReservePickupables 使用质量（kg，与 UnreservedFetchAmount / FetchTotalAmount 一致）：
            // 单枚蛋对应 1 * PrimaryElement.MassPerUnit（如哈奇蛋为 2f kg）。
            float oneEggAmount = first.UnreservedFetchAmount;
            if (first.PrimaryElement != null && first.PrimaryElement.MassPerUnit > 0f)
            {
                oneEggAmount = Mathf.Min(first.PrimaryElement.MassPerUnit, oneEggAmount);
            }

            if (oneEggAmount > 0f && ___fetchAmountRequested > oneEggAmount)
            {
                ___fetchAmountRequested = oneEggAmount;
            }
        }
    }

    /// <summary>
    /// 6. 零延迟重新计数：蛋存入运输装载器或精准拾蛋清扫器完成送达时，立刻触发活跃蛋传感器重新计数并更新自动化信号。
    /// </summary>
    [HarmonyPatch(typeof(Storage), nameof(Storage.Store))]
    internal static class Patch_Storage_Store
    {
        private static void Postfix(Storage __instance, GameObject go, GameObject __result, bool is_deserializing)
        {
            if (is_deserializing || __instance == null || !CritterSensorTransitFilter.HasActiveFilters)
            {
                return;
            }

            if (__instance.GetComponent<SolidConduitInbox>() == null)
            {
                return;
            }

            GameObject stored = __result != null ? __result : go;
            if (stored == null)
            {
                return;
            }

            KPrefabID kpid = stored.GetComponent<KPrefabID>();
            if (kpid != null && kpid.HasTag(GameTags.Egg))
            {
                CritterSensorTransitFilter.RefreshEggTransitSensors();
            }
        }
    }

    [HarmonyPatch(typeof(FetchAreaChore.StatesInstance), nameof(FetchAreaChore.StatesInstance.DeliverComplete))]
    internal static class Patch_FetchAreaChore_StatesInstance_DeliverComplete
    {
        private static void Postfix(FetchAreaChore.StatesInstance __instance)
        {
            if (__instance == null || !CritterSensorTransitFilter.HasActiveFilters)
            {
                return;
            }

            GameObject fetcher = __instance.sm.fetcher.Get(__instance);
            if (fetcher == null)
            {
                return;
            }

            SolidTransferArm arm = fetcher.GetComponent<SolidTransferArm>();
            if (PrecisionEggSweeper.IsEggSweeper(arm))
            {
                CritterSensorTransitFilter.RefreshEggTransitSensors();
            }
        }
    }
}
