using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace MR15Mode
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.mr15mode";
        public const string PluginName = "MR15 Classic Mode";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<int> RoundsPerHalf { get; private set; }
        internal static ConfigEntry<int> OvertimeRoundsPerHalf { get; private set; }
        internal static ConfigEntry<int> OvertimeStartMoney { get; private set; }
        internal static ConfigEntry<bool> ClassicLossBonusStart { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }
        internal static bool IsActive => EnableMod != null && EnableMod.Value;

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for MR15 Classic Mode patches.");
            RoundsPerHalf = Config.Bind("Format", "RoundsPerHalf", 15,
                new ConfigDescription(
                    "Rounds played per regulation half (15 = classic CS:GO MR15, first to 16; 12 = vanilla CS2 MR12, first to 13).",
                    new AcceptableValueRange<int>(6, 30)));
            OvertimeRoundsPerHalf = Config.Bind("Format", "OvertimeRoundsPerHalf", 3,
                new ConfigDescription(
                    "Rounds played per overtime half (3 = standard MR3 OT; 5 = classic MR5 OT).",
                    new AcceptableValueRange<int>(1, 10)));
            OvertimeStartMoney = Config.Bind("Economy", "OvertimeStartMoney", 10000,
                new ConfigDescription(
                    "Starting cash for each player at the beginning of each overtime half (10000 = classic CS:GO; 16000 = vanilla CS2).",
                    new AcceptableValueRange<int>(800, 60000)));
            ClassicLossBonusStart = Config.Bind("Economy", "ClassicLossBonusStart", false,
                "If true, reset half loss bonus to $1400 (pre-2019 CS:GO) instead of vanilla $1900.");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit detailed diagnostic logs for MR15 half resets and map winners.");

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                if (IsActive)
                {
                    Log.LogInfo($"{PluginName} {PluginVersion} loaded (MR{RoundsPerHalf.Value}, first to {RoundsPerHalf.Value + 1}, OT MR{OvertimeRoundsPerHalf.Value}, OT ${OvertimeStartMoney.Value}).");
                }
                else
                {
                    Log.LogInfo($"{PluginName} {PluginVersion} loaded (disabled via config; toggle available in Settings -> Match Engine).");
                }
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
