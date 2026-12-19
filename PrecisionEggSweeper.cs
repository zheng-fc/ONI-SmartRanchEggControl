using System.Collections.Concurrent;
using System.Reflection;
using HarmonyLib;

namespace SmartCritterSensor
{
    /// <summary>
    /// 挂载在「精准拾蛋机械臂」上的标识组件：
    /// 1. 维护线程安全的活跃实例注册表，供 SolidTransferArm.AsyncUpdate 等工作线程做 O(1) 判定；
    /// 2. 为建筑底座与旋转机械臂统一应用暖金色外观着色以区分原版自动清扫器。
    /// </summary>
    public sealed class PrecisionEggSweeper : KMonoBehaviour
    {
        private static readonly ConcurrentDictionary<SolidTransferArm, byte> ActiveEggSweepers =
            new ConcurrentDictionary<SolidTransferArm, byte>();

        private static readonly FieldInfo ArmAnimCtrlField =
            AccessTools.Field(typeof(SolidTransferArm), "arm_anim_ctrl");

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

            ApplyTintToSelfAndArm();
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

        private void ApplyTintToSelfAndArm()
        {
            PrecisionEggSweeperConfig.ApplyTint(gameObject);

            if (cachedArm != null && ArmAnimCtrlField != null)
            {
                KBatchedAnimController armAnimCtrl = ArmAnimCtrlField.GetValue(cachedArm) as KBatchedAnimController;
                if (armAnimCtrl != null)
                {
                    armAnimCtrl.TintColour = PrecisionEggSweeperConfig.EggSweeperTint;
                }
            }
        }
    }
}
