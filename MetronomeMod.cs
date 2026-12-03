using System;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace Metronome
{
    public static class MetronomeMod
    {
        internal static UnityModManager.ModEntry Entry { get; private set; }
        internal static PracticeSettings Settings { get; private set; }
        internal static PracticeRuntime Runtime { get; private set; }
        private static Harmony harmony;
        private static readonly SettingsView View = new SettingsView();

        public static bool Load(UnityModManager.ModEntry entry)
        {
            Entry = entry;
            Settings = UnityModManager.ModSettings.Load<PracticeSettings>(entry);
            Settings.Normalize();
            entry.OnToggle = Toggle;
            entry.OnGUI = _ => View.Draw(Settings);
            entry.OnSaveGUI = _ => Save();
            return true;
        }

        internal static string Label(string chinese, string english) => Settings.Language == PracticeLanguage.English ? english : chinese;

        internal static void Save() => Settings.Save(Entry);

        private static bool Toggle(UnityModManager.ModEntry entry, bool enabled)
        {
            if (!enabled)
            {
                if (Runtime != null)
                {
                    Runtime.ShutDown();
                    UnityEngine.Object.Destroy(Runtime.gameObject);
                    Runtime = null;
                }
                harmony?.UnpatchAll(entry.Info.Id);
                harmony = null;
                View.ReleaseTextures();
                return true;
            }

            try
            {
                harmony = new Harmony(entry.Info.Id);
                harmony.Patch(AccessTools.Method(typeof(scrLevelMaker), nameof(scrLevelMaker.CalculateFloorEntryTimes)),
                    postfix: new HarmonyMethod(typeof(MetronomeMod), nameof(OnFloorTimesRecalculated)));
                var root = new GameObject("Metronome");
                UnityEngine.Object.DontDestroyOnLoad(root);
                Runtime = root.AddComponent<PracticeRuntime>();
                return true;
            }
            catch (Exception error)
            {
                harmony?.UnpatchAll(entry.Info.Id);
                harmony = null;
                entry.Logger.Error(error.ToString());
                return false;
            }
        }

        private static void OnFloorTimesRecalculated(scrLevelMaker __instance)
        {
            if (Runtime != null)
                Runtime.Invalidate(__instance);
        }
    }
}
