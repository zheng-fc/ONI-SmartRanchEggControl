using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SmartCritterSensor
{
    /// <summary>
    /// 运行时克隆原版 conveyor_transferarm_kanim 并逐符号像素级去饱和重绘为纯正「暗夜黑金（Obsidian &amp; Gold）」纹理：
    /// - 在 KAnimGroupFile.MapNamesToAnimFiles 后置钩子中通过官方 ModUtil.AddKAnimMod 注册独立动画 precision_eggsweeper_kanim；
    /// - 先彻底去饱和消除原图冷钢蓝（arm/tube）与暖米灰（base/sidething）底色，再按亮度重建纯正中性曜石黑与暖拉丝金属金；
    /// - 建成底座、SolidTransferArm.arm_anim_ctrl、建造预览、在建蓝图、建造栏/科技树/百科 UI 图标全部原生复用该纹理，
    ///   100% 免疫覆盖层重置且完全不影响原版自动清扫器。
    /// </summary>
    internal static class PrecisionEggSweeperAnimBuilder
    {
        public const string CustomAnimName = "precision_eggsweeper_kanim";
        private const string SourceAnimName = "conveyor_transferarm_kanim";
        private const string SourceBuildName = "conveyor_transferArm";
        private const string CustomBuildName = "precision_eggSweeper"; // 严格同为 20 字节，零二进制偏移变动

        private enum SymbolStyle
        {
            ObsidianHousing,
            BrushedGold,
            GoldGlow,
            GoldFx,
            GoldCloud,
            CompositeUiOrPlace
        }

        private readonly struct SymbolUvRect
        {
            public readonly int ImageIndex;
            public readonly float UMin;
            public readonly float UMax;
            public readonly float VMinTopDown;
            public readonly float VMaxTopDown;
            public readonly SymbolStyle Style;

            public SymbolUvRect(int imageIndex, float u1, float v1, float u2, float v2, SymbolStyle style)
            {
                ImageIndex = imageIndex;
                UMin = Mathf.Min(u1, u2);
                UMax = Mathf.Max(u1, u2);
                VMinTopDown = Mathf.Min(v1, v2);
                VMaxTopDown = Mathf.Max(v1, v2);
                Style = style;
            }
        }

        private static bool customAnimRegistered;

        public static string GetResolvedAnimName()
        {
            if (customAnimRegistered && Assets.TryGetAnim(CustomAnimName, out _))
            {
                return CustomAnimName;
            }

            return SourceAnimName;
        }

        public static void RegisterCustomKAnim(Dictionary<HashedString, KAnimFile> animTable)
        {
            customAnimRegistered = false;

            if (animTable == null || !animTable.TryGetValue(SourceAnimName, out KAnimFile sourceAnim) || sourceAnim == null)
            {
                Debug.LogWarning($"[SmartCritterSensor] Source anim '{SourceAnimName}' not found; falling back to vanilla visuals.");
                return;
            }

            try
            {
                byte[] sourceBuildBytes = sourceAnim.buildBytes;
                byte[] sourceAnimBytes = sourceAnim.animBytes;
                List<Texture2D> sourceTextures = sourceAnim.textureList;

                if (sourceBuildBytes == null || sourceBuildBytes.Length == 0
                    || sourceAnimBytes == null || sourceAnimBytes.Length == 0
                    || sourceTextures == null || sourceTextures.Count == 0)
                {
                    Debug.LogWarning($"[SmartCritterSensor] Source anim '{SourceAnimName}' bytes/textures unavailable; falling back to vanilla visuals.");
                    return;
                }

                // 清理重载时可能残留的旧 ModLoadedKAnims 记录，防止重复注册
                if (Assets.ModLoadedKAnims != null)
                {
                    for (int i = Assets.ModLoadedKAnims.Count - 1; i >= 0; i--)
                    {
                        KAnimFile existing = Assets.ModLoadedKAnims[i];
                        if (existing != null && existing.name == CustomAnimName)
                        {
                            Assets.ModLoadedKAnims.RemoveAt(i);
                        }
                    }
                }

                byte[] clonedBuildBytes = (byte[])sourceBuildBytes.Clone();
                List<SymbolUvRect> uvRects = ParseAndPatchBuildBytes(clonedBuildBytes);

                List<Texture2D> repaintedTextures = new List<Texture2D>(sourceTextures.Count);
                for (int imgIdx = 0; imgIdx < sourceTextures.Count; imgIdx++)
                {
                    Texture2D repainted = RepaintAtlasTexture(sourceTextures[imgIdx], imgIdx, uvRects);
                    repaintedTextures.Add(repainted);
                }

                KAnimFile.Mod animMod = new KAnimFile.Mod
                {
                    build = clonedBuildBytes,
                    anim = (byte[])sourceAnimBytes.Clone(),
                    textures = repaintedTextures
                };

                ModUtil.AddKAnimMod(CustomAnimName, animMod);
                customAnimRegistered = true;
                Debug.Log($"[SmartCritterSensor] Registered Obsidian & Gold KAnim '{CustomAnimName}' ({uvRects.Count} symbol frames repainted).");
            }
            catch (Exception ex)
            {
                customAnimRegistered = false;
                Debug.LogWarning($"[SmartCritterSensor] Failed to build Obsidian & Gold KAnim '{CustomAnimName}': {ex}");
            }
        }

        private static List<SymbolUvRect> ParseAndPatchBuildBytes(byte[] buildBytes)
        {
            List<SymbolUvRect> rects = new List<SymbolUvRect>(48);

            using (MemoryStream ms = new MemoryStream(buildBytes, writable: false))
            using (BinaryReader br = new BinaryReader(ms))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "BILD")
                {
                    throw new InvalidDataException($"Unexpected BILD header: {magic}");
                }

                int version = br.ReadInt32();
                int numSymbols = br.ReadInt32();
                br.ReadInt32(); // numFrames

                int nameLen = br.ReadInt32();
                long nameStartPos = ms.Position;
                string buildName = Encoding.ASCII.GetString(br.ReadBytes(nameLen));

                if (buildName == SourceBuildName && CustomBuildName.Length == nameLen)
                {
                    byte[] customNameBytes = Encoding.ASCII.GetBytes(CustomBuildName);
                    Buffer.BlockCopy(customNameBytes, 0, buildBytes, (int)nameStartPos, customNameBytes.Length);
                }

                var rawSymbols = new List<(int hash, List<(int imgIdx, float u1, float v1, float u2, float v2)> frames)>(numSymbols);

                for (int s = 0; s < numSymbols; s++)
                {
                    int hash = br.ReadInt32();
                    br.ReadInt32(); // pathHash
                    br.ReadInt32(); // colourChannel
                    br.ReadInt32(); // flags
                    int symFrames = br.ReadInt32();

                    var frameList = new List<(int, float, float, float, float)>(symFrames);
                    for (int f = 0; f < symFrames; f++)
                    {
                        br.ReadInt32(); // sourceFrameNum
                        br.ReadInt32(); // duration
                        int imgIdx = br.ReadInt32();
                        br.ReadSingle(); // x
                        br.ReadSingle(); // y
                        br.ReadSingle(); // w
                        br.ReadSingle(); // h
                        float u1 = br.ReadSingle();
                        float v1 = br.ReadSingle();
                        float u2 = br.ReadSingle();
                        float v2 = br.ReadSingle();
                        frameList.Add((imgIdx, u1, v1, u2, v2));
                    }

                    rawSymbols.Add((hash, frameList));
                }

                Dictionary<int, string> hashNames = new Dictionary<int, string>(numSymbols);
                if (ms.Position + 4 <= ms.Length)
                {
                    int numHashes = br.ReadInt32();
                    for (int h = 0; h < numHashes; h++)
                    {
                        int hash = br.ReadInt32();
                        int len = br.ReadInt32();
                        string str = Encoding.ASCII.GetString(br.ReadBytes(len));
                        hashNames[hash] = str;
                    }
                }

                for (int s = 0; s < rawSymbols.Count; s++)
                {
                    hashNames.TryGetValue(rawSymbols[s].hash, out string symbolName);
                    SymbolStyle style = ClassifySymbol(symbolName);
                    var frameList = rawSymbols[s].frames;

                    for (int f = 0; f < frameList.Count; f++)
                    {
                        var fr = frameList[f];
                        rects.Add(new SymbolUvRect(fr.imgIdx, fr.u1, fr.v1, fr.u2, fr.v2, style));
                    }
                }

                if (version < 5)
                {
                    Debug.LogWarning($"[SmartCritterSensor] Unexpected BILD version {version} while parsing '{SourceAnimName}'.");
                }
            }

            return rects;
        }

        private static SymbolStyle ClassifySymbol(string symbolName)
        {
            if (string.IsNullOrEmpty(symbolName))
            {
                return SymbolStyle.ObsidianHousing;
            }

            switch (symbolName.ToLowerInvariant())
            {
                case "arm":
                case "arm_target":
                case "tube":
                case "wire":
                    return SymbolStyle.BrushedGold;

                case "base":
                case "sidething":
                    return SymbolStyle.ObsidianHousing;

                case "light_bloom":
                    return SymbolStyle.GoldGlow;

                case "suck_fx":
                case "blow_fx":
                    return SymbolStyle.GoldFx;

                case "cloud":
                    return SymbolStyle.GoldCloud;

                case "place":
                case "ui":
                    return SymbolStyle.CompositeUiOrPlace;

                default:
                    return SymbolStyle.ObsidianHousing;
            }
        }

        private static Texture2D RepaintAtlasTexture(Texture2D sourceTex, int imageIndex, List<SymbolUvRect> uvRects)
        {
            int width = sourceTex.width;
            int height = sourceTex.height;

            RenderTexture rt = RenderTexture.GetTemporary(
                width,
                height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);

            RenderTexture previous = RenderTexture.active;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: false);

            try
            {
                RenderTexture.active = rt;
                GL.Clear(clearDepth: true, clearColor: true, Color.clear);
                Graphics.Blit(sourceTex, rt);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }

            Color[] pixels = tex.GetPixels();
            bool[] painted = new bool[pixels.Length];

            // 按每个 symbol 的真实 UV 矩形做精准去饱和 + 暗夜黑金重绘
            // 注意：KGlobalAnimParser.ParseBuildData 将 BILD 的 top-down V 翻转为 Unity bottom-up V = 1f - v
            for (int r = 0; r < uvRects.Count; r++)
            {
                SymbolUvRect rect = uvRects[r];
                if (rect.ImageIndex != imageIndex)
                {
                    continue;
                }

                int xMin = Mathf.Clamp(Mathf.FloorToInt(rect.UMin * width), 0, width);
                int xMax = Mathf.Clamp(Mathf.CeilToInt(rect.UMax * width), 0, width);
                int yMin = Mathf.Clamp(Mathf.FloorToInt((1f - rect.VMaxTopDown) * height), 0, height);
                int yMax = Mathf.Clamp(Mathf.CeilToInt((1f - rect.VMinTopDown) * height), 0, height);

                for (int y = yMin; y < yMax; y++)
                {
                    int rowOffset = y * width;
                    for (int x = xMin; x < xMax; x++)
                    {
                        int idx = rowOffset + x;
                        if (painted[idx])
                        {
                            continue;
                        }

                        Color p = pixels[idx];
                        if (p.a <= 0.01f)
                        {
                            continue;
                        }

                        pixels[idx] = RepaintPixel(p, rect.Style);
                        painted[idx] = true;
                    }
                }
            }

            // 对 UV 矩形边界外（padding 抗锯齿像素）也做一致重绘，杜绝透明边缘泛蓝/泛灰白边
            for (int i = 0; i < pixels.Length; i++)
            {
                if (!painted[i] && pixels[i].a > 0.01f)
                {
                    pixels[i] = RepaintPixel(pixels[i], SymbolStyle.CompositeUiOrPlace);
                }
            }

            tex.SetPixels(pixels);
            tex.name = $"{CustomAnimName}_{imageIndex}";
            tex.filterMode = sourceTex.filterMode;
            tex.wrapMode = sourceTex.wrapMode;
            tex.anisoLevel = sourceTex.anisoLevel;
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            return tex;
        }

        private static Color RepaintPixel(Color p, SymbolStyle style)
        {
            float lum = 0.299f * p.r + 0.587f * p.g + 0.114f * p.b;

            switch (style)
            {
                case SymbolStyle.BrushedGold:
                    return MapToBrushedGold(lum, p.a);

                case SymbolStyle.ObsidianHousing:
                    // 保留侧盒/底座上原本的暖黄发光点缀为暖金色，其余主体一律转为纯正中性曜石炭黑
                    if (p.r > p.b + 0.14f && p.g > p.b + 0.08f && lum > 0.48f)
                    {
                        return MapToBrushedGold(lum, p.a);
                    }
                    return MapToObsidian(lum, p.a);

                case SymbolStyle.GoldGlow:
                    return new Color(
                        Mathf.Clamp01(lum * 1.05f),
                        Mathf.Clamp01(lum * 0.88f),
                        Mathf.Clamp01(lum * 0.36f),
                        p.a);

                case SymbolStyle.GoldFx:
                    return new Color(
                        Mathf.Clamp01(0.35f + lum * 0.65f),
                        Mathf.Clamp01(0.24f + lum * 0.62f),
                        Mathf.Clamp01(0.06f + lum * 0.30f),
                        p.a);

                case SymbolStyle.GoldCloud:
                    return new Color(
                        Mathf.Clamp01(0.32f + lum * 0.66f),
                        Mathf.Clamp01(0.28f + lum * 0.60f),
                        Mathf.Clamp01(0.16f + lum * 0.42f),
                        p.a);

                case SymbolStyle.CompositeUiOrPlace:
                default:
                    if (lum < 0.14f)
                    {
                        return new Color(lum * 0.65f, lum * 0.67f, lum * 0.72f, p.a);
                    }

                    // 预合成的 ui / place 帧中：原图冷钢蓝（伸缩臂/吸管/软管）与暖黄灯点 -> 纯正拉丝金；其余米灰机身 -> 中性曜石黑
                    bool isCoolSteelBlue = p.b > p.r + 0.025f;
                    bool isWarmBulb = p.r > p.b + 0.14f && p.g > p.b + 0.08f && lum > 0.45f;
                    if (isCoolSteelBlue || isWarmBulb)
                    {
                        return MapToBrushedGold(lum, p.a);
                    }
                    return MapToObsidian(lum, p.a);
            }
        }

        /// <summary>
        /// 彻底去饱和后按亮度重建纯正「暖拉丝金属金」（R > G >> B，零冷蓝残留、零橄榄绿、零暗褐）。
        /// </summary>
        private static Color MapToBrushedGold(float lum, float alpha)
        {
            // 保留手绘深色描边锐利度
            if (lum < 0.13f)
            {
                return new Color(lum * 0.85f, lum * 0.70f, lum * 0.42f, alpha);
            }

            float t = Mathf.Clamp01((lum - 0.11f) / 0.78f);
            float m = Mathf.Pow(t, 0.85f);

            Color shadowGold = new Color(0.36f, 0.25f, 0.07f, alpha);
            Color midGold = new Color(0.90f, 0.69f, 0.21f, alpha);
            Color highlightGold = new Color(1.00f, 0.89f, 0.48f, alpha);

            if (m < 0.55f)
            {
                return Color.Lerp(shadowGold, midGold, m / 0.55f);
            }

            return Color.Lerp(midGold, highlightGold, (m - 0.55f) / 0.45f);
        }

        /// <summary>
        /// 彻底去饱和后按亮度重建纯正中性「深邃曜石炭黑」（带清晰冷灰金属高光与轮廓层次，绝不死黑糊成一团）。
        /// </summary>
        private static Color MapToObsidian(float lum, float alpha)
        {
            if (lum < 0.14f)
            {
                return new Color(lum * 0.65f, lum * 0.67f, lum * 0.72f, alpha);
            }

            float t = Mathf.Clamp01((lum - 0.12f) / 0.85f);

            Color deepCharcoal = new Color(0.11f, 0.12f, 0.14f, alpha);
            Color midObsidian = new Color(0.24f, 0.25f, 0.29f, alpha);
            Color gunmetalHighlight = new Color(0.45f, 0.47f, 0.53f, alpha);

            if (t < 0.55f)
            {
                return Color.Lerp(deepCharcoal, midObsidian, t / 0.55f);
            }

            return Color.Lerp(midObsidian, gunmetalHighlight, (t - 0.55f) / 0.45f);
        }
    }
}
