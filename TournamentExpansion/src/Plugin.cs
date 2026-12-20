using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace TournamentExpansion
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.tournamentexpansion";
        public const string PluginName = "Tournament System Expansion";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> EnableSponsorNullGuard { get; private set; }
        internal static ConfigEntry<bool> RelaxQualifierOverlapHardStop { get; private set; }
        internal static ConfigEntry<bool> EnableDatabaseEditorUnlocks { get; private set; }
        internal static ConfigEntry<bool> EnableIgsSystem { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Tournament System Expansion patches.");
            EnableSponsorNullGuard = Config.Bind("Stability", "EnableSponsorNullGuard", true,
                "Guard DashboardManager.ShowFinanceSponsors against null tournaments after pruning.");
            RelaxQualifierOverlapHardStop = Config.Bind("Qualifiers", "RelaxQualifierOverlapHardStop", true,
                "Do not block teams from entering a qualifier tournament solely because of its linked parent tournament LAN dates.");
            EnableDatabaseEditorUnlocks = Config.Bind("DatabaseEditor", "EnableDatabaseEditorUnlocks", true,
                "Unlock editing Major (template 9) and League templates, expose Double Elimination format, and relax non-power-of-2 / odd-league validation in the in-game DB Editor.");
            EnableIgsSystem = Config.Bind("CompetitiveSystems", "EnableIgsSystem", true,
                "Enable Intel Grand Slam (IGS) race tracking, $1M Grand Slam prize, $100k spoiler bonus, and native Tournaments Home tracker.");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit detailed diagnostic logs for bracket generation, match routing, and qualifier resolution.");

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
