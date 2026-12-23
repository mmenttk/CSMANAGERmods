using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using PlayerBiographies.Core;

namespace PlayerBiographies
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.playerbiographies";
        public const string PluginName = "Player Biographies";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<string> ComedyTone { get; private set; }
        internal static ConfigEntry<bool> ShowMediaTaglineBadge { get; private set; }
        internal static ConfigEntry<bool> RespectScoutingFogOfWar { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Player Biographies.");
            ComedyTone = Config.Bind("General", "ComedyTone", "Roast",
                "Roast (deadpan FM + HLTV/Liquipedia humor) or CleanFm (straight FM encyclopedia prose).");
            ShowMediaTaglineBadge = Config.Bind("General", "ShowMediaTaglineBadge", true,
                "Show the compact FM-style media description pill badge in the player page header.");
            RespectScoutingFogOfWar = Config.Bind("General", "RespectScoutingFogOfWar", false,
                "When true, unscouted personality and deep skill details show vague pundit rumors instead of exact roasts.");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs for player biography generation.");

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded (tone={GetConfiguredTone()}).");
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

        internal static BioTone GetConfiguredTone()
        {
            return string.Equals(ComedyTone?.Value, "CleanFm", StringComparison.OrdinalIgnoreCase)
                ? BioTone.CleanFm
                : BioTone.Roast;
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
