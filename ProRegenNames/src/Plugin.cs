using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using ProRegenNames.Core;

namespace ProRegenNames
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.proregennames";
        public const string PluginName = "Pro Regen Names";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> UseRegionalFlavor { get; private set; }
        internal static ConfigEntry<bool> AllowSubtleLeet { get; private set; }
        internal static ConfigEntry<bool> AllowShortCapsTags { get; private set; }
        internal static ConfigEntry<string> CustomNamesFile { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        internal static List<string> CustomHandles { get; private set; } = new List<string>();

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Pro Regen Names (replaces vanilla random alphanumeric regen suffixes).");
            UseRegionalFlavor = Config.Bind("General", "UseRegionalFlavor", true,
                "Bias generated regen handles toward the player's nation/region.");
            AllowSubtleLeet = Config.Bind("General", "AllowSubtleLeet", true,
                "Allow occasional subtle 1-character leet swaps (o->0, i->1, e->3, a->4) like v0lk or k1ro.");
            AllowShortCapsTags = Config.Bind("General", "AllowShortCapsTags", true,
                "Allow occasional 3-4 letter ALL-CAPS pro tags like KRN or VLX.");
            CustomNamesFile = Config.Bind("General", "CustomNamesFile", "custom_regen_names.txt",
                "Optional text file inside BepInEx/config with one extra handle per line (# comments allowed).");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs for generated regen handles.");

            LoadCustomHandles();

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded ({CustomHandles.Count} custom handles).");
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

        private void LoadCustomHandles()
        {
            CustomHandles = new List<string>();
            try
            {
                string fileName = CustomNamesFile?.Value;
                if (string.IsNullOrWhiteSpace(fileName)) return;

                string path = Path.IsPathRooted(fileName)
                    ? fileName
                    : Path.Combine(Paths.ConfigPath, fileName);

                if (!File.Exists(path)) return;

                string text = File.ReadAllText(path);
                CustomHandles = RegenNameLogic.ParseCustomNamesText(text);
                Log.LogInfo($"Loaded {CustomHandles.Count} custom regen handles from '{path}'.");
            }
            catch (Exception ex)
            {
                Log.LogWarning($"Failed to read custom regen names file: {ex.Message}");
            }
        }

        internal static RegenNameOptions BuildOptions()
        {
            return new RegenNameOptions
            {
                UseRegionalFlavor = UseRegionalFlavor?.Value ?? true,
                AllowSubtleLeet = AllowSubtleLeet?.Value ?? true,
                AllowShortCapsTags = AllowShortCapsTags?.Value ?? true,
                CustomHandles = CustomHandles
            };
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
