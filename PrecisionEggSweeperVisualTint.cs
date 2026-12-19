using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmartCritterSensor
{
    /// <summary>
    /// 牧场翠绿（Ranch Emerald）永久外观着色组件：
    /// 使用 KBatchedAnimController.SetSymbolTint 写入独立 GPU 逐符号颜色通道（SymbolInstanceGpuData），
    /// 彻底免疫 OverlayModes.Mode.ResetDisplayValues / KAnimLink.OnTintColourChanged / BuildTool.SetColor 对 TintColour 的重置。
    /// 同时覆盖底座控制器、旋转清扫臂子控制器（SolidTransferArm.arm_anim_ctrl）、建造预览、在建蓝图与 UI 图标。
    /// </summary>
    public sealed class PrecisionEggSweeperVisualTint : KMonoBehaviour
    {
        // 方案 B：牧场翠绿（Ranch Emerald）
        // 1. 伸缩吸管 / 吸盘头 / 活动清扫臂：明快通透的翡翠绿
        private static readonly Color EmeraldArmTint = new Color(0.32f, 0.96f, 0.62f, 1.0f);
        private static readonly Color EmeraldTubeTint = new Color(0.36f, 0.98f, 0.65f, 1.0f);

        // 2. 三段式底座机身 / 左右盒体：清爽浅青灰（消除原版灰米色且不显脏）
        private static readonly Color MintHousingBaseTint = new Color(0.76f, 0.94f, 0.88f, 1.0f);
        private static readonly Color MintHousingSideTint = new Color(0.72f, 0.92f, 0.86f, 1.0f);

        // 3. 软管 / 关节 / 装饰环与指示灯点缀：暖金色
        private static readonly Color WarmGoldWireTint = new Color(1.00f, 0.85f, 0.38f, 1.0f);
        private static readonly Color WarmGoldLightTint = new Color(1.00f, 0.90f, 0.48f, 1.0f);

        // 4. 吸放特效、预览与 UI 符号辅助配色
        private static readonly Color EmeraldSuckFxTint = new Color(0.55f, 1.00f, 0.75f, 1.0f);
        private static readonly Color MintGoldBlowFxTint = new Color(0.78f, 1.00f, 0.68f, 1.0f);
        private static readonly Color SoftEmeraldCloudTint = new Color(0.72f, 0.98f, 0.84f, 1.0f);
        private static readonly Color EmeraldPreviewTint = new Color(0.56f, 0.96f, 0.76f, 1.0f);
        private static readonly Color EmeraldUiTint = new Color(0.60f, 0.96f, 0.78f, 1.0f);

        // conveyor_transferarm_kanim（内部 build 名：conveyor_transferArm）全部 12 个符号
        private static readonly KAnimHashedString SymArm = new KAnimHashedString("arm");
        private static readonly KAnimHashedString SymArmTarget = new KAnimHashedString("arm_target");
        private static readonly KAnimHashedString SymTube = new KAnimHashedString("tube");
        private static readonly KAnimHashedString SymBase = new KAnimHashedString("base");
        private static readonly KAnimHashedString SymSideThing = new KAnimHashedString("sidething");
        private static readonly KAnimHashedString SymWire = new KAnimHashedString("wire");
        private static readonly KAnimHashedString SymLightBloom = new KAnimHashedString("light_bloom");
        private static readonly KAnimHashedString SymSuckFx = new KAnimHashedString("suck_fx");
        private static readonly KAnimHashedString SymBlowFx = new KAnimHashedString("blow_fx");
        private static readonly KAnimHashedString SymCloud = new KAnimHashedString("cloud");
        private static readonly KAnimHashedString SymPlace = new KAnimHashedString("place");
        private static readonly KAnimHashedString SymUi = new KAnimHashedString("ui");

        private static readonly FieldInfo ArmAnimCtrlField =
            AccessTools.Field(typeof(SolidTransferArm), "arm_anim_ctrl");

        private static readonly Dictionary<Sprite, Sprite> TintedSpriteCache = new Dictionary<Sprite, Sprite>();

        [MyCmpGet]
        private KBatchedAnimController animController = null;

        [MyCmpGet]
        private SolidTransferArm transferArm = null;

        private bool baseTintApplied;
        private bool armTintApplied;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            baseTintApplied = false;
            armTintApplied = false;
            TryApplyAllTints();
        }

        private void LateUpdate()
        {
            if (TryApplyAllTints())
            {
                enabled = false;
            }
        }

        internal bool TryApplyAllTints()
        {
            if (!baseTintApplied)
            {
                if (animController == null)
                {
                    animController = GetComponent<KBatchedAnimController>();
                }

                if (ApplySymbolTints(animController))
                {
                    baseTintApplied = true;
                }
            }

            if (transferArm == null)
            {
                transferArm = GetComponent<SolidTransferArm>();
            }

            bool needsArm = transferArm != null;
            if (needsArm && !armTintApplied && ArmAnimCtrlField != null)
            {
                KBatchedAnimController armAnimCtrl = ArmAnimCtrlField.GetValue(transferArm) as KBatchedAnimController;
                if (ApplySymbolTints(armAnimCtrl))
                {
                    armTintApplied = true;
                }
            }

            bool done = baseTintApplied && (!needsArm || armTintApplied);
            if (done)
            {
                enabled = false;
            }

            return done;
        }

        internal static bool ApplySymbolTints(KBatchedAnimController kbac)
        {
            if (kbac == null || !kbac.HasBatchInstanceData || kbac.curBuild == null)
            {
                return false;
            }

            // 先对 build 内全部符号写入浅青灰兜底色，确保未来新增/未显式命名符号不会退回原版灰米色
            KAnim.Build build = kbac.curBuild;
            if (build.symbols != null)
            {
                for (int i = 0; i < build.symbols.Length; i++)
                {
                    KAnim.Build.Symbol sym = build.symbols[i];
                    if (sym != null)
                    {
                        kbac.SetSymbolTint(sym.hash, MintHousingBaseTint);
                    }
                }
            }

            // 方案 B：牧场翠绿（Ranch Emerald）逐符号精准映射
            kbac.SetSymbolTint(SymBase, MintHousingBaseTint);
            kbac.SetSymbolTint(SymSideThing, MintHousingSideTint);

            kbac.SetSymbolTint(SymArm, EmeraldArmTint);
            kbac.SetSymbolTint(SymArmTarget, EmeraldArmTint);
            kbac.SetSymbolTint(SymTube, EmeraldTubeTint);

            kbac.SetSymbolTint(SymWire, WarmGoldWireTint);
            kbac.SetSymbolTint(SymLightBloom, WarmGoldLightTint);

            kbac.SetSymbolTint(SymSuckFx, EmeraldSuckFxTint);
            kbac.SetSymbolTint(SymBlowFx, MintGoldBlowFxTint);
            kbac.SetSymbolTint(SymCloud, SoftEmeraldCloudTint);
            kbac.SetSymbolTint(SymPlace, EmeraldPreviewTint);
            kbac.SetSymbolTint(SymUi, EmeraldUiTint);

            return true;
        }

        /// <summary>
        /// 为建造栏、固体运输科技树、信息卡与百科生成并缓存牧场翠绿（Ranch Emerald）UI 图标。
        /// 通过临时 RenderTexture 按 Sprite.textureRect 精准 Blit，避免压缩图集不可读问题。
        /// </summary>
        internal static Sprite GetOrCreateTintedUISprite(Sprite source)
        {
            if (source == null || source.texture == null)
            {
                return source;
            }

            if (TintedSpriteCache.TryGetValue(source, out Sprite cached) && cached != null)
            {
                return cached;
            }

            try
            {
                Texture2D sourceTex = source.texture;
                Rect rect = source.textureRect;
                int w = Mathf.Max(1, Mathf.RoundToInt(rect.width));
                int h = Mathf.Max(1, Mathf.RoundToInt(rect.height));

                RenderTexture rt = RenderTexture.GetTemporary(
                    w,
                    h,
                    0,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);

                RenderTexture previous = RenderTexture.active;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);

                try
                {
                    Vector2 scale = new Vector2(rect.width / sourceTex.width, rect.height / sourceTex.height);
                    Vector2 offset = new Vector2(rect.x / sourceTex.width, rect.y / sourceTex.height);

                    RenderTexture.active = rt;
                    GL.Clear(clearDepth: true, clearColor: true, Color.clear);
                    Graphics.Blit(sourceTex, rt, scale, offset);

                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(rt);
                }

                Color[] pixels = tex.GetPixels();
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color p = pixels[i];
                    if (p.a <= 0.01f)
                    {
                        continue;
                    }

                    float lum = 0.299f * p.r + 0.587f * p.g + 0.114f * p.b;

                    // 保留深色描边清晰度（微带深翠色）
                    if (lum < 0.16f)
                    {
                        pixels[i] = new Color(p.r * 0.65f, p.g * 0.90f, p.b * 0.78f, p.a);
                        continue;
                    }

                    // 暖色/橙黄/棕红点缀（软管、装饰环与按钮）-> 暖金色
                    bool isWarmAccent = p.r > p.b + 0.10f && p.r > 0.35f;
                    if (isWarmAccent)
                    {
                        pixels[i] = new Color(
                            Mathf.Clamp01(p.r * 1.04f),
                            Mathf.Clamp01(p.g * 0.90f + 0.03f),
                            Mathf.Clamp01(p.b * 0.42f),
                            p.a);
                        continue;
                    }

                    // 翡翠绿（吸盘头 / 吸管 / 清扫臂）与清爽浅青灰（底座机身）平滑区分
                    Color emerald = new Color(
                        Mathf.Clamp01(p.r * 0.36f + lum * 0.05f),
                        Mathf.Clamp01(p.g * 0.98f + 0.07f),
                        Mathf.Clamp01(p.b * 0.66f + 0.02f),
                        p.a);

                    Color mintHousing = new Color(
                        Mathf.Clamp01(p.r * 0.76f),
                        Mathf.Clamp01(p.g * 0.96f),
                        Mathf.Clamp01(p.b * 0.88f),
                        p.a);

                    bool isCoolArmMetal = p.b > p.r + 0.02f;
                    if (isCoolArmMetal || lum < 0.62f)
                    {
                        pixels[i] = emerald;
                    }
                    else
                    {
                        float housingBlend = Mathf.InverseLerp(0.62f, 0.78f, lum);
                        pixels[i] = Color.Lerp(emerald, mintHousing, housingBlend);
                    }
                }

                tex.SetPixels(pixels);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);

                Vector2 normalizedPivot = new Vector2(
                    source.rect.width > 0f ? source.pivot.x / source.rect.width : 0.5f,
                    source.rect.height > 0f ? source.pivot.y / source.rect.height : 0.5f);

                Sprite tinted = Sprite.Create(
                    tex,
                    new Rect(0, 0, w, h),
                    normalizedPivot,
                    source.pixelsPerUnit,
                    0,
                    SpriteMeshType.FullRect,
                    source.border);
                tinted.name = source.name + "_RanchEmerald";

                TintedSpriteCache[source] = tinted;
                return tinted;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SmartCritterSensor] Failed to generate Ranch Emerald UI sprite: {ex.Message}");
                return source;
            }
        }
    }
}
