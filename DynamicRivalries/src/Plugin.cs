using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace DynamicRivalries
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.dynamicrivalries";
        public const string PluginName = "Dynamic Rivalries";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> EnableDynamicRivalries { get; private set; }
        internal static ConfigEntry<bool> ShowMatchPrepDerbyBanner { get; private set; }
        internal static ConfigEntry<bool> EnableDerbyGameplayStakes { get; private set; }
        internal static ConfigEntry<float> DerbyIntensityMultiplier { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Dynamic Rivalries (keep ON so Settings -> Mods can toggle it live).");
            EnableDynamicRivalries = Config.Bind("General", "EnableDynamicRivalries", false,
                "Enable auto-detected team rivalries, derby banners, and rivalry stakes (OFF by default).");
            ShowMatchPrepDerbyBanner = Config.Bind("General", "ShowMatchPrepDerbyBanner", true,
                "Show the rivalry tier and storyline banner on the Match Prep screen.");
            EnableDerbyGameplayStakes = Config.Bind("General", "EnableDerbyGameplayStakes", true,
                "Apply a subtle aggression/composure/reactions boost in Rivalry/Derby/Blood Feud matches.");
            DerbyIntensityMultiplier = Config.Bind("General", "DerbyIntensityMultiplier", 1.0f,
                "Multiplier for derby gameplay stakes (0.5 = subtle, 1.0 = default, 1.5 = intense).");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs for rivalry calculations.");

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded (active={EnableDynamicRivalries.Value}).");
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
    }
}
