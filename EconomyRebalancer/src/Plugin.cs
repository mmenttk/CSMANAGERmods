using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace EconomyRebalancer
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.csmanager.economyrebalancer";
        public const string PluginName = "Economy Rebalancer";
        public const string PluginVersion = "0.2.0";

        internal static ManualLogSource Log { get; private set; }
        internal static Plugin Instance { get; private set; }

        internal static ConfigEntry<bool> EnableMod { get; private set; }
        internal static ConfigEntry<bool> EnableEconomyRebalancer { get; private set; }
        internal static ConfigEntry<bool> EnableSalaryRebalancer { get; private set; }
        internal static ConfigEntry<float> PlayerSalaryMultiplier { get; private set; }
        internal static ConfigEntry<float> StaffSalaryMultiplier { get; private set; }
        internal static ConfigEntry<int> MaxPlayerYearlySalary { get; private set; }
        internal static ConfigEntry<float> ExistingOverpayRetention { get; private set; }
        internal static ConfigEntry<float> BrandingCostMultiplier { get; private set; }
        internal static ConfigEntry<float> AcademyCostMultiplier { get; private set; }
        internal static ConfigEntry<float> PracticeFacilityCostMultiplier { get; private set; }
        internal static ConfigEntry<bool> SoftenTopTierCurve { get; private set; }
        internal static ConfigEntry<bool> ScaleUpgradeCosts { get; private set; }
        internal static ConfigEntry<bool> VerboseLogging { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            EnableMod = Config.Bind("General", "EnableMod", true,
                "Master switch for Economy Rebalancer (keep ON so Settings -> Mods can toggle it live).");
            EnableEconomyRebalancer = Config.Bind("General", "EnableEconomyRebalancer", false,
                "Scale Branding, Academy, and Practice Facility upkeep/upgrade costs (OFF by default).");
            EnableSalaryRebalancer = Config.Bind("Salaries", "EnableSalaryRebalancer", true,
                "Rebalance player and staff salary demands to realistic CS2/CS:GO tiers and fix the overpay ratchet.");
            PlayerSalaryMultiplier = Config.Bind("Salaries", "PlayerSalaryMultiplier", 1.0f,
                "Global multiplier applied to rebalanced player salary demands (0.5 = half, 1.0 = realistic default).");
            StaffSalaryMultiplier = Config.Bind("Salaries", "StaffSalaryMultiplier", 0.75f,
                "Multiplier applied to staff salary demands (0.75 trims vanilla coach/analyst inflation).");
            MaxPlayerYearlySalary = Config.Bind("Salaries", "MaxPlayerYearlySalary", 750000,
                "Hard yearly salary demand cap for any player in USD.");
            ExistingOverpayRetention = Config.Bind("Salaries", "ExistingOverpayRetention", 0.20f,
                "Fraction of excess existing salary retained on renewal (vanilla is 0.50; capped at 1.25x fair value).");
            BrandingCostMultiplier = Config.Bind("Facilities", "BrandingCostMultiplier", 0.60f,
                "Multiplier for Branding Center maintenance/upgrade costs (0.60 turns $260k into ~$125k-$156k).");
            AcademyCostMultiplier = Config.Bind("Facilities", "AcademyCostMultiplier", 0.65f,
                "Multiplier for Academy maintenance/upgrade costs (0.65 turns $110k into ~$63k-$72k).");
            PracticeFacilityCostMultiplier = Config.Bind("Facilities", "PracticeFacilityCostMultiplier", 0.85f,
                "Multiplier for coffee machine, cable, recreation, and ventilation facility costs.");
            SoftenTopTierCurve = Config.Bind("Facilities", "SoftenTopTierCurve", true,
                "Apply extra smooth relief on high Branding (Lv 6+) and Academy (Lv 3+) tiers.");
            ScaleUpgradeCosts = Config.Bind("Facilities", "ScaleUpgradeCosts", true,
                "Also apply these multipliers to one-time facility upgrade costs.");
            VerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Emit verbose diagnostic logs for facility cost adjustments.");

            if (!EnableMod.Value)
            {
                Log.LogInfo($"{PluginName} {PluginVersion} disabled via config.");
                return;
            }

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.LogInfo($"{PluginName} {PluginVersion} loaded (facilities={EnableEconomyRebalancer.Value}, salaries={EnableSalaryRebalancer.Value}).");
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
    }
}
