using System.Collections.Concurrent;

namespace SmartCritterSensor
{
    /// <summary>
    /// 挂载在「精准拾蛋清扫器」上的标识组件：
    /// 维护线程安全的活跃实例注册表，供 SolidTransferArm.AsyncUpdate 等工作线程做 O(1) 判定。
    /// 外观直接使用运行时重绘的暗夜黑金专属动画纹理 precision_eggsweeper_kanim（底座、清扫臂与 UI 图标全原生同步）。
    /// </summary>
    public sealed class PrecisionEggSweeper : KMonoBehaviour
    {
        private static readonly ConcurrentDictionary<SolidTransferArm, byte> ActiveEggSweepers =
            new ConcurrentDictionary<SolidTransferArm, byte>();

        private SolidTransferArm cachedArm;

        public static bool IsEggSweeper(SolidTransferArm arm)
        {
            return arm != null && ActiveEggSweepers.ContainsKey(arm);
        }

        public static void ClearAll()
        {
            ActiveEggSweepers.Clear();
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            cachedArm = GetComponent<SolidTransferArm>();
            if (cachedArm != null)
            {
                ActiveEggSweepers[cachedArm] = 0;
            }
        }

        protected override void OnCleanUp()
        {
            if (cachedArm != null)
            {
                ActiveEggSweepers.TryRemove(cachedArm, out _);
                cachedArm = null;
            }

            base.OnCleanUp();
        }
    }
}
