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
        public const string PluginVersion = "0.2.4";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> EnableSponsorNullGuard { get; private set; }
        internal static ConfigEntry<bool> RelaxQualifierOverlapHardStop { get; private set; }
        internal static ConfigEntry<bool> EnableDatabaseEditorUnlocks { get; private set; }
        internal static ConfigEntry<bool> EnableIgsSystem { get; private set; }
        internal static ConfigEntry<bool> EnableIgsEmails { get; private set; }
        internal static ConfigEntry<bool> IgsTrackByPlayerCore { get; private set; }
        internal static ConfigEntry<bool> EnableDynamicMajorNaming { get; private set; }
        internal static ConfigEntry<string> MajorOrganizerList { get; private set; }
        internal static ConfigEntry<bool> EnableRealisticHostPool { get; private set; }
        internal static ConfigEntry<string> ExcludedHostNationIds { get; private set; }
        internal static ConfigEntry<string> CustomHostCityPool { get; private set; }
        internal static ConfigEntry<float> StickerMoneyMultiplier { get; private set; }
        internal static ConfigEntry<int> StickerMoneyLowOverride { get; private set; }
        internal static ConfigEntry<int> StickerMoneyHighOverride { get; private set; }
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
            EnableIgsEmails = Config.Bind("IntelGrandSlam", "EnableIgsEmails", true,
                "Send an in-game inbox email acknowledging Intel Grand Slam champions and Giant-Killer spoilers.");
            IgsTrackByPlayerCore = Config.Bind("IntelGrandSlam", "IgsTrackByPlayerCore", true,
                "Require a 3-of-5 player core to maintain Intel Grand Slam progress (real ESL rules; roster rebuilds reset progress and transferred cores keep their wins).");
            EnableDynamicMajorNaming = Config.Bind("NamingAndHosts", "EnableDynamicMajorNaming", true,
                "Enable dynamic CS Major tournament organizer naming (PGL, BLAST.tv, IEM, StarLadder, ELEAGUE, ESL One, FACEIT, DreamHack, MLG, Perfect World).");
            MajorOrganizerList = Config.Bind("NamingAndHosts", "MajorOrganizerList", "",
                "Optional comma-separated custom Major TO list (blank = curated regional CS Major TO pool).");
            EnableRealisticHostPool = Config.Bind("NamingAndHosts", "EnableRealisticHostPool", true,
                "Restrict dynamic LAN host rolls to curated realistic CS LAN/Major cities and exclude blocked nations.");
            ExcludedHostNationIds = Config.Bind("NamingAndHosts", "ExcludedHostNationIds", "1,12,24,30,44,45,47,73,82,88,95,99,105,109",
                "Comma-separated nation IDs blocked from hosting dynamic tournaments (Russia=82, Belarus=12, Ukraine=99, etc.).");
            CustomHostCityPool = Config.Bind("NamingAndHosts", "CustomHostCityPool", "",
                "Optional global CSV override of NationId:CityName entries (e.g. '27:Copenhagen,34:Paris,102:Austin').");
            StickerMoneyMultiplier = Config.Bind("MajorStickers", "StickerMoneyMultiplier", 1.0f,
                "Multiplier applied to Major sticker money pools (e.g. 10.0 turns $6.5M-$7M into $65M-$70M, 15.0 into Paris-era ~$100M).");
            StickerMoneyLowOverride = Config.Bind("MajorStickers", "StickerMoneyLowOverride", 0,
                "Optional absolute minimum Major sticker pool override in USD (0 = use DB value * multiplier; supports up to $2,000,000,000).");
            StickerMoneyHighOverride = Config.Bind("MajorStickers", "StickerMoneyHighOverride", 0,
                "Optional absolute maximum Major sticker pool override in USD (0 = use DB value * multiplier; supports up to $2,000,000,000).");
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
