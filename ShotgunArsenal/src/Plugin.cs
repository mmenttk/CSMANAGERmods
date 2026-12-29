using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ShotgunArsenal
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.shotgunarsenal";
        public const string PluginName = "Shotgun Arsenal";
        public const string PluginVersion = "0.2.1";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<float> BuyFrequencyMultiplier { get; private set; }
        internal static ConfigEntry<bool> EnableCloseRangePelletPhysics { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        internal static bool IsActive => EnableMod == null || EnableMod.Value;

        internal static string AssetsDir
        {
            get
            {
                string dllPath = Instance != null ? Instance.Info.Location : Assembly.GetExecutingAssembly().Location;
                return Path.Combine(Path.GetDirectoryName(dllPath) ?? ".", "assets");
            }
        }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Shotgun Arsenal (XM1014, MAG-7, Nova, Sawed-Off).");
            BuyFrequencyMultiplier = Config.Bind("General", "BuyFrequencyMultiplier", 1.0f,
                "Multiplier on realistic pro-CS shotgun buy rates (default 1.0 ~= 2-5% of kills; range 0.0-3.0).");
            EnableCloseRangePelletPhysics = Config.Bind("General", "EnableCloseRangePelletPhysics", true,
                "Apply true multi-pellet distance damage falloff and close-range accuracy curve to shotguns (bypasses vanilla 85% dropoff floor).");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs for shotgun buys and asset loading.");

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                string state = EnableMod.Value ? "enabled" : "disabled (toggleable in Settings)";
                Log.LogInfo($"{PluginName} {PluginVersion} loaded — {state} (buyMult={BuyFrequencyMultiplier.Value:F2}).");
            }
            catch (Exception ex)
            {
                Log.LogError($"Failed to initialize {PluginName}: {ex}");
            }
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }

        internal static void LogVerbose(string message)
        {
            if (VerboseLogging != null && VerboseLogging.Value)
            {
                Log?.LogInfo(message);
            }
        }
    }
}
