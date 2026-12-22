using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace BetterRatingsAndAwards
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.betterratings";
        public const string PluginName = "Better Ratings & Awards";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> EnableRating21Maths { get; private set; }
        internal static ConfigEntry<bool> EnableWeightedMvpAndTop20 { get; private set; }
        internal static ConfigEntry<bool> EnableDynamicMvpEvp { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Better Ratings & Awards patches.");
            EnableRating21Maths = Config.Bind("Ratings", "EnableRating21Maths", true,
                "Replace vanilla Rating 1.0 with recalibrated HLTV Rating 2.1-style maths (normalized assists, ADR, KAST, multi-kill & opening Impact).");
            EnableWeightedMvpAndTop20 = Config.Bind("Awards", "EnableWeightedMvpAndTop20", true,
                "Enable prestige-tiered MVP/EVP weights, playoff-weighted performance MVP selection, and balanced HLTV-style Top 20 Players of the Year.");
            EnableDynamicMvpEvp = Config.Bind("Awards", "EnableDynamicMvpEvp", true,
                "Dynamically determine MVP/EVP eligibility and EVP counts from tournament field strength (Top-10/Top-20 teams), annual big-event calendar density, and actual player performance merit.");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit detailed diagnostic logs for ratings, MVP/EVP selection, and Top 20 calculations.");

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded and Harmony patches applied.");
            }
            catch (Exception ex)
            {
                Log.LogError($"Failed to initialize {PluginName}: {ex}");
            }
        }

        private void OnDestroy()
        {
            try
            {
                _harmony?.UnpatchSelf();
            }
            catch (Exception ex)
            {
                Log?.LogError($"Error unpatching {PluginName}: {ex}");
            }
        }

        internal static void LogVerbose(string message)
        {
            if (VerboseLogging != null && VerboseLogging.Value)
            {
                Log?.LogInfo($"[Verbose] {message}");
            }
        }
    }
}
