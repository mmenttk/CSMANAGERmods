using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace PlayerRetraining
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.playerretraining";
        public const string PluginName = "Player Retraining";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> EnablePlayerRetraining { get; private set; }
        internal static ConfigEntry<float> RetrainingSpeedMultiplier { get; private set; }
        internal static ConfigEntry<float> WeeklyBurnoutCost { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Player Retraining (keep ON so Settings -> Mods can toggle it live).");
            EnablePlayerRetraining = Config.Bind("General", "EnablePlayerRetraining", false,
                "Enable FM-style player retraining for IGL, Sniper, and all 9 map positions (OFF by default).");
            RetrainingSpeedMultiplier = Config.Bind("General", "RetrainingSpeedMultiplier", 1.0f,
                "Speed multiplier for weekly retraining progress (0.5 = slow, 1.0 = ~4.5 months, 2.0 = fast).");
            WeeklyBurnoutCost = Config.Bind("General", "WeeklyBurnoutCost", 0.015f,
                "Extra normalized practice burnout applied per training week while retraining (0 to disable).");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs for retraining progress ticks and completions.");

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded (active={EnablePlayerRetraining.Value}).");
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
