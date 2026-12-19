using TUNING;
using UnityEngine;

namespace SmartCritterSensor
{
    /// <summary>
    /// 新建筑：精准拾蛋清扫器（PrecisionEggSweeper）。
    /// 建筑基础参数与原版自动清扫器（SolidTransferArm）保持一致，采用牧场翠绿（Ranch Emerald）永久着色，
    /// 仅抓取小动物蛋且每次严格搬运 1 枚。
    /// </summary>
    public sealed class PrecisionEggSweeperConfig : IBuildingConfig
    {
        public const string ID = "PrecisionEggSweeper";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef buildingDef = BuildingTemplates.CreateBuildingDef(
                ID,
                3,
                1,
                "conveyor_transferarm_kanim",
                10,
                10f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3,
                MATERIALS.REFINED_METALS,
                1600f,
                BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.PENALTY.TIER2,
                NOISE_POLLUTION.NOISY.TIER0,
                0.2f);

            buildingDef.Floodable = false;
            buildingDef.AudioCategory = "Metal";
            buildingDef.RequiresPowerInput = true;
            buildingDef.EnergyConsumptionWhenActive = 120f;
            buildingDef.ExhaustKilowattsWhenActive = 0f;
            buildingDef.SelfHeatKilowattsWhenActive = 2f;
            buildingDef.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
            buildingDef.PermittedRotations = PermittedRotations.R360;
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);

            return buildingDef;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<Operational>();
            go.AddOrGet<LoopingSounds>();
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            AddVisualizer(go, true);
            AttachVisualTint(go);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            AddVisualizer(go, false);
            AttachVisualTint(go);
            go.GetComponent<Constructable>().requiredSkillPerk = Db.Get().SkillPerks.ConveyorBuild.Id;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
            SolidTransferArm arm = go.AddOrGet<SolidTransferArm>();
            arm.pickupRange = 4;
            go.AddOrGet<PrecisionEggSweeper>();
            AttachVisualTint(go);
            AddVisualizer(go, false);
        }

        private static void AttachVisualTint(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            go.AddOrGet<PrecisionEggSweeperVisualTint>();

            KPrefabID kpid = go.GetComponent<KPrefabID>();
            if (kpid != null)
            {
                kpid.instantiateFn -= OnVisualTintInstantiated;
                kpid.instantiateFn += OnVisualTintInstantiated;
            }
        }

        private static void OnVisualTintInstantiated(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            PrecisionEggSweeperVisualTint tint = go.AddOrGet<PrecisionEggSweeperVisualTint>();
            tint.enabled = true;
            tint.TryApplyAllTints();
        }

        private static void AddVisualizer(GameObject prefab, bool movable)
        {
            RangeVisualizer rv = prefab.AddOrGet<RangeVisualizer>();
            rv.OriginOffset = new Vector2I(0, 0);
            rv.RangeMin.x = -4;
            rv.RangeMin.y = -4;
            rv.RangeMax.x = 4;
            rv.RangeMax.y = 4;
            rv.BlockingTileVisible = true;
        }
    }
}
