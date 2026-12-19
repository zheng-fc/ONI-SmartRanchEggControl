using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace SmartCritterSensor
{
    /// <summary>
    /// 挂载在小动物传感器（LogicCritterCountSensor）上的扩展组件，保存「忽略处于运输状态」开关状态并支持复制设置。
    /// 同时维护活跃传感器注册表，支持蛋入库或精准拾蛋清扫器送达后的零延迟重新计数。
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class CritterSensorTransitFilter : KMonoBehaviour
    {
        private static readonly HashSet<CritterSensorTransitFilter> ActiveFilters = new HashSet<CritterSensorTransitFilter>();
        private static readonly List<LogicCritterCountSensor> RefreshBuffer = new List<LogicCritterCountSensor>();
        private static bool isRefreshing;

        private static void OnCopySettingsCallback(object target, object data)
        {
            if (target is CritterSensorTransitFilter filter)
            {
                filter.OnCopySettings(data as GameObject);
            }
        }

        /// <summary>
        /// 是否忽略处于运输状态的物体（默认开启）。
        /// </summary>
        [Serialize]
        public bool ignoreInTransit = true;

        private LogicCritterCountSensor cachedSensor;

        public static bool HasActiveFilters => ActiveFilters.Count > 0;

        public static void ClearActiveFilters()
        {
            ActiveFilters.Clear();
            RefreshBuffer.Clear();
            isRefreshing = false;
        }

        /// <summary>
        /// 立刻刷新所有已启用「忽略处于运输状态」且勾选「计算蛋」的小动物传感器，
        /// 消除 Sim200ms 轮询延迟（同样覆盖跨气动门将运输装载器建在隔壁房间的布局）。
        /// </summary>
        public static void RefreshEggTransitSensors()
        {
            if (isRefreshing || ActiveFilters.Count == 0 || Game.Instance == null)
            {
                return;
            }

            isRefreshing = true;
            try
            {
                RefreshBuffer.Clear();
                foreach (CritterSensorTransitFilter filter in ActiveFilters)
                {
                    if (filter == null || !filter.ignoreInTransit)
                    {
                        continue;
                    }

                    LogicCritterCountSensor sensor = filter.GetSensor();
                    if (sensor != null && sensor.countEggs)
                    {
                        RefreshBuffer.Add(sensor);
                    }
                }

                for (int i = 0; i < RefreshBuffer.Count; i++)
                {
                    LogicCritterCountSensor sensor = RefreshBuffer[i];
                    if (sensor != null)
                    {
                        sensor.Sim200ms(0f);
                    }
                }
            }
            finally
            {
                RefreshBuffer.Clear();
                isRefreshing = false;
            }
        }

        private LogicCritterCountSensor GetSensor()
        {
            if (cachedSensor == null)
            {
                cachedSensor = GetComponent<LogicCritterCountSensor>();
            }

            return cachedSensor;
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsCallback, this);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            cachedSensor = GetComponent<LogicCritterCountSensor>();
            ActiveFilters.Add(this);
        }

        protected override void OnCleanUp()
        {
            ActiveFilters.Remove(this);
            cachedSensor = null;
            base.OnCleanUp();
        }

        private void OnCopySettings(GameObject sourceGo)
        {
            if (sourceGo == null)
            {
                return;
            }

            CritterSensorTransitFilter source = sourceGo.GetComponent<CritterSensorTransitFilter>();
            if (source != null)
            {
                ignoreInTransit = source.ignoreInTransit;
            }
        }
    }

    /// <summary>
    /// 高效追踪并判定实体（蛋/小动物）当前是否处于已入轨/待发往轨道的运输状态：
    /// 1. 被运输装载器（SolidConduitInbox）存储等待发往轨道；
    /// 2. 正在固体运输轨道（SolidConduitFlow）上运输。
    /// 注：被自动清扫器（SolidTransferArm）抓取中故意不忽略，以免传感器控制清扫器时在运送途中发红信号断电导致原地扔下物品。
    /// </summary>
    public static class ConveyorTransitTracker
    {
        private static readonly HashSet<int> OnConduitPickupableIds = new HashSet<int>();

        public static void Clear()
        {
            OnConduitPickupableIds.Clear();
            CritterSensorTransitFilter.ClearActiveFilters();
            PrecisionEggSweeper.ClearAll();
        }

        public static void MarkOnConduit(Pickupable pickupable)
        {
            if (pickupable != null)
            {
                OnConduitPickupableIds.Add(pickupable.GetInstanceID());
            }
        }

        public static void UnmarkOnConduit(Pickupable pickupable)
        {
            if (pickupable != null)
            {
                OnConduitPickupableIds.Remove(pickupable.GetInstanceID());
            }
        }

        public static bool IsInTransit(KPrefabID kpid)
        {
            if (kpid == null || kpid.gameObject == null)
            {
                return true;
            }

            Pickupable pickupable = kpid.GetComponent<Pickupable>();
            if (pickupable == null)
            {
                return false;
            }

            // 1. 检查是否存储在运输装载器中（不忽略 SolidTransferArm 自动清扫器抓取中，避免传感器控制清扫器时中途断电扔下物品）
            Storage storage = pickupable.storage;
            if (storage != null)
            {
                if (storage.GetComponent<SolidConduitInbox>() != null)
                {
                    return true;
                }

                return false;
            }

            // 2. 检查是否正在固体运输轨道上移动
            if (OnConduitPickupableIds.Contains(pickupable.GetInstanceID()))
            {
                return true;
            }

            if (IsOnSolidConduitFallback(pickupable, kpid))
            {
                return true;
            }

            return false;
        }

        private static bool IsOnSolidConduitFallback(Pickupable pickupable, KPrefabID kpid)
        {
            SolidConduitFlow flow = Game.Instance != null ? Game.Instance.solidConduitFlow : null;
            if (flow != null)
            {
                int posCell = Grid.PosToCell(pickupable);
                if (IsPickupableAtConduitCell(flow, posCell, pickupable))
                {
                    return true;
                }

                int cachedCell = pickupable.cachedCell;
                if (cachedCell != posCell && IsPickupableAtConduitCell(flow, cachedCell, pickupable))
                {
                    return true;
                }
            }

            // 固体轨道在 AddPickupable/SetContents 时会移除 storage 并通过 OnStore(true) 加上 Stored 标签，
            // 可在轨道跨格插值或刚读档瞬间作为兜底判定。
            if (pickupable.storage == null && kpid.HasTag(GameTags.Stored))
            {
                return true;
            }

            return false;
        }

        private static bool IsPickupableAtConduitCell(SolidConduitFlow flow, int cell, Pickupable pickupable)
        {
            if (!Grid.IsValidCell(cell) || !flow.HasConduit(cell))
            {
                return false;
            }

            SolidConduitFlow.ConduitContents contents = flow.GetContents(cell);
            if (!contents.pickupableHandle.IsValid())
            {
                return false;
            }

            return flow.GetPickupable(contents.pickupableHandle) == pickupable;
        }
    }
}
