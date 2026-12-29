using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace GodModeObserver
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.godmodeobserver";
        public const string PluginName = "God Mode & Observer";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> ShowTopBarButton { get; private set; }
        internal static ConfigEntry<bool> AutoDismissObserverEmails { get; private set; }
        internal static ConfigEntry<bool> SkipTimePanelAnimationInTurboSim { get; private set; }
        internal static ConfigEntry<int> TurboHoursPerFrame { get; private set; }
        internal static ConfigEntry<bool> PauseOnMajorFinal { get; private set; }
        internal static ConfigEntry<bool> PauseOnBigEventFinal { get; private set; }
        internal static ConfigEntry<bool> PauseOnFollowedTeamMatch { get; private set; }
        internal static ConfigEntry<bool> PauseOnTop20Reveal { get; private set; }
        internal static ConfigEntry<bool> RevealAllPlayerKnowledge { get; private set; }
        internal static ConfigEntry<bool> AutoGodVisionInObserver { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for God Mode & World Observer.");
            ShowTopBarButton = Config.Bind("General", "ShowTopBarButton", true,
                "Show the God Mode button in the dashboard top bar.");

            AutoDismissObserverEmails = Config.Bind("Observer", "AutoDismissObserverEmails", true,
                "Automatically mark routine unread/must-respond emails as read during Turbo Auto-Sim (preserves active job offers you applied for).");
            SkipTimePanelAnimationInTurboSim = Config.Bind("Observer", "SkipTimePanelAnimationInTurboSim", true,
                "Skip the 0.32s day-slide animation while Turbo Auto-Sim is running so seasons fly by cleanly.");
            TurboHoursPerFrame = Config.Bind("Observer", "TurboHoursPerFrame", 24,
                "Hours advanced per frame during Turbo Auto-Sim (1-24; 24 = 1 full day per frame).");

            PauseOnMajorFinal = Config.Bind("PauseTriggers", "PauseOnMajorFinal", true,
                "Auto-pause Turbo Auto-Sim on Major Grand Final days so you can Watch 2D.");
            PauseOnBigEventFinal = Config.Bind("PauseTriggers", "PauseOnBigEventFinal", false,
                "Auto-pause Turbo Auto-Sim on Big Event / Super-Elite (rep >= 17) Grand Finals.");
            PauseOnFollowedTeamMatch = Config.Bind("PauseTriggers", "PauseOnFollowedTeamMatch", true,
                "Auto-pause Turbo Auto-Sim whenever a Followed Team plays a match.");
            PauseOnTop20Reveal = Config.Bind("PauseTriggers", "PauseOnTop20Reveal", true,
                "Auto-pause Turbo Auto-Sim on December 30 (HLTV Top 20 Awards Day).");

            RevealAllPlayerKnowledge = Config.Bind("GodVision", "RevealAllPlayerKnowledge", false,
                "Omniscient scouting reveal: see exact skills, potential (PA), personality, mood, burnout, and positions of every player.");
            AutoGodVisionInObserver = Config.Bind("GodVision", "AutoGodVisionInObserver", true,
                "Automatically enable God Vision whenever you are in unemployed Observer Mode.");

            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit detailed logs for Turbo Sim triggers, GOTV spectating, and Commissioner actions.");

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

        internal static bool IsGodVisionActive()
        {
            if (EnableMod != null && !EnableMod.Value)
            {
                return false;
            }
            if (RevealAllPlayerKnowledge != null && RevealAllPlayerKnowledge.Value)
            {
                return true;
            }
            return (AutoGodVisionInObserver == null || AutoGodVisionInObserver.Value)
                && DataHandler.profile != null
                && DataHandler.profile.team == 0;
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
