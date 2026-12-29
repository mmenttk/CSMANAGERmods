using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace BetterTransfers
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.bettertransfers";
        public const string PluginName = "Better Transfers";
        public const string PluginVersion = "0.2.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> FixTransferEvaluationBugs { get; private set; }
        internal static ConfigEntry<bool> ProtectUserMidTournament { get; private set; }
        internal static ConfigEntry<bool> CalmAiVultures { get; private set; }
        internal static ConfigEntry<bool> ProtectUserStarters { get; private set; }
        internal static ConfigEntry<bool> FreezeAllAiTransfers { get; private set; }
        internal static ConfigEntry<bool> FixStaffRevolvingDoor { get; private set; }
        internal static ConfigEntry<bool> FixRandomAiStaffFiring { get; private set; }
        internal static ConfigEntry<bool> StabilizeAiHeadCoachFiring { get; private set; }
        internal static ConfigEntry<bool> ImproveAiStaffHiring { get; private set; }
        internal static ConfigEntry<bool> ProtectUserStaff { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Better Transfers patches.");
            FixTransferEvaluationBugs = Config.Bind("TransferBugfixes", "FixTransferEvaluationBugs", true,
                "Fix vanilla Team.GetCommonPlayerScore absoluteNumber:true bug (which rewarded below-ideal skill) and Team.FillPlayerTransferInterests role-score typos.");
            ProtectUserMidTournament = Config.Bind("AiTransferSanity", "ProtectUserMidTournament", true,
                "Bug 13: Give the player's team the same active-tournament raid protection as AI teams.");
            CalmAiVultures = Config.Bind("AiTransferSanity", "CalmAiVultures", true,
                "Bug 13: Reduce downgrade churn by full 5-man AI rosters and block downgrade signings over non-leaving starters.");
            ProtectUserStarters = Config.Bind("AiTransferSanity", "ProtectUserStarters", false,
                "Bug 13: Prevent AI teams from bidding on your active (non-benched, non-listed) starters.");
            FreezeAllAiTransfers = Config.Bind("AiTransferSanity", "FreezeAllAiTransfers", false,
                "Bug 13: Freeze AI player/staff transfers while keeping Profile.ApplyForJob working.");
            FixStaffRevolvingDoor = Config.Bind("StaffStability", "FixStaffRevolvingDoor", true,
                "Master toggle for AI staff stability fixes (prevents vanilla's staff revolving door).");
            FixRandomAiStaffFiring = Config.Bind("StaffStability", "FixRandomAiStaffFiring", true,
                "Fix vanilla DashboardManager.AiFireStaff weekly random firing of best support staff; only rarely release long-tenured, underqualified support staff.");
            StabilizeAiHeadCoachFiring = Config.Bind("StaffStability", "StabilizeAiHeadCoachFiring", true,
                "Fix DashboardManager.UpdateJobSecurity inverted Lerp, enforce a 6-month Head Coach honeymoon, calm weekly sack odds, and grant a 90-day grace period after AI coaching changes.");
            ImproveAiStaffHiring = Config.Bind("StaffStability", "ImproveAiStaffHiring", true,
                "Fix Team.FillStaffTransferInterests to evaluate real role skill & potential, prevent lateral/downgrade incumbent churn, block self-bidding, check contract interest, favor free agents, and stop 6-month AI-to-AI poaching dominoes.");
            ProtectUserStaff = Config.Bind("StaffStability", "ProtectUserStaff", false,
                "Prevent AI teams from poaching your contracted staff (matches ProtectUserStarters).");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit detailed diagnostic logs for AI transfer evaluations and bids.");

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
