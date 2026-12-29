using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace EsportsHistory
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.esportshistory";
        public const string PluginName = "Esports History";
        public const string PluginVersion = "0.2.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> ShowTopBarHistoryButton { get; private set; }
        internal static ConfigEntry<bool> ShowMatchPrepH2H { get; private set; }
        internal static ConfigEntry<bool> ArchiveRetiredPlayers { get; private set; }
        internal static ConfigEntry<int> MinMapsToArchive { get; private set; }
        internal static ConfigEntry<bool> EnableRetiredPlayersToStaff { get; private set; }
        internal static ConfigEntry<float> ConversionChanceMultiplier { get; private set; }
        internal static ConfigEntry<int> MinCareerMapsForStaff { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Esports History.");
            ShowTopBarHistoryButton = Config.Bind("General", "ShowTopBarHistoryButton", true,
                "Inject the 'History' button next to News in the top bar.");
            ShowMatchPrepH2H = Config.Bind("General", "ShowMatchPrepH2H", true,
                "Show the compact Head-to-Head & recent form banner on the Match Prep screen.");
            ArchiveRetiredPlayers = Config.Bind("General", "ArchiveRetiredPlayers", true,
                "Persist retired players to a save sidecar before vanilla removes them from the database.");
            MinMapsToArchive = Config.Bind("General", "MinMapsToArchive", 10,
                "Minimum career maps required to archive a retiring player (players with any trophy/award are always archived).");
            EnableRetiredPlayersToStaff = Config.Bind("RetiredToStaff", "EnableRetiredPlayersToStaff", true,
                "Convert qualifying retiring players/IGLs into free-agent Coaches, Analysts, Performance Coaches, Scouts, or Academy Heads.");
            ConversionChanceMultiplier = Config.Bind("RetiredToStaff", "ConversionChanceMultiplier", 1.0f,
                "Multiplier for retired-player-to-staff conversion chance (0 disables, 1.0 = default, 2.0 = twice as likely).");
            MinCareerMapsForStaff = Config.Bind("RetiredToStaff", "MinCareerMapsForStaff", 15,
                "Minimum career maps required to transition into staff (trophy winners bypass this gate).");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs for history archival and UI refreshes.");

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded.");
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
