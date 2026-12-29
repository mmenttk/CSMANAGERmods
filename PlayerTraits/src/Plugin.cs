using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace PlayerTraits
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.playertraits";
        public const string PluginName = "Player Traits";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> EnableMatchEffects { get; private set; }
        internal static ConfigEntry<float> EffectStrengthMultiplier { get; private set; }
        internal static ConfigEntry<bool> ShowProfileBadges { get; private set; }
        internal static ConfigEntry<int> MaxTraitsPerPlayer { get; private set; }
        internal static ConfigEntry<bool> RespectScoutingFogOfWar { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Player Traits.");
            EnableMatchEffects = Config.Bind("General", "EnableMatchEffects", true,
                "Apply subtle trait modifiers during Quick Sim and 2D Sim matches.");
            EffectStrengthMultiplier = Config.Bind("General", "EffectStrengthMultiplier", 1.0f,
                "Scales trait gameplay modifiers (0.5 = subtle, 1.0 = default, 1.5 = pronounced).");
            ShowProfileBadges = Config.Bind("General", "ShowProfileBadges", true,
                "Display color-coded trait badges with hover tooltips on the Player Profile page.");
            MaxTraitsPerPlayer = Config.Bind("General", "MaxTraitsPerPlayer", 3,
                "Maximum number of traits shown/applied per player (clamped 1 to 4).");
            RespectScoutingFogOfWar = Config.Bind("General", "RespectScoutingFogOfWar", false,
                "When true, hides trait badges on players with scouting knowledge below 6.");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs for trait evaluation and clutch activations.");

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded (matchEffects={EnableMatchEffects.Value}, strength={EffectStrengthMultiplier.Value:F2}).");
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
