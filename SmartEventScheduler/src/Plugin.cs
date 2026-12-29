using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace SmartEventScheduler
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.smarteventscheduler";
        public const string PluginName = "Smart Event Scheduler";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> EnableSmartAiSkipping { get; private set; }
        internal static ConfigEntry<float> MinBurnoutToSkip { get; private set; }
        internal static ConfigEntry<int> MaxUpcomingEventsBeforeSkip { get; private set; }
        internal static ConfigEntry<float> SkipAggressiveness { get; private set; }
        internal static ConfigEntry<bool> NeverSkipMajorOrTier15 { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Smart Event Scheduler (keep ON so Settings -> Mods can toggle it live).");
            EnableSmartAiSkipping = Config.Bind("General", "EnableSmartAiSkipping", false,
                "Allow fatigued/congested AI teams to skip non-Major invites so 20-event calendars breathe realistically (OFF by default).");
            MinBurnoutToSkip = Config.Bind("General", "MinBurnoutToSkip", 35.0f,
                "Average roster burnout (0-100) threshold where AI teams start considering skipping events.");
            MaxUpcomingEventsBeforeSkip = Config.Bind("General", "MaxUpcomingEventsBeforeSkip", 3,
                "Upcoming tournament count threshold where AI teams start skipping extra invites.");
            SkipAggressiveness = Config.Bind("General", "SkipAggressiveness", 1.0f,
                "Multiplier for AI event-skip probability (0.5 = rare, 1.0 = balanced, 1.5 = aggressive).");
            NeverSkipMajorOrTier15 = Config.Bind("General", "NeverSkipMajorOrTier15", true,
                "Prevent AI teams from ever skipping Majors or reputation 15+ flagship events.");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs when AI teams skip invites.");

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded (active={EnableSmartAiSkipping.Value}).");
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
