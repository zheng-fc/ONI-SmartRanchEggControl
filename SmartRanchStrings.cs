using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace SmartCritterSensor
{
    /// <summary>
    /// ONI 官方标准本地化字符串树（默认英文），支持通过 translations/*.po 自动覆盖加载简中及其他语言。
    /// </summary>
    public static class STRINGS
    {
        public static class BUILDINGS
        {
            public static class PREFABS
            {
                public static class PRECISIONEGGSWEEPER
                {
                    public static LocString NAME = "<link=\"PRECISIONEGGSWEEPER\">Precision Egg Sweeper</link>";

                    public static LocString DESC =
                        "A specialized Auto-Sweeper designed for ranches that only detects and transports critter eggs, strictly picking up one egg per trip.";

                    public static LocString EFFECT =
                        "Picks up only critter eggs (ignoring food, ore, and all other solids), strictly carrying 1 egg per trip.\n\nPairs seamlessly with a Critter Sensor set to Ignore In-Transit to remove only excess eggs without affecting vanilla Auto-Sweepers.";
                }
            }
        }

        public static class UI
        {
            public static class UISIDESCREENS
            {
                public static class SMART_CRITTER_SENSOR
                {
                    public static LocString IGNORE_IN_TRANSIT_LABEL = "Ignore In-Transit";

                    public static LocString IGNORE_IN_TRANSIT_TOOLTIP =
                        "When enabled, room count automatically ignores items already in conveyor transit:\n• Stored inside a Conveyor Loader\n• Moving along Conveyor Rails\n(Items currently carried by an Auto-Sweeper are still counted so sensor-controlled sweepers won't lose power and drop items mid-carry.)\n\nPairs with the Precision Egg Sweeper to fetch strictly 1 egg at a time and recount immediately on delivery, without affecting vanilla Auto-Sweepers.";
                }
            }
        }

        private static bool registered;
        private static string loadedPoPath;

        public static void RegisterAndLoadTranslations(string modDir)
        {
            if (!registered)
            {
                registered = true;
                Localization.RegisterForTranslation(typeof(STRINGS));
                RewriteStrings(typeof(STRINGS), null);
                SyncGlobalBuildingStrings();
            }

            string resolvedModDir = !string.IsNullOrEmpty(modDir)
                ? modDir
                : Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

            Localization.Locale locale = Localization.GetLocale();
            if (locale != null && !string.IsNullOrEmpty(resolvedModDir))
            {
                string translationsDir = Path.Combine(resolvedModDir, "translations");
                string poPath = null;

                if (!string.IsNullOrEmpty(locale.Code))
                {
                    string exactPath = Path.Combine(translationsDir, locale.Code + ".po");
                    if (File.Exists(exactPath))
                    {
                        poPath = exactPath;
                    }
                }

                if (poPath == null
                    && (locale.Lang == Localization.Language.Chinese
                        || (!string.IsNullOrEmpty(locale.Code)
                            && locale.Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase))))
                {
                    string zhFallback = Path.Combine(translationsDir, "zh.po");
                    if (File.Exists(zhFallback))
                    {
                        poPath = zhFallback;
                    }
                }

                if (poPath != null && !string.Equals(loadedPoPath, poPath, StringComparison.OrdinalIgnoreCase))
                {
                    Dictionary<string, string> loadedStrings = Localization.LoadStringsFile(poPath, false);
                    if (loadedStrings != null && loadedStrings.Count > 0)
                    {
                        Localization.OverloadStrings(loadedStrings);
                        RewriteStrings(typeof(STRINGS), loadedStrings);
                        SyncGlobalBuildingStrings();
                        loadedPoPath = poPath;
                        Debug.Log($"[SmartCritterSensor] Loaded {loadedStrings.Count} translations from {poPath}");
                        return;
                    }
                }
            }

            SyncGlobalBuildingStrings();
        }

        private static void RewriteStrings(Type type, Dictionary<string, string> loadedStrings)
        {
            string nsPrefix = typeof(STRINGS).Namespace + ".";

            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType != typeof(LocString))
                {
                    continue;
                }

                LocString loc = field.GetValue(null) as LocString;
                if (loc == null || !loc.key.IsValid())
                {
                    continue;
                }

                string keyString = loc.key.String;
                if (loadedStrings != null)
                {
                    if (loadedStrings.TryGetValue(keyString, out string translated))
                    {
                        loc = new LocString(translated, keyString);
                        field.SetValue(null, loc);
                    }
                    else if (!keyString.StartsWith(nsPrefix, StringComparison.Ordinal)
                        && loadedStrings.TryGetValue(nsPrefix + keyString, out translated))
                    {
                        loc = new LocString(translated, keyString);
                        field.SetValue(null, loc);
                    }
                }

                Strings.Add(keyString, loc.text);
            }

            foreach (Type nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.Static))
            {
                RewriteStrings(nested, loadedStrings);
            }
        }

        private static void SyncGlobalBuildingStrings()
        {
            string upperId = PrecisionEggSweeperConfig.ID.ToUpperInvariant();
            Strings.Add(
                $"STRINGS.BUILDINGS.PREFABS.{upperId}.NAME",
                BUILDINGS.PREFABS.PRECISIONEGGSWEEPER.NAME.text);
            Strings.Add(
                $"STRINGS.BUILDINGS.PREFABS.{upperId}.DESC",
                BUILDINGS.PREFABS.PRECISIONEGGSWEEPER.DESC.text);
            Strings.Add(
                $"STRINGS.BUILDINGS.PREFABS.{upperId}.EFFECT",
                BUILDINGS.PREFABS.PRECISIONEGGSWEEPER.EFFECT.text);
        }
    }
}
