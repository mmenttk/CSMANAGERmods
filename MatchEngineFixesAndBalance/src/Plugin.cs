using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace MatchEngineFixesAndBalance
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.matchenginefixes";
        public const string PluginName = "Match Engine Fixes & Balance";
        public const string PluginVersion = "0.2.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }

        // CoreBugfixes (1.12013 spec)
        internal static ConfigEntry<bool> FixSniperKills { get; private set; }
        internal static ConfigEntry<bool> FixFlashAssists { get; private set; }
        internal static ConfigEntry<bool> FixComposureStat { get; private set; }
        internal static ConfigEntry<bool> FixSkillCap20 { get; private set; }
        internal static ConfigEntry<bool> FixAITimeoutHijack { get; private set; }
        internal static ConfigEntry<bool> Fix2DShootingHesitation { get; private set; }
        internal static ConfigEntry<bool> FixRecentMatchesSort { get; private set; }
        internal static ConfigEntry<bool> FixTop30StatFilter { get; private set; }
        internal static ConfigEntry<bool> Fix2DUtilityUsage { get; private set; }
        internal static ConfigEntry<bool> EnableMetaStratGenerator { get; private set; }

        // QuickSimBugfixes (1.12013 spec)
        internal static ConfigEntry<bool> FixQuickSimMultiManFights { get; private set; }
        internal static ConfigEntry<bool> FixQuickSimCoverRoll { get; private set; }
        internal static ConfigEntry<bool> FixQuickSimRoundMomentum { get; private set; }
        internal static ConfigEntry<bool> FixQuickSimUtilityInFights { get; private set; }

        // QuickSimBalance & EconomyBalance
        internal static ConfigEntry<bool> BalanceQuickSimSideAdvantage { get; private set; }
        internal static ConfigEntry<bool> EnableQuickSimMapSideBalance { get; private set; }
        internal static ConfigEntry<bool> FixEconomyDeathSpiral { get; private set; }

        // RealisticMatchVariance
        internal static ConfigEntry<bool> EnableAntiSnowballVariance { get; private set; }
        internal static ConfigEntry<bool> RemoveIglSkillNerf { get; private set; }
        internal static ConfigEntry<bool> CompressBulletHitVariance { get; private set; }
        internal static ConfigEntry<bool> EnableIglTacticalImpact { get; private set; }

        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Match Engine Fixes & Balance patches.");

            // CoreBugfixes
            FixSniperKills = Config.Bind("CoreBugfixes", "FixSniperKills", true,
                "Bug 5: Check shooter's weapon instead of victim's weapon when recording sniper kills in MatchUtil.CreateRoundPlayerStat.");
            FixFlashAssists = Config.Bind("CoreBugfixes", "FixFlashAssists", true,
                "Bug 6: Track flash throwers in 2D matches and credit MapPlayerStat.flashAssists on flashed kills (also feeds Rating 2.1).");
            FixComposureStat = Config.Bind("CoreBugfixes", "FixComposureStat", true,
                "Bug 7: Apply a composure-based mood floor inside BaseMatchPlayer.GetTotalMood.");
            FixSkillCap20 = Config.Bind("CoreBugfixes", "FixSkillCap20", true,
                "Bug 8: Clamp PlayerSkills.ChangeSkill maximum to 20 instead of 20.5f.");
            FixAITimeoutHijack = Config.Bind("CoreBugfixes", "FixAITimeoutHijack", true,
                "Bug 9: Do not run AI pep talk or tactical changes when the player called the timeout.");
            Fix2DShootingHesitation = Config.Bind("CoreBugfixes", "Fix2DShootingHesitation", true,
                "Bug 10: Remove shooting hesitation in clear LOS when residual recoil is below 0.25f.");
            FixRecentMatchesSort = Config.Bind("CoreBugfixes", "FixRecentMatchesSort", true,
                "Bug 11: Sort DataHandler.FindRecentMatches newest-first (descending) instead of oldest-first so News Recent Matches and H2H panels show actual recent matches.");
            FixTop30StatFilter = Config.Bind("CoreBugfixes", "FixTop30StatFilter", true,
                "Bug 12: Fix PlayerCareerStat.IsEligible(top30) checking opponentRank != top30 instead of opponentRank >= top30 (top30 + top10).");
            Fix2DUtilityUsage = Config.Bind("CoreBugfixes", "Fix2DUtilityUsage", true,
                "Bug 13: Fix 2D engine utility bugs (backwards smoke-hoarding timer, unspotted offensive util Catch-22, and 0/0 NaN flash & HE spotted-enemy targeting) for both player and AI teams.");
            EnableMetaStratGenerator = Config.Bind("CoreBugfixes", "EnableMetaStratGenerator", true,
                "Add a 1-click 'Auto-Gen Meta Strats' button in the Tactics Playbook editor that builds pro-meta T/CT custom strats using each map's real zones and smokeTarget utility points.");

            // QuickSimBugfixes
            FixQuickSimMultiManFights = Config.Bind("QuickSimBugfixes", "FixQuickSimMultiManFights", true,
                "Bug 1: Enable multi-man fights / crossfires / trade-fragging in Quick Sim (GetPlayersForFightRound).");
            FixQuickSimCoverRoll = Config.Bind("QuickSimBugfixes", "FixQuickSimCoverRoll", true,
                "Bug 2: Fix DoIsPlayerInCover immediately overwriting rolled cover state with false.");
            FixQuickSimRoundMomentum = Config.Bind("QuickSimBugfixes", "FixQuickSimRoundMomentum", true,
                "Bug 3: Preserve decaying moodChangesFromRounds momentum across Quick Sim rounds.");
            FixQuickSimUtilityInFights = Config.Bind("QuickSimBugfixes", "FixQuickSimUtilityInFights", true,
                "Bug 4: Wire team carried utility scores into Quick Sim DoShootingChance.");

            // QuickSimBalance & EconomyBalance
            BalanceQuickSimSideAdvantage = Config.Bind("QuickSimBalance", "BalanceQuickSimSideAdvantage", true,
                "Balance Quick Sim site defense vs 5-man T executes: cap fight wave size, apply defender cover/angle-hold advantage, fast-rotate a CT anchor on executes, normalize utility by fighter count, and fix contested plants / empty-site defuse odds.");
            EnableQuickSimMapSideBalance = Config.Bind("QuickSimBalance", "EnableQuickSimMapSideBalance", true,
                "Wire each map's aLaneDefendDifficulty / bLaneDefendDifficulty / midLaneDefendDifficulty from the database into Quick Sim lane hold cover & accuracy so CT-sided maps (Train/Overpass) and T-sided maps (Anubis) play accurately.");
            FixEconomyDeathSpiral = Config.Bind("EconomyBalance", "FixEconomyDeathSpiral", true,
                "Fix backwards eco cash reserve, lower full-buy threshold at high loss bonus ($2,900-$3,400) to break the eternal Fullbuy->HardEco death spiral, and upgrade carried Tier<=3 SMGs to rifles when flush on full-buy rounds.");

            // RealisticMatchVariance
            EnableAntiSnowballVariance = Config.Bind("RealisticMatchVariance", "EnableAntiSnowballVariance", true,
                "Dampen UpdateCurrentSkills mood/cohesion/mapComfort/burnout cliffs and center consistency around 1.0 instead of a [0.5, 1.0] penalty-only cliff. Mood itself drops naturally so 2D mood UI and AI timeouts (< 70 avg mood) work properly.");
            RemoveIglSkillNerf = Config.Bind("RealisticMatchVariance", "RemoveIglSkillNerf", true,
                "Remove the silent -10% non-mental skill nerf applied to every team's IGL in BaseMatchPlayer.UpdateCurrentSkills.");
            CompressBulletHitVariance = Config.Bind("RealisticMatchVariance", "CompressBulletHitVariance", true,
                "Compress BaseMatchPlayer.CheckIfBulletHits skill accuracy multiplier from [0.78, 1.15] to [0.86, 1.09] so aim duels don't snowball hitChance^2 into extreme KPR maps.");
            EnableIglTacticalImpact = Config.Bind("RealisticMatchVariance", "EnableIglTacticalImpact", true,
                "Wire unused BaseMatchTeam.GetDecisionPower() and IGL Leadership/Overview/Decisions into team tactical execution (+4-5.5% for elite IGLs, -3-4.5% for no-IGL PUGs), sharper CT fast-rotates, better overview reads (Quick Sim + 2D), and an anti-tilt leadership shield on round losses.");

            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit detailed diagnostic logs for match engine fixes and balance adjustments.");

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
